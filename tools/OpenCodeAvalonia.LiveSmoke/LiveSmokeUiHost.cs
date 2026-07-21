using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Headless;
using Avalonia.Input.Platform;
using Avalonia.Skia;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using Avalonia.VisualTree;
using OpenCodeAvalonia.Controls;
using OpenCodeAvalonia.Core;

namespace OpenCodeAvalonia.LiveSmoke;

internal sealed class LiveSmokeApp : Application
{
    public override void Initialize()
    {
        Styles.Add(new FluentTheme());
    }

    public static AppBuilder BuildAvaloniaApp()
    {
        return AppBuilder.Configure<LiveSmokeApp>()
            .UseSkia()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });
    }
}

internal sealed record LiveSmokeRenderProof(
    DateTimeOffset CapturedAtUtc,
    double ControlWidth,
    double ControlHeight,
    int PixelWidth,
    int PixelHeight,
    string ScreenshotFileName,
    bool CompletedGenericTaskWithoutActivitySummary,
    int WorkingRegionCount,
    int CompactionRegionCount,
    int ExpandedWorkingDetailCount,
    int ExpandedCompactionDetailCount,
    int ArchiveWorkingRegionCount,
    int ArchiveToolRegionCount,
    int ExpandedArchiveWorkingDetailCount,
    int ExpandedArchiveToolDetailCount,
    OpenCodeSessionState? LastPublishedSessionState,
    string? LastPublishedSessionStatusText,
    int PublishedSessionStateChangeCount,
    IReadOnlyList<string> VisibleText);

internal sealed class LiveSmokeUiHost
{
    private readonly Window _window;
    private readonly Grid _paneGrid;
    private readonly OpenCodeControl _control;
    private readonly OpenCodeControl _idleControl;
    private Border _activePaneHost;

    internal LiveSmokeUiHost(Window window, OpenCodeControl control)
    {
        _window = window;
        _control = control;
        _idleControl = new OpenCodeControl
        {
            StartupMode = OpenCodeControlStartupMode.HostManaged,
            HeaderTitle = "Live Smoke Idle Workspace",
        };
        _paneGrid = new Grid();
        _activePaneHost = CreatePaneHost(control);
        _paneGrid.Children.Add(_activePaneHost);
        _window.Content = _paneGrid;
        _control.SessionStateChanged += (_, args) =>
        {
            LastPublishedSessionState = args.State;
            LastPublishedSessionStatusText = args.StatusText;
            PublishedSessionStateChangeCount++;
        };
    }

    internal bool IsTargetControlMounted => ReferenceEquals(_activePaneHost.Parent, _paneGrid)
        && ReferenceEquals(_activePaneHost.Child, _control);

    internal bool DetachedDuringTask { get; private set; }

    internal int ControlSwitchCount { get; private set; }

    internal OpenCodeSessionState? LastPublishedSessionState { get; private set; }

    internal string? LastPublishedSessionStatusText { get; private set; }

    internal int PublishedSessionStateChangeCount { get; private set; }

    internal void Attach(IOpenCodeSession session)
    {
        _control.Session = session;
    }

    internal void AttachIdleWorkspace(IOpenCodeSession session)
    {
        _idleControl.Session = session;
    }

    internal async Task ResetAsync(CancellationToken cancellationToken)
    {
        await _control.ResetAsync(cancellationToken);
        await _idleControl.ResetAsync(cancellationToken);
    }

    internal async Task ShowInactiveWorkspaceAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Border paneHost;
        if (!Dispatcher.UIThread.CheckAccess())
        {
            paneHost = await Dispatcher.UIThread.InvokeAsync(() => CommitWorkspacePlaceholder(targetWorkspace: false, cancellationToken));
        }
        else
        {
            paneHost = CommitWorkspacePlaceholder(targetWorkspace: false, cancellationToken);
        }

        await PumpAsync(2);
        if (!Dispatcher.UIThread.CheckAccess())
        {
            await Dispatcher.UIThread.InvokeAsync(() => HydrateWorkspace(paneHost, _idleControl, cancellationToken));
        }
        else
        {
            HydrateWorkspace(paneHost, _idleControl, cancellationToken);
        }

        await PumpAsync(2);
    }

    internal async Task ShowTargetWorkspaceAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Border paneHost;
        if (!Dispatcher.UIThread.CheckAccess())
        {
            paneHost = await Dispatcher.UIThread.InvokeAsync(() => CommitWorkspacePlaceholder(targetWorkspace: true, cancellationToken));
        }
        else
        {
            paneHost = CommitWorkspacePlaceholder(targetWorkspace: true, cancellationToken);
        }

        await PumpAsync(2);
        if (!Dispatcher.UIThread.CheckAccess())
        {
            await Dispatcher.UIThread.InvokeAsync(() => HydrateWorkspace(paneHost, _control, cancellationToken));
        }
        else
        {
            HydrateWorkspace(paneHost, _control, cancellationToken);
        }

        await PumpAsync(2);
    }

    internal async Task<LiveSmokeRenderProof> CaptureAsync(
        string screenshotPath,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!IsTargetControlMounted)
        {
            throw new InvalidOperationException("The target OpenCodeControl must be mounted before capturing its rendered frame.");
        }

        await PumpAsync(2);
        var visibleText = ReadVisibleText(_control)
            .Take(200)
            .Select(static text => text.Length <= 500 ? text : text[..500] + "…")
            .ToArray();
        var completedGenericTaskWithoutActivitySummary = HasCompletedGenericTaskWithoutActivitySummary(_control);
        var workingRegionCount = CountVisibleNamedButtons(_control, "WorkingDetailToggleButton");
        var compactionRegionCount = CountVisibleNamedButtons(_control, "CompactionSummaryToggleButton", "ArchiveDescriptorToggleButton");
        var expandedWorkingDetailCount = _control.GetVisualDescendants().OfType<ItemsControl>()
            .Count(static region => region.Name == "WorkingTranscriptDetailRegion" && IsEffectivelyVisible(region));
        var expandedCompactionDetailCount = _control.GetVisualDescendants().OfType<ItemsControl>()
            .Count(IsMaterializedArchiveRegion);
        var materializedArchiveRegions = _control.GetVisualDescendants().OfType<ItemsControl>()
            .Where(IsMaterializedArchiveRegion)
            .ToArray();
        var archiveWorkingRegionCount = materializedArchiveRegions.Sum(region =>
            CountVisibleNamedButtons(region, "WorkingDetailToggleButton"));
        var archiveToolRegionCount = materializedArchiveRegions.Sum(region =>
            CountVisibleNamedButtons(region, "ToolDetailToggleButton"));
        var expandedArchiveWorkingDetailCount = materializedArchiveRegions.Sum(region =>
            region.GetVisualDescendants().OfType<ItemsControl>()
                .Count(static detail => detail.Name == "WorkingTranscriptDetailRegion" && IsEffectivelyVisible(detail)));
        var expandedArchiveToolDetailCount = materializedArchiveRegions.Sum(region =>
            region.GetVisualDescendants().OfType<Border>()
                .Count(static detail => detail.Name == "ToolDetailBubble" && IsEffectivelyVisible(detail)));
        var bitmap = _window.CaptureRenderedFrame();
        if (bitmap is null)
        {
            await PumpAsync(5);
            bitmap = _window.CaptureRenderedFrame();
        }

        if (bitmap is null)
        {
            throw new InvalidOperationException("Avalonia.Headless did not expose a rendered frame after one retry.");
        }

        Directory.CreateDirectory(Path.GetDirectoryName(screenshotPath)!);
        using (bitmap)
        {
            bitmap.Save(screenshotPath);
            return new LiveSmokeRenderProof(
                DateTimeOffset.UtcNow,
                _control.Bounds.Width,
                _control.Bounds.Height,
                bitmap.PixelSize.Width,
                bitmap.PixelSize.Height,
                Path.GetFileName(screenshotPath),
                completedGenericTaskWithoutActivitySummary,
                workingRegionCount,
                compactionRegionCount,
                expandedWorkingDetailCount,
                expandedCompactionDetailCount,
                archiveWorkingRegionCount,
                archiveToolRegionCount,
                expandedArchiveWorkingDetailCount,
                expandedArchiveToolDetailCount,
                LastPublishedSessionState,
                LastPublishedSessionStatusText,
                PublishedSessionStateChangeCount,
                visibleText);
        }
    }

    internal async Task ExpandFirstWorkingRegionAsync(CancellationToken cancellationToken)
    {
        var button = FindVisibleNamedButton("WorkingDetailToggleButton")
            ?? throw new InvalidOperationException("The rendered setup turn did not expose a Working transcript region.");
        button.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
        await WaitForVisualAsync(
            () => _control.GetVisualDescendants().OfType<ItemsControl>()
                .Any(static region => region.Name == "WorkingTranscriptDetailRegion" && IsEffectivelyVisible(region)),
            cancellationToken);
    }

    internal async Task ExpandFirstCompactionRegionAsync(CancellationToken cancellationToken)
    {
        var button = FindVisibleNamedButton("CompactionSummaryToggleButton", "ArchiveDescriptorToggleButton")
            ?? throw new InvalidOperationException("The rendered terminal transcript did not expose a Compacted archive region.");
        button.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
        await WaitForVisualAsync(
            () => _control.GetVisualDescendants().OfType<ItemsControl>()
                .Any(IsMaterializedArchiveRegion),
            cancellationToken);
    }

    internal Task WaitForCompactionRegionAsync(CancellationToken cancellationToken)
    {
        return WaitForVisualAsync(
            () => FindVisibleNamedButton("CompactionSummaryToggleButton", "ArchiveDescriptorToggleButton") is not null,
            cancellationToken);
    }

    internal Task WaitForCompactionRegionCountAsync(int expectedCount, CancellationToken cancellationToken)
    {
        return WaitForVisualAsync(
            () => CountVisibleNamedButtons(_control, "CompactionSummaryToggleButton", "ArchiveDescriptorToggleButton") == expectedCount,
            cancellationToken);
    }

    internal async Task ExpandCompactionRegionAsync(
        int regionIndex,
        IReadOnlyList<string> expectedPromptTexts,
        CancellationToken cancellationToken,
        bool verifyPrecedingSummaryParity = false)
    {
        GetCompactionRegionButton(regionIndex).RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
        await WaitForVisualAsync(
            () => FindMaterializedArchiveRegion() is { } region
                && expectedPromptTexts.All(expected => ReadVisibleText(region).Any(text => text.Contains(expected, StringComparison.Ordinal))),
            cancellationToken);
        if (verifyPrecedingSummaryParity)
        {
            VerifyCanonicalPrecedingSummaryStructure();
            await VerifyCanonicalPrecedingSummaryCopyAsync(cancellationToken);
        }
    }

    private void VerifyCanonicalPrecedingSummaryStructure()
    {
        var region = FindMaterializedArchiveRegion()
            ?? throw new InvalidOperationException("The materialized compacted range disappeared before source-summary verification.");
        var first = region.ItemsSource?.Cast<object>().FirstOrDefault();
        if (first is null)
        {
            throw new InvalidOperationException("The materialized compacted range omitted its preceding source summary.");
        }

        if (first.GetType().GetProperty("IsSummaryMessage")?.GetValue(first) is not true)
        {
            throw new InvalidOperationException("The first materialized archive message was not the authoritative source summary.");
        }

        if (first.GetType().GetProperty("CanCopy")?.GetValue(first) is not true)
        {
            throw new InvalidOperationException("The preceding source summary did not expose the existing whole-message Copy action.");
        }

        if (first.GetType().GetProperty("Blocks")?.GetValue(first) is not System.Collections.IEnumerable blocks)
        {
            throw new InvalidOperationException("The preceding source summary exposed no canonical transcript blocks.");
        }

        var blockArray = blocks.Cast<object>().ToArray();
        var hasReasoning = blockArray.Any(block => string.Equals(
            block.GetType().GetProperty("Kind")?.GetValue(block)?.ToString(),
            "Reasoning",
            StringComparison.Ordinal));
        var renderedKinds = (first.GetType().GetProperty("TextBlocks")?.GetValue(first) as System.Collections.IEnumerable)?.Cast<object>()
            .Select(block => block.GetType().GetProperty("Kind")?.GetValue(block)?.ToString())
            .Where(static kind => kind is not null)
            .ToArray()
            ?? [];
        if (!hasReasoning)
        {
            throw new InvalidOperationException("The preceding source summary lost its authoritative reasoning block.");
        }

        if (!renderedKinds.Contains("Heading", StringComparer.Ordinal)
            || !renderedKinds.Contains("ListItem", StringComparer.Ordinal))
        {
            throw new InvalidOperationException("The preceding source summary did not retain Markdown heading/list structure.");
        }

        if (!region.GetVisualDescendants()
            .OfType<Button>()
            .Any(button => IsEffectivelyVisible(button)
                           && AutomationProperties.GetName(button) == "Copy message"
                           && ReferenceEquals(button.CommandParameter, first)))
        {
            throw new InvalidOperationException("The preceding source summary did not render the existing message-copy button.");
        }
    }

    private async Task VerifyCanonicalPrecedingSummaryCopyAsync(CancellationToken cancellationToken)
    {
        var region = FindMaterializedArchiveRegion()
            ?? throw new InvalidOperationException("The materialized compacted range disappeared before copy verification.");
        var first = region.ItemsSource?.Cast<object>().FirstOrDefault()
            ?? throw new InvalidOperationException("The materialized compacted range omitted its preceding summary message.");
        var expected = first.GetType().GetProperty("PlainText")?.GetValue(first) as string;
        if (string.IsNullOrWhiteSpace(expected))
        {
            throw new InvalidOperationException("The preceding summary message exposed no copyable source text.");
        }

        var copyButton = region.GetVisualDescendants()
            .OfType<Button>()
            .Single(button => IsEffectivelyVisible(button)
                              && AutomationProperties.GetName(button) == "Copy message"
                              && ReferenceEquals(button.CommandParameter, first));
        var clipboard = TopLevel.GetTopLevel(_window)?.Clipboard
            ?? throw new InvalidOperationException("The Live Smoke host has no clipboard for message-copy verification.");
        await clipboard.SetTextAsync("__oca_archive_copy_sentinel__");
        copyButton.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (string.Equals(await clipboard.TryGetTextAsync(), expected, StringComparison.Ordinal))
            {
                return;
            }

            await Task.Delay(25, cancellationToken);
        }
    }

    internal async Task CollapseCompactionRegionAsync(int regionIndex, CancellationToken cancellationToken)
    {
        GetCompactionRegionButton(regionIndex).RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
        await WaitForVisualAsync(
            () => !_control.GetVisualDescendants().OfType<ItemsControl>().Any(IsMaterializedArchiveRegion),
            cancellationToken);
    }

    internal async Task ExpandFirstArchiveWorkingAndToolDetailsAsync(CancellationToken cancellationToken)
    {
        var archiveRegion = FindMaterializedArchiveRegion()
            ?? throw new InvalidOperationException("The expanded Compacted region did not materialize its nested transcript.");
        var workingButton = FindVisibleNamedButton(archiveRegion, "WorkingDetailToggleButton")
            ?? throw new InvalidOperationException("The expanded Compacted transcript did not preserve its nested Working region.");
        workingButton.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
        await WaitForVisualAsync(
            () => archiveRegion.GetVisualDescendants().OfType<ItemsControl>()
                .Any(static region => region.Name == "WorkingTranscriptDetailRegion" && IsEffectivelyVisible(region)),
            cancellationToken);

        await WaitForVisualAsync(
            () => FindVisibleNamedButton(archiveRegion, "ToolDetailToggleButton") is not null,
            cancellationToken);
        var toolButton = FindVisibleNamedButton(archiveRegion, "ToolDetailToggleButton")
            ?? throw new InvalidOperationException("The expanded Compacted Working region did not preserve an expandable tool row.");
        toolButton.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
        await WaitForVisualAsync(
            () => archiveRegion.GetVisualDescendants().OfType<Border>()
                .Any(static detail => detail.Name == "ToolDetailBubble" && IsEffectivelyVisible(detail)),
            cancellationToken);
    }

    internal async Task CloseAsync()
    {
        await ResetAsync(CancellationToken.None);
        _window.Close();
    }

    private Border CommitWorkspacePlaceholder(bool targetWorkspace, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (targetWorkspace == IsTargetControlMounted)
        {
            return _activePaneHost;
        }

        DetachControl(_activePaneHost.Child);
        _paneGrid.Children.Remove(_activePaneHost);
        _activePaneHost = CreatePaneHost(new TextBlock
        {
            Text = targetWorkspace ? "Hydrating target workspace" : "Hydrating idle workspace",
        });
        _paneGrid.Children.Add(_activePaneHost);
        DetachedDuringTask |= !targetWorkspace;
        ControlSwitchCount++;
        return _activePaneHost;
    }

    private void HydrateWorkspace(Border paneHost, OpenCodeControl control, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!ReferenceEquals(_activePaneHost, paneHost) || !ReferenceEquals(paneHost.Parent, _paneGrid))
        {
            throw new InvalidOperationException("The Live Smoke workspace placeholder was replaced before hydration completed.");
        }

        DetachControl(control);
        paneHost.Child = control;
    }

    private static Border CreatePaneHost(Control child)
    {
        return new Border
        {
            Focusable = false,
            Child = child,
        };
    }

    private static void DetachControl(Control? control)
    {
        if (control is null)
        {
            return;
        }

        switch (control.Parent)
        {
            case Panel parentPanel:
                parentPanel.Children.Remove(control);
                break;
            case Decorator parentDecorator when ReferenceEquals(parentDecorator.Child, control):
                parentDecorator.Child = null;
                break;
            case ContentControl parentContentControl when ReferenceEquals(parentContentControl.Content, control):
                parentContentControl.Content = null;
                break;
        }
    }

    private static IEnumerable<string> ReadVisibleText(Control root)
    {
        foreach (var block in root.GetVisualDescendants().OfType<TextBlock>().Where(IsEffectivelyVisible))
        {
            if (!string.IsNullOrWhiteSpace(block.Text))
            {
                yield return block.Text;
            }

            if (block.Inlines is null)
            {
                continue;
            }

            var inlineText = string.Concat(block.Inlines.OfType<Run>().Select(run => run.Text));
            if (!string.IsNullOrWhiteSpace(inlineText))
            {
                yield return inlineText;
            }
        }
    }

    private static bool IsEffectivelyVisible(Control control)
    {
        return control.IsVisible
            && control.Opacity > 0.01
            && control.GetVisualAncestors().OfType<Control>()
                .All(ancestor => ancestor.IsVisible && ancestor.Opacity > 0.01);
    }

    private static bool HasCompletedGenericTaskWithoutActivitySummary(Control root)
    {
        foreach (var button in root.GetVisualDescendants().OfType<Button>()
                     .Where(static button => button.Name == "ToolDetailToggleButton" && IsEffectivelyVisible(button)))
        {
            var textBlocks = button.GetVisualDescendants().OfType<TextBlock>()
                .Where(IsEffectivelyVisible)
                .ToArray();
            var body = textBlocks.FirstOrDefault(static block => Grid.GetRow(block) == 0 && Grid.GetColumn(block) == 1)?.Text;
            var status = textBlocks.FirstOrDefault(static block => Grid.GetRow(block) == 0 && Grid.GetColumn(block) == 2)?.Text;
            var hasActivitySummary = textBlocks.Any(static block =>
                Grid.GetRow(block) == 1
                && Grid.GetColumn(block) == 1
                && !string.IsNullOrWhiteSpace(block.Text));
            if (LiveSmokeValidation.IsCompletedGenericTaskWithoutActivitySummary(body, status, hasActivitySummary))
            {
                return true;
            }
        }

        return false;
    }

    private Button? FindVisibleNamedButton(params string[] names)
    {
        return FindVisibleNamedButton(_control, names);
    }

    private Button GetCompactionRegionButton(int regionIndex)
    {
        var acceptedNames = new HashSet<string>(["CompactionSummaryToggleButton", "ArchiveDescriptorToggleButton"], StringComparer.Ordinal);
        var buttons = _control.GetVisualDescendants().OfType<Button>()
            .Where(button => acceptedNames.Contains(button.Name ?? string.Empty) && IsEffectivelyVisible(button))
            .ToArray();
        if (regionIndex < 0 || regionIndex >= buttons.Length)
        {
            throw new InvalidOperationException($"The rendered transcript exposed {buttons.Length} Compacted regions; index {regionIndex} was unavailable.");
        }

        return buttons[regionIndex];
    }

    private static Button? FindVisibleNamedButton(Control root, params string[] names)
    {
        var accepted = names.ToHashSet(StringComparer.Ordinal);
        return root.GetVisualDescendants().OfType<Button>()
            .FirstOrDefault(button => accepted.Contains(button.Name ?? string.Empty) && IsEffectivelyVisible(button));
    }

    private ItemsControl? FindMaterializedArchiveRegion()
    {
        return _control.GetVisualDescendants().OfType<ItemsControl>().FirstOrDefault(IsMaterializedArchiveRegion);
    }

    private static int CountVisibleNamedButtons(Control root, params string[] names)
    {
        var accepted = names.ToHashSet(StringComparer.Ordinal);
        return root.GetVisualDescendants().OfType<Button>()
            .Count(button => accepted.Contains(button.Name ?? string.Empty) && IsEffectivelyVisible(button));
    }

    private static bool IsMaterializedArchiveRegion(ItemsControl region)
    {
        return region.Classes.Contains("archiveMaterializedRegion")
            && IsEffectivelyVisible(region)
            && region.ItemCount > 0;
    }

    private static async Task WaitForVisualAsync(Func<bool> predicate, CancellationToken cancellationToken)
    {
        while (!predicate())
        {
            cancellationToken.ThrowIfCancellationRequested();
            await PumpAsync(2);
            await Task.Delay(25, cancellationToken);
        }
    }

    private static async Task PumpAsync(int passes)
    {
        for (var index = 0; index < passes; index++)
        {
            await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Render);
            AvaloniaHeadlessPlatform.ForceRenderTimerTick(1);
            await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);
        }
    }
}
