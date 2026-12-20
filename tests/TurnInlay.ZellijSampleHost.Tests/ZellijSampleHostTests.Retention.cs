using Avalonia.Headless;
using Avalonia.Threading;
using TurnInlay.Controls;
using TurnInlay.Core;
using System.Reflection;
using System.Text.Json;

namespace TurnInlay.ZellijSampleHost.Tests;

public sealed partial class ZellijSampleHostTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RemovedPaneCannotStartAfterCatalogGateAndIsEventuallyCollected(bool cancelStartup)
    {
        using var workspace = TemporaryDirectory.Create();
        await _session.Dispatch(async () =>
        {
            var catalogEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var catalogRelease = new TaskCompletionSource<TurnInlaySessionCapabilities>(TaskCreationOptions.RunContinuationsAsynchronously);
            var attempts = new List<string>();
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path))
            {
                ModelCatalogLoaderForTesting = (_, token) =>
                {
                    catalogEntered.TrySetResult();
                    return catalogRelease.Task.WaitAsync(token);
                },
            };
            StubSeededPaneLifecycle(window, startOverride: (pane, _, _) =>
            {
                attempts.Add(pane.Id);
                return Task.CompletedTask;
            });
            try
            {
                window.Show();
                await catalogEntered.Task.WaitAsync(TimeSpan.FromSeconds(2));
                var removedId = window.ActiveTab.Panes[0].Id;
                var references = await RemoveStartupOwnersAsync(window, wholeWorkspace: false);
                if (cancelStartup)
                {
                    await CloseShownWindowAndDrainAsync(window);
                    await WaitUntilAsync(() => window.StatusText.Contains("startup canceled", StringComparison.OrdinalIgnoreCase));
                }
                else
                {
                    catalogRelease.SetResult(CreateCapabilities(new TurnInlayModelSelection("test-provider", "test-model", "max")));
                    await WaitForDefaultStartupAsync(window);
                    await WaitForRenderHydrationAsync(window);
                    Assert.Equal(7, attempts.Count);
                }
                Assert.DoesNotContain(removedId, attempts);
                Assert.Empty((IReadOnlyList<ZellijSamplePane>)typeof(MainWindow).GetField("_seededPanes", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(window)!);
                await AssertRemovedOwnersCollectedAsync(window, references);
            }
            finally
            {
                catalogRelease.TrySetResult(CreateCapabilities(new TurnInlayModelSelection("test-provider", "test-model", "max")));
                if (window.IsVisible) await CloseShownWindowAndDrainAsync(window);
            }
            return true;
        }, CancellationToken.None);
    }

    [Theory]
    [InlineData("new", false)]
    [InlineData("replace", false)]
    [InlineData("reset", false)]
    [InlineData("new", true)]
    [InlineData("replace", true)]
    [InlineData("reset", true)]
    public async Task SourceConversationRetirementClearsMonitorHistoryButPreservesNavigation(string boundary, bool allActive)
    {
        using var workspace = TemporaryDirectory.Create();
        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            var shutdowns = 0;
            window.SubagentSlotCreatedForTesting = slot =>
            {
                StubPaneLifecycle(slot);
                slot.ShutdownControlAsync = (_, _) => { shutdowns++; return Task.CompletedTask; };
            };
            try
            {
                window.Show();
                await WaitForDefaultStartupAsync(window);
                var source = window.ActiveTab.Panes[0];
                var child = new TurnInlaySessionReference("retired-child", "parent-old", "Child", null, "agent", null, "message", "tool");
                var session = new ZellijTestSession("parent-old", CreateCapabilities(new("test-provider", "test-model", "max")) with { ChildSessions = [child] });
                session.SetMessages(CreateAssistantTaskMessage("message", "tool", TurnInlayToolStatus.Running));
                session.ChildTaskLifecycles = [CreateExactTaskLifecycle(child, "parent-old", "message", "tool", TurnInlayToolStatus.Running, DateTimeOffset.UtcNow)];
                SetControlStartSessionFactoryForTesting(source.Control, (_, _, _, _) => Task.FromResult<ITurnInlaySession>(session));
                source.ResetControlAsync = (control, token) => control.ResetAsync(token);
                await source.Control.StartAsync();
                await WaitUntilAsync(() => source.Control.SessionBoundTasks.Count == 1);
                Assert.Equal("parent-old", source.RestoredSessionId);
                if (allActive) Assert.True(await window.ConfigureAllActiveSubagentPanelsForTestingAsync(source.Id));
                else Assert.True(await window.ConfigureFixedRecentSubagentPanelsForTestingAsync(source.Id, 1));
                window.ObserveTaskStartedForTesting(source.Id, CreateSessionBoundTask(child, "parent-old", "message", "tool"));
                await WaitUntilAsync(() => window.ActiveTab.Panes.Any(pane => pane.IsSubagentSlot && (pane.IsStarted || pane.StartupFailed)));
                Assert.True(window.ActiveTab.Panes.Single(pane => pane.IsSubagentSlot).IsStarted, window.StatusText);
                Assert.Single(source.SubagentActivationRegistry);

                RaiseSessionNavigationRequested(source.Control, child, TurnInlayRuntimeActionKind.Fork.ToString());
                var navigation = window.ActiveTab.Panes.Single(pane => !pane.IsSubagentSlot && pane.RestoredSessionId == child.SessionId);
                StubPaneLifecycle(navigation);
                await WaitUntilAsync(() => navigation.IsStarted);

                // Missing facts in this conversation must not discard Fixed Recent history.
                window.ObserveChildSessionsForTesting(source.Id);
                Assert.Single(source.SubagentActivationRegistry);
                if (boundary == "new")
                {
                    var method = typeof(AgentSessionView).GetMethod("StartNewConversationAsync", BindingFlags.Instance | BindingFlags.NonPublic)!;
                    await (Task)method.Invoke(source.Control, [CancellationToken.None])!;
                }
                else if (boundary == "replace") session.ReplaceConversation("parent-new");
                else await window.ResetPaneAsync(source.Id);

                await WaitUntilAsync(() => source.SubagentActivationRegistry.Count == 0
                    && !window.ActiveTab.Panes.Any(pane => pane.IsSubagentSlot));
                Assert.Equal(1, shutdowns);
                Assert.Empty(source.LastKnownChildSessions);
                Assert.Contains(navigation, window.ActiveTab.Panes);
                Assert.Equal(AgentSessionViewInteractionMode.Interactive, navigation.Control.InteractionMode);
                Assert.True(navigation.Control.AllowUserInput);
                Assert.Empty(window.ExportShellStateForTesting().Tabs.SelectMany(tab => tab.Panes).Single(pane => pane.Id == source.Id).SubagentActivationRegistry);
                Assert.True(await window.ConfigureFixedRecentSubagentPanelsForTestingAsync(source.Id, 1));
                var emptySlot = Assert.Single(window.ActiveTab.Panes.Where(pane => pane.IsSubagentSlot));
                Assert.Null(emptySlot.SubagentSessionReference);
                Assert.Null(emptySlot.RestoredSessionId);
                Assert.False(emptySlot.IsStarted);
            }
            finally { await CloseShownWindowAndDrainAsync(window); }
            return true;
        }, CancellationToken.None);
    }

    private static int ShellCollectionCount(MainWindow window, string fieldName) =>
        ((System.Collections.IEnumerable)typeof(MainWindow).GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(window)!).Cast<object>().Count();

    [Fact]
    public async Task TaskSnapshotReconcilesNavigationOnceAndRetainsTaskEligibility()
    {
        using var workspace = TemporaryDirectory.Create();
        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            window.SubagentSlotCreatedForTesting = slot => StubPaneLifecycle(slot);
            try
            {
                window.Show();
                await WaitForDefaultStartupAsync(window);
                var source = window.ActiveTab.Panes[0];
                source.Control.Session = new ZellijTestSession("parent");
                await WaitUntilAsync(() => source.RestoredSessionId == "parent");
                Assert.True(await window.ConfigureAllActiveSubagentPanelsForTestingAsync(source.Id));
                var tasks = Enumerable.Range(0, 3).Select(index => CreateSessionBoundTask(
                    new TurnInlaySessionReference($"child-{index}", "parent", "Child", null, "agent", null, $"message-{index}", $"tool-{index}"),
                    "parent", $"message-{index}", $"tool-{index}")).ToArray();
                var observedTasks = new CountingTaskSnapshot(tasks);
                var field = typeof(AgentSessionView).GetField("_lastPublishedSessionBoundTasks", BindingFlags.Instance | BindingFlags.NonPublic)!;
                var original = field.GetValue(source.Control);
                field.SetValue(source.Control, observedTasks);
                try
                {
                    window.ObserveTaskSnapshotForTesting(source.Id, [.. tasks, tasks[0] with { ChildSession = tasks[0].ChildSession with { ParentSessionId = "other-parent" } }]);
                    Assert.Equal(1, observedTasks.Enumerations);
                    Assert.Equal(3, window.ActiveTab.Panes.Count(pane => pane.IsSubagentSlot));
                    Assert.Equal(3, source.SubagentActivationRegistry.Count);
                }
                finally { field.SetValue(source.Control, original); }
                await WaitUntilAsync(() => window.ActiveTab.Panes.Where(pane => pane.IsSubagentSlot).All(pane => pane.IsStarted));
            }
            finally { await CloseShownWindowAndDrainAsync(window); }
            return true;
        }, CancellationToken.None);
    }

    private sealed class CountingTaskSnapshot(IReadOnlyList<TurnInlaySessionBoundTask> tasks) : IReadOnlyList<TurnInlaySessionBoundTask>
    {
        public int Enumerations { get; private set; }
        public int Count => tasks.Count;
        public TurnInlaySessionBoundTask this[int index] => tasks[index];
        public IEnumerator<TurnInlaySessionBoundTask> GetEnumerator()
        {
            Enumerations++;
            return tasks.GetEnumerator();
        }
        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
    }

    [Fact]
    public async Task ConversationReplacementCancelsStaleGraceWithoutClosingRenewedMonitor()
    {
        using var workspace = TemporaryDirectory.Create();
        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            window.SubagentSlotCreatedForTesting = slot => StubPaneLifecycle(slot);
            var delay = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            CancellationToken graceToken = default;
            window.AllActiveSubagentPanelGraceDelayForTesting = (_, token) =>
            {
                graceToken = token;
                return delay.Task; // Deliberately hold the canceled continuation until a new slot exists.
            };
            try
            {
                window.Show();
                await WaitForDefaultStartupAsync(window);
                var source = window.ActiveTab.Panes[0];
                var child = new TurnInlaySessionReference("child", "parent", "Child", null, "agent", null, "message", "tool");
                var session = new ZellijTestSession("parent", TurnInlaySessionCapabilities.Empty with { ChildSessions = [child] });
                source.Control.Session = session;
                await WaitUntilAsync(() => source.RestoredSessionId == "parent");
                Assert.True(await window.ConfigureAllActiveSubagentPanelsForTestingAsync(source.Id));
                var task = CreateSessionBoundTask(child, "parent", "message", "tool");
                window.ObserveTaskStartedForTesting(source.Id, task);
                await WaitUntilAsync(() => window.ActiveTab.Panes.Any(pane => pane.IsSubagentSlot && pane.IsStarted));
                var obsolete = window.ActiveTab.Panes.Single(pane => pane.IsSubagentSlot);
                window.ObserveTaskFinishedForTesting(source.Id, task with { Status = TurnInlayToolStatus.Completed });
                Assert.Equal(1, ShellCollectionCount(window, "_subagentGraceOperations"));
                var generation = ((Dictionary<string, long>)typeof(MainWindow).GetField("_subagentSourceGenerations", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(window)!)[source.Id];
                session.ReplaceConversation("new-parent");
                await WaitUntilAsync(() => !window.ActiveTab.Panes.Contains(obsolete));
                Assert.True(graceToken.IsCancellationRequested);
                Assert.Empty(source.SubagentActivationRegistry);
                Assert.Equal(0, ShellCollectionCount(window, "_allActiveSubagentGraceTimers"));

                var newChild = child with { ParentSessionId = "new-parent" };
                Assert.True(await window.ConfigureAllActiveSubagentPanelsForTestingAsync(source.Id));
                window.ObserveTaskStartedForTesting(source.Id, CreateSessionBoundTask(newChild, "new-parent", "message", "tool"));
                await WaitUntilAsync(() => window.ActiveTab.Panes.Any(pane => pane.IsSubagentSlot && pane.IsStarted));
                var renewed = window.ActiveTab.Panes.Single(pane => pane.IsSubagentSlot);
                Assert.Equal(obsolete.Id, renewed.Id);
                Assert.NotSame(obsolete, renewed);
                Assert.True(((Dictionary<string, long>)typeof(MainWindow).GetField("_subagentSourceGenerations", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(window)!)[source.Id] > generation);
                delay.SetResult();
                await WaitUntilAsync(() => ShellCollectionCount(window, "_subagentGraceOperations") == 0);
                Assert.Contains(renewed, window.ActiveTab.Panes);
                Assert.True(renewed.IsStarted);
                Assert.Equal("new-parent", renewed.SubagentSessionReference?.ParentSessionId);
                Assert.Equal(0, ShellCollectionCount(window, "_terminalAllActiveSubagentKeys"));
            }
            finally
            {
                delay.TrySetResult();
                await WaitUntilAsync(() => ShellCollectionCount(window, "_subagentGraceOperations") == 0);
                await CloseShownWindowAndDrainAsync(window);
            }
            return true;
        }, CancellationToken.None);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task PermanentSourceRemovalReleasesMetadataAfterCanceledGraceRetires(bool wholeWorkspace)
    {
        using var workspace = TemporaryDirectory.Create();
        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path));
            StubSeededPaneLifecycle(window);
            window.SubagentSlotCreatedForTesting = slot => StubPaneLifecycle(slot);
            var delay = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            CancellationToken graceToken = default;
            window.AllActiveSubagentPanelGraceDelayForTesting = (_, token) => { graceToken = token; return delay.Task; };
            try
            {
                window.Show();
                await WaitForDefaultStartupAsync(window);
                var source = window.ActiveTab.Panes[0];
                source.Control.Session = new ZellijTestSession("parent");
                await WaitUntilAsync(() => source.RestoredSessionId == "parent");
                Assert.True(await window.ConfigureAllActiveSubagentPanelsForTestingAsync(source.Id));
                var child = new TurnInlaySessionReference("child", "parent", "Child", null, "agent", null, "message", "tool");
                var task = CreateSessionBoundTask(child, "parent", "message", "tool");
                window.ObserveTaskStartedForTesting(source.Id, task);
                await WaitUntilAsync(() => window.ActiveTab.Panes.Any(pane => pane.IsSubagentSlot && pane.IsStarted));
                window.ObserveTaskFinishedForTesting(source.Id, task with { Status = TurnInlayToolStatus.Completed });
                if (wholeWorkspace) Assert.True(await window.RemoveWorkspaceAsync(window.ActiveTab.Id));
                else await window.ClosePaneAsync(source.Id);
                Assert.DoesNotContain(source, window.Tabs.SelectMany(tab => tab.Panes));
                Assert.True(graceToken.IsCancellationRequested);
                Assert.Empty(source.SubagentActivationRegistry);
                foreach (var field in new[] { "_activeAllActiveSubagentKeys", "_terminalAllActiveSubagentKeys", "_allActiveSubagentGraceTimers", "_allActiveSubagentCloseIntentGenerations", "_explicitAllActiveSubagentCleanupIntentGenerations", "_explicitAllActiveSubagentSlotCleanupIntents" })
                    Assert.Equal(0, ShellCollectionCount(window, field));
                Assert.Equal(1, ShellCollectionCount(window, "_subagentSourceGenerations"));
                Assert.Equal(1, ShellCollectionCount(window, "_subagentGraceOperations"));
                delay.SetResult();
                await WaitUntilAsync(() => ShellCollectionCount(window, "_subagentGraceOperations") == 0);
                Assert.Equal(0, ShellCollectionCount(window, "_subagentSourceGenerations"));
            }
            finally
            {
                delay.TrySetResult();
                await WaitUntilAsync(() => ShellCollectionCount(window, "_subagentGraceOperations") == 0);
                await CloseShownWindowAndDrainAsync(window);
            }
            return true;
        }, CancellationToken.None);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public async Task RemovedStartupPanesAreCollectibleWhileWindowLives(bool restored, bool wholeWorkspace)
    {
        using var workspace = TemporaryDirectory.Create();
        using var storage = TemporaryDirectory.Create();
        var statePath = Path.Combine(storage.Path, "shell-state.json");
        if (restored)
        {
            var state = new ZellijSampleShellState(ZellijSampleShellState.CurrentSchemaVersion, "tab-a", false, 3,
            [
                CreateSinglePaneTabState("tab-a", "Restored A", workspace.Path, null) with
                {
                    Panes = [new ZellijSampleShellPaneState("restored-a", "Restored", null, "restored-session")
                    {
                        SessionBinding = new(ZellijSampleWorkspaceTargetKind.LocalCurrentRid, null, workspace.Path),
                    }],
                },
                CreateSinglePaneTabState("tab-b", "Restored B", workspace.Path, null),
            ]);
            File.WriteAllText(statePath, JsonSerializer.Serialize(state, new JsonSerializerOptions(JsonSerializerDefaults.Web)));
        }

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new ZellijSampleHostSettings(workspace.Path, restored ? statePath : null, RecoverShellState: restored));
            StubSeededPaneLifecycle(window);
            foreach (var pane in window.Tabs.SelectMany(tab => tab.Panes))
            {
                pane.ShutdownControlAsync = (control, token) => control.ShutdownAsync(token);
            }
            try
            {
                window.Show();
                await WaitForDefaultStartupAsync(window);
                await WaitForRenderHydrationAsync(window);
                var references = await RemoveStartupOwnersAsync(window, wholeWorkspace);
                await AssertRemovedOwnersCollectedAsync(window, references);
            }
            finally
            {
                await CloseShownWindowAndDrainAsync(window);
            }
            return true;
        }, CancellationToken.None);
    }

    private static async Task<WeakReference[]> RemoveStartupOwnersAsync(MainWindow window, bool wholeWorkspace)
    {
        var tab = window.ActiveTab;
        var panes = wholeWorkspace ? tab.Panes.ToArray() : [tab.Panes[0]];
        var weak = panes.SelectMany(pane => new[] { new WeakReference(pane), new WeakReference(pane.Control) }).ToArray();
        if (wholeWorkspace)
        {
            Assert.True(await window.RemoveWorkspaceAsync(tab.Id));
        }
        else
        {
            await window.ClosePaneAsync(panes[0].Id);
            Assert.DoesNotContain(panes[0], tab.Panes);
        }
        await WaitForRenderHydrationAsync(window);
        return weak;
    }

    private static async Task AssertRemovedOwnersCollectedAsync(MainWindow window, WeakReference[] references)
    {
        // Removal helpers have returned; keep one headless application/renderer alive throughout.
        for (var attempt = 0; attempt < 10 && references.Any(reference => reference.IsAlive); attempt++)
        {
            window.UpdateLayout();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.SystemIdle);
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
        }

        Assert.All(references, reference => Assert.False(reference.IsAlive));
        GC.KeepAlive(window);
    }
}
