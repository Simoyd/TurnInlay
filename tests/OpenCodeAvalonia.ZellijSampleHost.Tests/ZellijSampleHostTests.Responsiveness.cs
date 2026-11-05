using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using OpenCodeAvalonia.Core;
using System.Collections;
using System.Reflection;
using System.Text;
using System.Text.Json;

namespace OpenCodeAvalonia.ZellijSampleHost.Tests;

public sealed partial class ZellijSampleHostTests
{
    [Theory]
    [InlineData(false, false, false)]
    [InlineData(false, false, true)]
    [InlineData(false, true, false)]
    [InlineData(false, true, true)]
    [InlineData(true, false, false)]
    [InlineData(true, false, true)]
    [InlineData(true, true, false)]
    [InlineData(true, true, true)]
    public async Task UnreadEdgesUpdateExistingHeadersWithoutShellRenderLayoutOrHydration(bool headersOnLeft, bool withIcon, bool dark)
    {
        using var workspace = TemporaryDirectory.Create();
        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new(workspace.Path))
            {
                Width = 420,
                RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light,
            };
            StubSeededPaneLifecycle(window);
            if (headersOnLeft) window.ToggleWorkspaceHeaderPlacement();
            if (withIcon) window.Tabs[0].WorkspaceIconId = "frontend";
            window.SelectLayout("stacked");
            window.Show();
            try
            {
                await WaitForDefaultStartupAsync(window);
                await WaitForRenderHydrationAsync(window);
                var tab = window.Tabs[0];
                var mountedIds = GetMountedPaneIds(window);
                var hiddenPane = tab.Panes.First(pane => !mountedIds.Contains(pane.Id));
                var pane = tab.Panes.First(pane => mountedIds.Contains(pane.Id));
                var session = new ZellijTestSession("ses-unread-visible");
                var hiddenSession = new ZellijTestSession("ses-unread-hidden");
                var inactiveSession = new ZellijTestSession("ses-unread-inactive");
                pane.Control.Session = session;
                hiddenPane.Control.Session = hiddenSession;
                window.Tabs[1].Panes[0].Control.Session = inactiveSession;
                await WaitForRenderHydrationAsync(window);

                var select = FindButton(window, "Select workspace Workspace A");
                var inactiveSelect = FindButton(window, "Select workspace Workspace B");
                var header = FindWorkspaceHeaderItem(window, "Workspace A");
                var inactiveHeader = FindWorkspaceHeaderItem(window, "Workspace B");
                var title = withIcon ? Assert.IsType<TextBlock>(Assert.IsType<StackPanel>(select.Content).Children.Last()) : Assert.IsType<TextBlock>(select.Content);
                var icon = select.GetVisualDescendants().OfType<PathIcon>().SingleOrDefault();
                var originalHelp = AutomationProperties.GetHelpText(select);
                var originalTip = ToolTip.GetTip(select);
                var arrangement = window.CurrentArrangement;
                var options = window.CurrentLayoutOptions.ToArray();
                var selector = FindControl<ComboBox>(window, "Zellij swap layout selector");
                var selectorItems = selector.ItemsSource;
                var selectedOption = selector.SelectedItem;
                var paneGrid = FindControl<Grid>(window, "Sample pane layout host");
                var gridChildren = paneGrid.Children.ToArray();
                var rows = paneGrid.RowDefinitions.ToArray();
                var columns = paneGrid.ColumnDefinitions.ToArray();
                var generation = window.RenderGenerationForTesting;
                var placeholderGeneration = window.PlaceholderCommittedRenderGenerationForTesting;
                var hydrationGeneration = window.HydratedRenderGenerationForTesting;
                var hydrationTask = window.LatestRenderHydrationForTesting;
                var commits = 0;
                var hydrations = 0;
                window.RenderPlaceholderCommitGateForTesting = _ => commits++;
                window.RenderHydrationGateForTesting = _ => { hydrations++; return Task.CompletedTask; };
                select.Focus();
                Assert.True(select.IsFocused);

                void AssertNoShellChurn()
                {
                    Assert.Equal(generation, window.RenderGenerationForTesting);
                    Assert.Equal(placeholderGeneration, window.PlaceholderCommittedRenderGenerationForTesting);
                    Assert.Equal(hydrationGeneration, window.HydratedRenderGenerationForTesting);
                    Assert.Same(hydrationTask, window.LatestRenderHydrationForTesting);
                    Assert.Equal(0, commits);
                    Assert.Equal(0, hydrations);
                    Assert.Same(arrangement, window.CurrentArrangement);
                    Assert.Equal(options, window.CurrentLayoutOptions);
                    Assert.Same(selectorItems, selector.ItemsSource);
                    Assert.Same(selectedOption, selector.SelectedItem);
                    Assert.Equal(gridChildren, paneGrid.Children);
                    Assert.Equal(rows, paneGrid.RowDefinitions);
                    Assert.Equal(columns, paneGrid.ColumnDefinitions);
                    Assert.Equal(mountedIds, GetMountedPaneIds(window));
                    Assert.Same(select, FindButton(window, "Select workspace Workspace A"));
                    Assert.Same(inactiveSelect, FindButton(window, "Select workspace Workspace B"));
                    Assert.Same(header, FindWorkspaceHeaderItem(window, "Workspace A"));
                    Assert.Same(inactiveHeader, FindWorkspaceHeaderItem(window, "Workspace B"));
                    Assert.True(select.IsFocused);
                    Assert.Same(title, withIcon || pane.HasUnreadOperatorInput || hiddenPane.HasUnreadOperatorInput
                        ? Assert.IsType<StackPanel>(select.Content).Children.Last() : select.Content);
                    Assert.Same(icon, select.GetVisualDescendants().OfType<PathIcon>().SingleOrDefault());
                }

                session.SetPendingApprovalRequestOnly("approval-visible");
                await WaitUntilAsync(() => pane.HasUnreadOperatorInput);
                await Dispatcher.UIThread.InvokeAsync(static () => { }, DispatcherPriority.Background);
                AssertNoShellChurn();
                var dot = Assert.Single(FindControls<Border>(window, "Unread operator input in Workspace A"));
                Assert.Equal(6, dot.Width);
                Assert.Equal(6, dot.Height);
                AssertBrushColor(dot.Background, "#7AA2F7", "Unread dot background");
                Assert.False(dot.Focusable);
                Assert.False(dot.IsHitTestVisible);
                Assert.Equal("Contains unread operator input pane.", AutomationProperties.GetHelpText(dot));
                Assert.Contains("Contains unread operator input pane", AutomationProperties.GetHelpText(select));
                Assert.Contains("Contains unread operator input pane", ToolTip.GetTip(select)?.ToString());

                hiddenSession.SetPendingApprovalRequestOnly("approval-hidden");
                await WaitUntilAsync(() => hiddenPane.HasUnreadOperatorInput);
                session.ClearPendingApprovalRequestOnly();
                await WaitUntilAsync(() => !pane.HasUnreadOperatorInput);
                await Dispatcher.UIThread.InvokeAsync(static () => { }, DispatcherPriority.Background);
                AssertNoShellChurn();
                Assert.Same(dot, Assert.Single(FindControls<Border>(window, "Unread operator input in Workspace A")));

                hiddenSession.ClearPendingApprovalRequestOnly();
                await WaitUntilAsync(() => !hiddenPane.HasUnreadOperatorInput);
                await Dispatcher.UIThread.InvokeAsync(static () => { }, DispatcherPriority.Background);
                AssertNoShellChurn();
                Assert.Empty(FindControls<Border>(window, "Unread operator input in Workspace A"));
                Assert.Equal(originalHelp, AutomationProperties.GetHelpText(select));
                Assert.Equal(originalTip, ToolTip.GetTip(select));

                inactiveSession.SetPendingApprovalRequestOnly("approval-inactive");
                await WaitUntilAsync(() => window.Tabs[1].Panes[0].HasUnreadOperatorInput);
                await Dispatcher.UIThread.InvokeAsync(static () => { }, DispatcherPriority.Background);
                AssertNoShellChurn();
                Assert.Single(FindControls<Border>(window, "Unread operator input in Workspace B"));
                Assert.Contains("Contains unread operator input pane", AutomationProperties.GetHelpText(inactiveSelect));
                inactiveSession.ClearPendingApprovalRequestOnly();
                await WaitUntilAsync(() => !window.Tabs[1].Panes[0].HasUnreadOperatorInput);
                await Dispatcher.UIThread.InvokeAsync(static () => { }, DispatcherPriority.Background);
                AssertNoShellChurn();
                Assert.Empty(FindControls<Border>(window, "Unread operator input in Workspace B"));
                Assert.DoesNotContain("Contains unread operator input pane", AutomationProperties.GetHelpText(inactiveSelect));
            }
            finally { await CloseShownWindowAndDrainAsync(window); }
            return true;
        }, CancellationToken.None);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RichAutosaveSerializesOnceOffUiThreadReusesWrittenBytesIncludingClose(bool unpolledDraftChanged)
    {
        using var workspace = TemporaryDirectory.Create();
        using var directory = TemporaryDirectory.Create();
        var path = Path.Combine(directory.Path, "single-serialization.json");
        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new(workspace.Path, path));
            window.PromptDraftPollIntervalForTesting = TimeSpan.FromHours(1);
            window.ShellStateAutosaveDelayForTesting = TimeSpan.FromHours(1);
            StubSeededPaneLifecycle(window);
            window.Show();
            try
            {
                await WaitForDefaultStartupAsync(window);
                await WaitForRenderHydrationAsync(window);
                await window.FlushShellStateAutosaveForTestingAsync();
                var rich = RichHostDraft();
                var history = new SerializationObservedList<OpenCodeEditablePrompt>([rich]);
                typeof(MainWindow).GetField("_promptHistory", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(window, history);
                var savedBytesField = typeof(MainWindow).GetField("_lastSavedShellStateBytes", BindingFlags.Instance | BindingFlags.NonPublic)!;
                var before = window.ShellStateSaveAttemptCountForTesting;
                await window.FlushShellStateAutosaveForTestingAsync();
                Assert.Equal(1, history.Enumerations);
                Assert.False(history.EnumeratedOnUiThread);
                Assert.Equal(before + 1, window.ShellStateSaveAttemptCountForTesting);
                var savedBytes = Assert.IsType<byte[]>(savedBytesField.GetValue(window));
                Assert.Equal(savedBytes, await File.ReadAllBytesAsync(path));
                var saved = await ReadShellStateAsync(path);
                Assert.True(OpenCodeEditablePrompts.Equal(rich, saved.PromptHistory.Single()));
                Assert.Equal(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(saved,
                    new JsonSerializerOptions(JsonSerializerDefaults.Web) { WriteIndented = true })), savedBytes);

                await window.FlushShellStateAutosaveForTestingAsync();
                Assert.Equal(2, history.Enumerations);
                Assert.False(history.EnumeratedOnUiThread);
                Assert.Equal(before + 1, window.ShellStateSaveAttemptCountForTesting);
                Assert.Same(savedBytes, savedBytesField.GetValue(window));

                // No poll/dirty event: close checks the live draft off-thread, even after an unchanged save.
                if (unpolledDraftChanged) window.Tabs[0].Panes[0].Control.SetDraft(rich);
                await CloseShownWindowAndDrainAsync(window);
                Assert.Equal(3, history.Enumerations);
                Assert.False(history.EnumeratedOnUiThread);
                Assert.Equal(before + (unpolledDraftChanged ? 2 : 1), window.ShellStateSaveAttemptCountForTesting);
                Assert.Equal(Assert.IsType<byte[]>(savedBytesField.GetValue(window)), await File.ReadAllBytesAsync(path));
                Assert.True(OpenCodeEditablePrompts.Equal(unpolledDraftChanged ? rich : null,
                    (await ReadShellStateAsync(path)).Tabs[0].Panes[0].PromptDraft));
            }
            finally { if (window.IsVisible) await CloseShownWindowAndDrainAsync(window); }
            return true;
        }, CancellationToken.None);
    }

    private sealed class SerializationObservedList<T>(IReadOnlyList<T> items) : IReadOnlyList<T>
    {
        public int Enumerations { get; private set; }
        public bool EnumeratedOnUiThread { get; private set; }
        public int Count => items.Count;
        public T this[int index] => items[index];
        public IEnumerator<T> GetEnumerator()
        {
            Enumerations++;
            EnumeratedOnUiThread |= Dispatcher.UIThread.CheckAccess();
            return items.GetEnumerator();
        }
        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }
}
