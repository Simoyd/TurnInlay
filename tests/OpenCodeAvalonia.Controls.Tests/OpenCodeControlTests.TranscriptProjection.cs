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


public sealed partial class OpenCodeControlTests
{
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

            window.Show();
            await Task.Delay(100);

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
            await Task.Delay(100);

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

            window.Show();
            await Task.Delay(100);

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

            window.Show();
            await Task.Delay(100);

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

            window.Show();
            await Task.Delay(100);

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

            window.Show();
            await Task.Delay(100);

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
                SupportsAuthoritativeWorkBoundaries = true,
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
            fakeSession.WorkBoundaries =
            [
                new OpenCodeTranscriptWorkBoundary("work-alias", "msg-start", ["msg-nested"], [], "msg-final", OpenCodeTranscriptWorkBoundaryStatus.Complete),
            ];
            var control = new OpenCodeControl { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };
            window.Show();
            await Task.Delay(100);

            var top = ReadProperty<object>(Assert.Single(ReadTranscriptBlocks(
                Assert.Single(ReadViewModelMessages(control), message => ReadProperty<string>(message, "Id") == "msg-top"))), "Tool");
            var workingMessage = Assert.Single(ReadViewModelMessages(control), message => ReadProperty<string>(message, "Id").StartsWith("oca-working:", StringComparison.Ordinal));
            var working = ReadProperty<object>(Assert.Single(ReadTranscriptBlocks(workingMessage)), "Working");
            InvokeNonPublicHandler(control, "OnTranscriptDetailToggleClick", new Button { CommandParameter = working }, new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await Task.Delay(50);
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

            window.Show();
            await Task.Delay(100);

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

            window.Show();
            await Task.Delay(100);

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

            window.Show();
            await Task.Delay(100);
            Assert.DoesNotContain(ReadViewModelMessages(control), message => ReadProperty<string>(message, "Id").StartsWith("oca-todos:", StringComparison.Ordinal));

            fakeSession.Messages =
            [
                .. fakeSession.Messages,
                CreateTestMessage("msg-user-2", OpenCodeMessageRole.User, [new OpenCodeTextMessagePart("Second turn")]),
            ];
            fakeSession.RaiseChanged(OpenCodeSessionChangeKind.Transcript);
            await Task.Delay(100);

            var staleTurnMessages = ReadViewModelMessages(control).ToArray();
            Assert.DoesNotContain(staleTurnMessages, message => ReadProperty<string>(message, "Id").StartsWith("oca-todos:", StringComparison.Ordinal));

            fakeSession.SetTodoItemsForTest([new OpenCodeTodoItem("Fresh second-turn todo", OpenCodeTodoStatus.Pending, OpenCodeTodoPriority.Medium)]);
            await Task.Delay(100);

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

            window.Show();
            await Task.Delay(100);

            fakeSession.Messages =
            [
                .. fakeSession.Messages,
                CreateTestMessage("msg-user-2", OpenCodeMessageRole.User, [new OpenCodeTextMessagePart("Second turn")]),
            ];
            fakeSession.SetTodoItemsForTest([new OpenCodeTodoItem("Second gated todo", OpenCodeTodoStatus.Pending, OpenCodeTodoPriority.Medium)]);
            await Task.Delay(100);
            Assert.DoesNotContain(ReadViewModelMessages(control), message => ReadProperty<string>(message, "Id").StartsWith("oca-todos:", StringComparison.Ordinal));

            control.FeatureToggles = OpenCodeFeatureToggles.Default with { ShowTaskProgress = false };
            await Task.Delay(100);
            Assert.DoesNotContain(ReadViewModelMessages(control), message => ReadProperty<string>(message, "Id").StartsWith("oca-todos:", StringComparison.Ordinal));

            fakeSession.Capabilities = fakeSession.Capabilities with { SupportsTaskProgress = false };
            control.FeatureToggles = OpenCodeFeatureToggles.Default;
            fakeSession.RaiseChanged(OpenCodeSessionChangeKind.Capabilities);
            await Task.Delay(100);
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

            window.Show();
            await Task.Delay(100);
            Assert.DoesNotContain(ReadViewModelMessages(control), message => ReadProperty<string>(message, "Id").StartsWith("oca-todos:", StringComparison.Ordinal));

            fakeSession.Messages =
            [
                .. fakeSession.Messages,
                CreateTestMessage("msg-follow-up", OpenCodeMessageRole.User, [new OpenCodeTextMessagePart("Steer this run")]),
            ];
            fakeSession.RaiseChanged(OpenCodeSessionChangeKind.Transcript);
            await Task.Delay(100);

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

            window.Show();
            await Task.Delay(100);
            Assert.DoesNotContain(ReadViewModelMessages(control), message => ReadProperty<string>(message, "Id").StartsWith("oca-todos:", StringComparison.Ordinal));

            fakeSession.SetStateForTest(OpenCodeSessionState.WaitingForTool, "Using tools");
            fakeSession.Messages =
            [
                .. fakeSession.Messages,
                CreateTestMessage("msg-user-2", OpenCodeMessageRole.User, [new OpenCodeTextMessagePart("Second turn")]),
                CreateTestMessage("msg-todo-write", OpenCodeMessageRole.Assistant, [new OpenCodeToolMessagePart("call-todo", "todowrite", OpenCodeToolStatus.Running, "Update todos", null, null)]),
            ];
            fakeSession.RaiseChanged(OpenCodeSessionChangeKind.Transcript);
            await Task.Delay(100);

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
            fakeSession.TodoItems = [new OpenCodeTodoItem("Implement transcript todos", OpenCodeTodoStatus.InProgress, OpenCodeTodoPriority.High)];
            fakeSession.Capabilities = fakeSession.Capabilities with
            {
                SupportsTaskProgress = true,
                TodoItems = fakeSession.TodoItems,
            };
            var control = new OpenCodeControl { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show();
            await Task.Delay(100);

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
                SupportsAuthoritativeWorkBoundaries = true,
                SupportsTaskProgress = true,
                TodoItems = fakeSession.TodoItems,
            };
            fakeSession.WorkBoundaries =
            [
                new OpenCodeTranscriptWorkBoundary("work-1", "msg-start", ["msg-todo-tool"], Array.Empty<string>(), "msg-final", OpenCodeTranscriptWorkBoundaryStatus.Complete),
            ];
            var control = new OpenCodeControl { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show();
            await Task.Delay(100);

            var messages = ReadViewModelMessages(control).ToArray();
            Assert.Equal("msg-start", ReadProperty<string>(messages[0], "Id"));
            Assert.StartsWith("oca-working:", ReadProperty<string>(messages[1], "Id"), StringComparison.Ordinal);
            Assert.Equal("msg-final", ReadProperty<string>(messages[2], "Id"));
            Assert.DoesNotContain(messages, message => ReadProperty<string>(message, "Id").StartsWith("oca-todos:", StringComparison.Ordinal));
            var workingBlock = Assert.Single(ReadTranscriptBlocks(messages[1]));
            var working = ReadProperty<object>(workingBlock, "Working");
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
    public async Task TranscriptActiveToolActivityStaysSuppressedWhenToolIsHiddenByWorkBoundary()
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
                SupportsAuthoritativeWorkBoundaries = true,
                SupportsTaskProgress = true,
            };
            fakeSession.WorkBoundaries =
            [
                new OpenCodeTranscriptWorkBoundary("work-tool", "msg-start", ["msg-tool"], Array.Empty<string>(), "msg-final", OpenCodeTranscriptWorkBoundaryStatus.Complete),
            ];
            fakeSession.SetToolActivitiesForTest([new OpenCodeToolActivity("call-bash", "bash", OpenCodeToolStatus.Running, "Checking repo", "git status --short", DateTimeOffset.UtcNow)]);
            var control = new OpenCodeControl { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show();
            await Task.Delay(100);

            var messages = ReadViewModelMessages(control).ToArray();
            var rowIds = messages.Select(message => ReadProperty<string>(message, "Id")).ToArray();
            Assert.Equal(3, rowIds.Length);
            Assert.Equal("msg-start", rowIds[0]);
            Assert.StartsWith("oca-working:", rowIds[1], StringComparison.Ordinal);
            Assert.Equal("msg-final", rowIds[2]);
            Assert.DoesNotContain(rowIds, id => string.Equals(id, "msg-tool", StringComparison.Ordinal));
            Assert.DoesNotContain(rowIds, id => id.StartsWith("oca-activity:", StringComparison.Ordinal));
            var working = ReadProperty<object>(Assert.Single(ReadTranscriptBlocks(messages[1])), "Working");
            var nestedMessage = Assert.Single(ReadProperty<IEnumerable<object>>(working, "Messages"));
            Assert.Equal("msg-tool", ReadProperty<string>(nestedMessage, "Id"));
            var nestedTool = ReadProperty<object>(Assert.Single(ReadTranscriptBlocks(nestedMessage)), "Tool");
            Assert.Equal("Bash — Running", ReadProperty<string>(nestedTool, "Header"));

            var diagnostics = await control.ExportDiagnosticSnapshotAsync(new OpenCodeDiagnosticCaptureOptions(IncludeText: true));
            Assert.Contains(diagnostics.Projection.Decisions, decision => decision.Contains("work-tool: accepted", StringComparison.Ordinal));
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

            window.Show();
            await Task.Delay(100);
            Assert.DoesNotContain(ReadViewModelMessages(control), message => ReadProperty<string>(message, "Id").StartsWith("oca-todos:", StringComparison.Ordinal));
            Assert.DoesNotContain(ReadViewModelMessages(control), message => ReadProperty<string>(message, "Id").StartsWith("oca-activity:", StringComparison.Ordinal));

            await control.ResetAsync();
            await Task.Delay(100);
            Assert.DoesNotContain(ReadViewModelMessages(control), message => ReadProperty<string>(message, "Id").StartsWith("oca-todos:", StringComparison.Ordinal));
            Assert.DoesNotContain(ReadViewModelMessages(control), message => ReadProperty<string>(message, "Id").StartsWith("oca-activity:", StringComparison.Ordinal));

            var otherSession = FakeSession.CreateReady("session-two");
            otherSession.Messages = [CreateTestMessage("msg-other", OpenCodeMessageRole.User, [new OpenCodeTextMessagePart("Other session")])];
            otherSession.Capabilities = otherSession.Capabilities with { SupportsTaskProgress = true };
            control.Session = otherSession;
            await Task.Delay(100);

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

            window.Show();
            await Task.Delay(100);
            Assert.DoesNotContain(ReadViewModelMessages(control), message => ReadProperty<string>(message, "Id").StartsWith("oca-activity:", StringComparison.Ordinal));

            fakeSession.SetToolActivitiesForTest(
            [
                new OpenCodeToolActivity("call-bash", "bash", OpenCodeToolStatus.Running, "Checking repo", "git status --short", DateTimeOffset.UtcNow),
            ]);
            await Task.Delay(100);

            Assert.DoesNotContain(ReadViewModelMessages(control), message => ReadProperty<string>(message, "Id").StartsWith("oca-activity:", StringComparison.Ordinal));

            fakeSession.SetToolActivitiesForTest(
            [
                new OpenCodeToolActivity("call-bash", "bash", OpenCodeToolStatus.Running, "Checking repo", "dotnet test", DateTimeOffset.UtcNow.AddSeconds(1)),
            ]);
            await Task.Delay(100);
            Assert.DoesNotContain(ReadViewModelMessages(control), message => ReadProperty<string>(message, "Id").StartsWith("oca-activity:", StringComparison.Ordinal));

            fakeSession.CompleteToolActivities();
            await Task.Delay(100);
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
            fakeSession.Capabilities = fakeSession.Capabilities with { SupportsAuthoritativeWorkBoundaries = true };
            fakeSession.Messages =
            [
                CreateTestMessage("msg-top-file", OpenCodeMessageRole.Assistant, [FileTool("call-read", "top/one.cs")]),
                CreateTestMessage("msg-start-file", OpenCodeMessageRole.User, [new OpenCodeTextMessagePart("start")]),
                nested,
                CreateTestMessage("msg-final-file", OpenCodeMessageRole.Assistant, [new OpenCodeTextMessagePart("done")]),
            ];
            fakeSession.WorkBoundaries =
            [
                new OpenCodeTranscriptWorkBoundary("work-file", "msg-start-file", ["msg-nested-file"], [], "msg-final-file", OpenCodeTranscriptWorkBoundaryStatus.Complete),
            ];
            var control = new OpenCodeControl { Session = fakeSession };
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
            fakeSession.RaiseChanged(OpenCodeSessionChangeKind.Transcript);
            await WaitUntilAsync(
                () => ReadRenderFingerprint(control, "msg-top-file") != topBefore
                    && ReadRenderFingerprint(control, workingId) != nestedBefore,
                TimeSpan.FromSeconds(2));

            await control.ResetAsync();
            await fakeSession.DisposeAsync();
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

            await control.ResetAsync();
            await fakeSession.DisposeAsync();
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
                SupportsAuthoritativeWorkBoundaries = true,
                SupportsTaskProgress = true,
            };
            fakeSession.Messages =
            [
                CreateTestMessage("msg-start", OpenCodeMessageRole.User, [new OpenCodeTextMessagePart("Delegate hidden work")]),
                CreateTestMessage("msg-task", OpenCodeMessageRole.Assistant, [new OpenCodeToolMessagePart("call-task", "task", OpenCodeToolStatus.Running, "Review implementation", "review src", null)]),
                CreateTestMessage("msg-final", OpenCodeMessageRole.Assistant, [new OpenCodeTextMessagePart("Continuing")]),
            ];
            fakeSession.WorkBoundaries =
            [
                new OpenCodeTranscriptWorkBoundary("work-1", "msg-start", ["msg-task"], Array.Empty<string>(), "msg-final", OpenCodeTranscriptWorkBoundaryStatus.Complete),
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
                [new OpenCodeSessionBoundTaskKey("parent-session", "msg-task", "call-task")] = new("bash", OpenCodeToolStatus.Running, "initial hidden", now),
            };
            var control = new OpenCodeControl { Session = fakeSession };

            await WaitUntilAsync(
                () => string.Equals(ReadWorkingNestedTaskActivitySummaryText(control, "msg-task"), "↳ Bash: initial hidden", StringComparison.Ordinal),
                TimeSpan.FromSeconds(2));
            var initialIds = ReadViewModelMessages(control).Select(message => ReadProperty<string>(message, "Id")).ToArray();
            var workingRowId = Assert.Single(initialIds, id => id.StartsWith("oca-working:", StringComparison.Ordinal));
            Assert.Equal(["msg-start", workingRowId, "msg-final"], initialIds);
            Assert.DoesNotContain(initialIds, id => id.StartsWith("oca-activity:", StringComparison.Ordinal));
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

            await WaitUntilAsync(
                () => string.Equals(ReadWorkingNestedTaskActivitySummaryText(control, "msg-task"), "↳ Bash: updated hidden", StringComparison.Ordinal),
                TimeSpan.FromSeconds(2));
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
            await WaitForLayoutAsync(4);

            var afterDiagnostics = await control.ExportDiagnosticSnapshotAsync(new OpenCodeDiagnosticCaptureOptions(HistoryLimit: 100));
            Assert.Equal(beforeFingerprint, ReadRenderFingerprint(control, "msg-task"));
            Assert.DoesNotContain(
                afterDiagnostics.SyncEvents,
                entry => entry.Sequence > beforeSyncAppliedSequence && string.Equals(entry.Phase, "sync-applied", StringComparison.Ordinal));

            await control.ResetAsync();
            await fakeSession.DisposeAsync();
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
            await WaitForLayoutAsync(4);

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

            window.Show();
            await Task.Delay(100);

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

            window.Show();
            await Task.Delay(100);

            var taskMessage = Assert.Single(ReadViewModelMessages(control), message => ReadProperty<string>(message, "Id") == "msg-task");
            var taskTool = ReadProperty<object>(Assert.Single(ReadTranscriptBlocks(taskMessage)), "Tool");
            Assert.Equal("General Task — Review implementation — Running", ReadProperty<string>(taskTool, "Header"));
            Assert.DoesNotContain(ReadViewModelMessages(control), message => ReadProperty<string>(message, "Id").StartsWith("oca-activity:task:", StringComparison.Ordinal));

            fakeSession.ChildTaskLifecycles =
            [
                fakeSession.ChildTaskLifecycles[0] with { ChildSession = fakeSession.ChildTaskLifecycles[0].ChildSession with { SourceToolCallId = "other-call" } },
            ];
            fakeSession.RaiseChanged(OpenCodeSessionChangeKind.ToolActivity);
            await Task.Delay(100);
            taskMessage = Assert.Single(ReadViewModelMessages(control), message => ReadProperty<string>(message, "Id") == "msg-task");
            taskTool = ReadProperty<object>(Assert.Single(ReadTranscriptBlocks(taskMessage)), "Tool");
            Assert.Equal("Tool — task: Review implementation — Running", ReadProperty<string>(taskTool, "Header"));
            Assert.DoesNotContain(ReadViewModelMessages(control), message => ReadProperty<string>(message, "Id").StartsWith("oca-activity:task:", StringComparison.Ordinal));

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

            window.Show();
            await Task.Delay(100);

            var taskMessage = Assert.Single(ReadViewModelMessages(control), message => ReadProperty<string>(message, "Id") == "msg-task");
            var taskTool = ReadProperty<object>(Assert.Single(ReadTranscriptBlocks(taskMessage)), "Tool");
            Assert.Equal("General Task — Review implementation — Running", ReadProperty<string>(taskTool, "Header"));
            Assert.False(ReadProperty<bool>(taskTool, "HasActivitySummary"));
            Assert.DoesNotContain("Should not show", VisibleText(window));

            var toolToggle = Assert.Single(control.GetVisualDescendants().OfType<Button>().Where(button => button.Name == "ToolDetailToggleButton" && IsEffectivelyVisible(button)));
            toolToggle.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Enter });
            await WaitForLayoutAsync(2);
            Assert.True(ReadProperty<bool>(taskTool, "IsExpanded"));

            fakeSession.ChildTaskActivitySummaries = new Dictionary<OpenCodeSessionBoundTaskKey, OpenCodeTaskActivitySummary>()
            {
                [new OpenCodeSessionBoundTaskKey("parent-session", "msg-task", "call-task")] = new("bash\nhelper\u0001", OpenCodeToolStatus.Running, "Shows\ncurrent\tworking\u0001directory " + new string('x', 220), now.AddMilliseconds(1)),
            };
            fakeSession.RaiseChanged(OpenCodeSessionChangeKind.ToolActivity);
            await Task.Delay(100);

            taskMessage = Assert.Single(ReadViewModelMessages(control), message => ReadProperty<string>(message, "Id") == "msg-task");
            taskTool = ReadProperty<object>(Assert.Single(ReadTranscriptBlocks(taskMessage)), "Tool");
            Assert.Equal("General Task — Review implementation — Running", ReadProperty<string>(taskTool, "Header"));
            Assert.True(ReadProperty<bool>(taskTool, "HasActivitySummary"));
            var activitySummaryText = ReadProperty<string>(taskTool, "ActivitySummaryText");
            Assert.StartsWith("↳ Bash helper: Shows current working directory ", activitySummaryText, StringComparison.Ordinal);
            Assert.DoesNotContain('\n', activitySummaryText);
            Assert.DoesNotContain('\t', activitySummaryText);
            Assert.DoesNotContain(activitySummaryText, static character => char.IsControl(character));
            Assert.True(activitySummaryText.Length <= "↳ Bash helper: ".Length + 160);
            Assert.EndsWith("…", activitySummaryText);
            Assert.True(ReadProperty<bool>(taskTool, "IsExpanded"));
            Assert.Contains(activitySummaryText, VisibleText(window));
            Assert.DoesNotContain(ReadViewModelMessages(control), message => ReadProperty<string>(message, "Id").StartsWith("oca-activity:", StringComparison.Ordinal));

            toolToggle = Assert.Single(control.GetVisualDescendants().OfType<Button>().Where(button => button.Name == "ToolDetailToggleButton" && IsEffectivelyVisible(button)));
            Assert.Equal("General Task — Review implementation — Running; expanded", AutomationProperties.GetName(toolToggle));
            Assert.Contains($"Current child activity: {activitySummaryText}.", AutomationProperties.GetHelpText(toolToggle), StringComparison.Ordinal);
            Assert.Equal($"General Task — Review implementation — Running\n{activitySummaryText}", ToolTip.GetTip(toolToggle));

            fakeSession.ChildTaskActivitySummaries = new Dictionary<OpenCodeSessionBoundTaskKey, OpenCodeTaskActivitySummary>()
            {
                [new OpenCodeSessionBoundTaskKey("parent-session", "msg-task", "call-task")] = new("bash", OpenCodeToolStatus.Completed, "Finished should hide", now.AddMilliseconds(2)),
            };
            fakeSession.RaiseChanged(OpenCodeSessionChangeKind.ToolActivity);
            await Task.Delay(100);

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
            await Task.Delay(100);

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
            await Task.Delay(100);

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
            await Task.Delay(100);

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
            await Task.Delay(100);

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
            await Task.Delay(100);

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
            await Task.Delay(100);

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
    public async Task DescriptorCompactionRecallReturnsReadOnlyRangeWithoutAppending()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateRich();
            fakeSession.Messages = [fakeSession.Messages[0] with { Parts = [new OpenCodeTextMessagePart("Summary"), new OpenCodeCompactionMessagePart(true, true) { MarkerId = "marker-1", TailStartMessageId = "tail-1" }] }];
            fakeSession.Capabilities = fakeSession.Capabilities with { SupportsCompactionRecall = true };
            var descriptor = new OpenCodeCompactionArchiveDescriptor("archive-1", "revision-1", "marker-1", "tail-1", fakeSession.Messages[0].Id, "Summary", 1, 1, 23, 23);
            fakeSession.TranscriptWindow = new OpenCodeTranscriptWindow(
                OpenCodeTranscriptWindowStatus.Complete,
                fakeSession.SessionId,
                "generation-1",
                "window-1",
                "tail-1",
                [descriptor],
                fakeSession.Messages,
                new OpenCodeTranscriptWindowCounts(1, 1, 1, 23, 23));
            var control = new OpenCodeControl { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show();
            await Task.Delay(100);
            var initialMessages = ReadProperty<IEnumerable<object>>(control.DataContext!, "Messages").ToArray();
            Assert.Equal(2, initialMessages.Length);
            var archiveRow = initialMessages[0];
            Assert.True(ReadBoolProperty(archiveRow, "IsArchiveDescriptor"));
            Assert.False(ReadBoolProperty(archiveRow, "CanCopy"));
            Assert.False(ReadBoolProperty(archiveRow, "CanRetry"));
            Assert.False(ReadBoolProperty(archiveRow, "CanFork"));
            Assert.False(ReadBoolProperty(archiveRow, "CanRevert"));
            Assert.False(ReadBoolProperty(archiveRow, "HasDiagnostics"));
            Assert.DoesNotContain(
                window.GetVisualDescendants().OfType<Grid>().Where(grid => grid.Name == "TranscriptMessageGroup"),
                group => ReferenceEquals(group.DataContext, archiveRow));
            var compactionBlock = Assert.Single(ReadTranscriptBlocks(archiveRow), block => string.Equals(ReadEnumName(block, "Kind"), "CompactionSummary", StringComparison.Ordinal));
            var compaction = ReadProperty<object>(compactionBlock, "CompactionSummary");
            Assert.Equal(descriptor, ReadProperty<OpenCodeCompactionArchiveDescriptor>(compaction, "Descriptor"));
            Assert.Empty(ReadProperty<IEnumerable<object>>(compaction, "Messages"));
            var range = await fakeSession.RecallCompactedRangeAsync(descriptor);
            await Task.Delay(50);

            Assert.NotNull(fakeSession.LastCompactionRecallDescriptor);
            Assert.Equal("marker-1", fakeSession.LastCompactionRecallDescriptor!.MarkerId);
            Assert.Equal("recalled earlier turn", Assert.Single(range.Messages).Parts.OfType<OpenCodeTextMessagePart>().Single().Text);
            Assert.Equal(initialMessages.Length, ReadProperty<IEnumerable<object>>(control.DataContext!, "Messages").Count());
            Assert.DoesNotContain(window.GetVisualDescendants().OfType<TextBlock>(), block => block.IsVisible && string.Equals(block.Text, "recalled earlier turn", StringComparison.Ordinal));

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task DescriptorArchiveMaterializesOnlyWhileExpandedAndDrainPurgesBodies()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateReady();
            var tail = CreateTestMessage("msg-tail", OpenCodeMessageRole.Assistant, [new OpenCodeTextMessagePart("current tail")]);
            var descriptor = new OpenCodeCompactionArchiveDescriptor("archive-1", "revision-1", "marker-1", "tail-1", "msg-compact", "Earlier work", 1, 1, 20, 20);
            fakeSession.Messages = [tail];
            fakeSession.TranscriptWindow = new OpenCodeTranscriptWindow(
                OpenCodeTranscriptWindowStatus.Complete,
                fakeSession.SessionId,
                "generation-1",
                "window-1",
                "tail-1",
                [descriptor],
                [tail],
                new OpenCodeTranscriptWindowCounts(1, 1, 1, 20, 20));
            fakeSession.Capabilities = fakeSession.Capabilities with { SupportsCompactionRecall = true };
            var control = new OpenCodeControl { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show();
            await Task.Delay(100);
            var archiveRow = ReadViewModelMessages(control).First();
            var archiveBlock = Assert.Single(ReadTranscriptBlocks(archiveRow));
            var summary = ReadProperty<object>(archiveBlock, "CompactionSummary");

            InvokeNonPublicHandler(control, "OnTranscriptDetailToggleClick", new Button { CommandParameter = summary }, new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await WaitUntilAsync(() => ReadProperty<IEnumerable<object>>(summary, "Messages").Count() == 1, TimeSpan.FromSeconds(2));

            Assert.Equal(descriptor, fakeSession.LastCompactionRecallDescriptor);
            Assert.Equal("msg-recalled", ReadProperty<string>(Assert.Single(ReadProperty<IEnumerable<object>>(summary, "Messages")), "Id"));

            await control.DrainArchiveMaterializationAsync();

            Assert.Empty(ReadProperty<IEnumerable<object>>(summary, "Messages"));
            var coordinators = typeof(OpenCodeControl).GetField(
                "SourceArchiveCoordinators",
                BindingFlags.Static | BindingFlags.NonPublic)!.GetValue(null)!;
            Assert.Equal(0, ReadProperty<int>(coordinators, "Count"));
            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task SwitchingDescriptorArchivesCancelsAndDrainsBeforeStartingNextTransport()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateReady();
            var tail = CreateTestMessage("msg-tail", OpenCodeMessageRole.Assistant, [new OpenCodeTextMessagePart("current tail")]);
            var first = new OpenCodeCompactionArchiveDescriptor("archive-1", "revision-1", "marker-1", "tail-1", "msg-compact-1", "First", 1, 1, 10, 10);
            var second = new OpenCodeCompactionArchiveDescriptor("archive-2", "revision-2", "marker-2", "tail-2", "msg-compact-2", "Second", 1, 1, 10, 10);
            fakeSession.Messages = [tail];
            fakeSession.TranscriptWindow = new OpenCodeTranscriptWindow(
                OpenCodeTranscriptWindowStatus.Complete,
                fakeSession.SessionId,
                "generation-1",
                "window-1",
                "tail-1",
                [first, second],
                [tail],
                new OpenCodeTranscriptWindowCounts(2, 1, 1, 20, 20));
            fakeSession.Capabilities = fakeSession.Capabilities with { SupportsCompactionRecall = true };
            var firstStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var activeTransports = 0;
            var maximumActiveTransports = 0;
            var transportGate = new object();
            fakeSession.CompactionRecallHandler = async (descriptor, cancellationToken) =>
            {
                var active = Interlocked.Increment(ref activeTransports);
                lock (transportGate)
                {
                    maximumActiveTransports = Math.Max(maximumActiveTransports, active);
                }
                try
                {
                    if (descriptor == first)
                    {
                        firstStarted.TrySetResult();
                        await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
                    }

                    var message = CreateTestMessage($"msg-{descriptor.ArchiveId}", OpenCodeMessageRole.Assistant, [new OpenCodeTextMessagePart(descriptor.SummaryPreview)]);
                    return new OpenCodeCompactedTranscriptRange(
                        new OpenCodeCompactionRangeReference(descriptor.MarkerId, descriptor.TailStartMessageId, descriptor.SourceMessageId),
                        [message],
                        true)
                    {
                        Status = OpenCodeCompactedTranscriptRangeStatus.Complete,
                        SourceGeneration = "generation-1",
                        ArchiveId = descriptor.ArchiveId,
                        ArchiveRevision = descriptor.ArchiveRevision,
                    };
                }
                finally
                {
                    Interlocked.Decrement(ref activeTransports);
                }
            };
            var control = new OpenCodeControl { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show();
            await Task.Delay(100);
            var archiveRows = ReadViewModelMessages(control).Take(2).ToArray();
            var firstSummary = ReadProperty<object>(Assert.Single(ReadTranscriptBlocks(archiveRows[0])), "CompactionSummary");
            var secondSummary = ReadProperty<object>(Assert.Single(ReadTranscriptBlocks(archiveRows[1])), "CompactionSummary");

            InvokeNonPublicHandler(control, "OnTranscriptDetailToggleClick", new Button { CommandParameter = firstSummary }, new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await firstStarted.Task.WaitAsync(TimeSpan.FromSeconds(2));
            InvokeNonPublicHandler(control, "OnTranscriptDetailToggleClick", new Button { CommandParameter = secondSummary }, new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await WaitUntilAsync(() => fakeSession.CompactionRecallCallCount == 2, TimeSpan.FromSeconds(2));
            await WaitUntilAsync(() => ReadProperty<IEnumerable<object>>(secondSummary, "Messages").Count() == 1, TimeSpan.FromSeconds(2));

            Assert.Equal(1, maximumActiveTransports);
            Assert.Empty(ReadProperty<IEnumerable<object>>(firstSummary, "Messages"));
            await control.DrainArchiveMaterializationAsync();
            Assert.Empty(ReadProperty<IEnumerable<object>>(secondSummary, "Messages"));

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
    public void CompactionSummaryRejectsProtocolMessagesReturnedByRecall()
    {
        var protocolMessages = new[]
        {
            CreateTestMessage("msg-compaction", OpenCodeMessageRole.User, [new OpenCodeCompactionMessagePart(true, true)]),
            CreateTestMessage("msg-summary", OpenCodeMessageRole.Assistant, [new OpenCodeTextMessagePart("Summary")], metadata: new OpenCodeMessageMetadata(null, null) { IsSummaryMessage = true }),
            CreateTestMessage("msg-replay", OpenCodeMessageRole.User, [new OpenCodeTextMessagePart("replay") { Metadata = new Dictionary<string, string> { ["compaction_replay"] = "true" } }]),
        };
        var summary = CreateCompactionSummaryViewItem(canRecall: true, protocolMessages);

        summary.RestoreExpansionState(isExpanded: true, hasOperatorExpansionState: true);
        var generation = summary.BeginFallbackRecall();
        var applied = summary.ApplyFallbackRecall(generation, new OpenCodeCompactedTranscriptRange(
            new OpenCodeCompactionRangeReference("marker-1", "tail-1", "msg-compact"),
            protocolMessages,
            true)
        {
            Status = OpenCodeCompactedTranscriptRangeStatus.Complete,
            SourceGeneration = "generation-1",
            ArchiveId = "archive-1",
            ArchiveRevision = "revision-1",
        });

        Assert.False(applied);
        Assert.Empty(summary.Messages);
        Assert.True(summary.HasRecallError);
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
        Assert.True(summary.ShouldRequestFallbackRecall);
    }

    [Fact]
    public void CompactionSummaryRejectsFallbackRecallForDifferentRowReference()
    {
        var summary = CreateCompactionSummaryViewItem(canRecall: true, localMessages: []);

        summary.RestoreExpansionState(isExpanded: true, hasOperatorExpansionState: true);
        var generation = summary.BeginFallbackRecall();
        var applied = summary.ApplyFallbackRecall(generation, new OpenCodeCompactedTranscriptRange(
            new OpenCodeCompactionRangeReference("marker-other", "tail-1", "msg-compact"),
            [CreateTestMessage("msg-runtime-archive", OpenCodeMessageRole.Assistant, [new OpenCodeTextMessagePart("runtime archive")])],
            true,
            null));

        Assert.False(applied);
        Assert.False(summary.IsRecallLoading);
        Assert.True(summary.HasRecallError);
        Assert.Empty(summary.Messages);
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
            Assert.Equal("build - openai · gpt-5.5 · low", ReadProperty<string>(messages[2], "TurnFooterText"));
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
    public async Task TranscriptProjectionKeepsRuntimeTerminalErrorRowsVisibleOutsideWorkingSpan()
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
            fakeSession.Capabilities = fakeSession.Capabilities with { SupportsAuthoritativeWorkBoundaries = true };
            fakeSession.WorkBoundaries =
            [
                new OpenCodeTranscriptWorkBoundary(
                    "work-1",
                    "msg-start",
                    ["msg-tool", "msg-terminal-error"],
                    Array.Empty<string>(),
                    "msg-final",
                    OpenCodeTranscriptWorkBoundaryStatus.Complete),
            ];
            var control = new OpenCodeControl { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show();
            await Task.Delay(100);

            var messages = ReadViewModelMessages(control).ToArray();
            Assert.Equal(4, messages.Length);
            Assert.Equal("msg-terminal-error", ReadProperty<string>(messages[2], "Id"));
            Assert.Equal("PromptError", ReadEnumName(Assert.Single(ReadTranscriptBlocks(messages[2])), "Kind"));
            Assert.Equal("Working", ReadEnumName(Assert.Single(ReadTranscriptBlocks(messages[1])), "Kind"));
            var working = ReadProperty<object>(Assert.Single(ReadTranscriptBlocks(messages[1])), "Working");
            Assert.DoesNotContain(ReadProperty<IEnumerable<object>>(working, "Messages"), message =>
                string.Equals(ReadProperty<string>(message, "Id"), "msg-terminal-error", StringComparison.Ordinal));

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
    public async Task TranscriptKeepsPriorWorkingProjectionWhenRuntimeRetainsBoundaryForPendingPrompt()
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
            fakeSession.Capabilities = fakeSession.Capabilities with { SupportsAuthoritativeWorkBoundaries = true };
            fakeSession.WorkBoundaries =
            [
                new OpenCodeTranscriptWorkBoundary(
                    "turn:msg-prior-user",
                    "msg-prior-user",
                    ["msg-prior-tool"],
                    Array.Empty<string>(),
                    "msg-prior-final",
                    OpenCodeTranscriptWorkBoundaryStatus.Complete),
            ];
            var control = new OpenCodeControl { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show();
            await Task.Delay(100);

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
    public void ResolveStreamingMarkdownMessageIdKeepsUnfinishedAssistantBehindQueuedUserAndSupplementRows()
    {
        var projected = new[]
        {
            CreateTestMessage("msg-initial", OpenCodeMessageRole.User, [new OpenCodeTextMessagePart("Initial prompt")]),
            CreateTestMessage("msg-assistant-streaming", OpenCodeMessageRole.Assistant, [new OpenCodeTextMessagePart("# Still answering", OpenCodeTextFormat.Markdown)]),
            CreateTestMessage("msg-follow-up", OpenCodeMessageRole.User, [new OpenCodeTextMessagePart("Steer this run")]),
            CreateTestMessage(OpenCodeTranscriptProjectionKeys.CreateActivityMessageId("tool:call-bash"), OpenCodeMessageRole.Assistant, []),
        };
        var options = OpenCodeMessageRenderOptions.Create(
            new OpenCodeSessionCapabilities { SupportsMarkdown = true },
            OpenCodeFeatureToggles.Default,
            diagnosticsEnabled: false,
            completeFinalOutputMessageIds: new HashSet<string>(StringComparer.Ordinal));

        Assert.Equal("msg-assistant-streaming", InvokeResolveStreamingMarkdownMessageId(projected, OpenCodeSessionState.Running, options));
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
                    new OpenCodeMessageMetadata(null, null),
                    Array.Empty<OpenCodeDiagnosticItem>(),
                    OpenCodeMessageActionAvailability.Copy | OpenCodeMessageActionAvailability.Retry),
            ];
            var control = new OpenCodeControl { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show();
            await Task.Delay(100);

            var followUp = ReadViewModelMessages(control).Single(message => ReadProperty<string>(message, "Id") == "msg-follow-up");
            Assert.True(ReadBoolProperty(followUp, "IsQueued"));
            Assert.Contains("Queued", VisibleText(window));
            var queuedIndicator = Assert.Single(window.GetVisualDescendants().OfType<Border>(), border => border.Name == "QueuedFollowUpIndicator" && IsEffectivelyVisible(border));
            Assert.Equal("Queued follow-up status", AutomationProperties.GetName(queuedIndicator));
            Assert.Equal("Follow-up is queued behind active assistant output", AutomationProperties.GetHelpText(queuedIndicator));

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    private static string? InvokeResolveStreamingMarkdownMessageId(
        IReadOnlyList<OpenCodeMessage> projected,
        OpenCodeSessionState sessionState,
        OpenCodeMessageRenderOptions options)
    {
        var method = typeof(OpenCodeControlViewModel).GetMethod("ResolveStreamingMarkdownMessageId", BindingFlags.Static | BindingFlags.NonPublic)
                     ?? throw new MissingMethodException(nameof(OpenCodeControlViewModel), "ResolveStreamingMarkdownMessageId");
        return (string?)method.Invoke(null, [projected, sessionState, options]);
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
                CreateTestMessage("msg-follow-up", OpenCodeMessageRole.User, [new OpenCodeTextMessagePart("Steer this run")]),
            ];
            var control = new OpenCodeControl { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show();
            await Task.Delay(100);

            var followUp = ReadViewModelMessages(control).Single(message => ReadProperty<string>(message, "Id") == "msg-follow-up");
            Assert.True(ReadBoolProperty(followUp, "IsQueued"));
            Assert.Contains("Queued", VisibleText(window));

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task TranscriptRemovesQueuedAdornmentWhenPriorAssistantCompletes()
    {
        await _session.Dispatch(async () =>
        {
            var now = DateTimeOffset.UtcNow;
            var fakeSession = FakeSession.CreateWithState(OpenCodeSessionState.Running, "Working");
            fakeSession.Messages =
            [
                CreateTestMessage("msg-initial", OpenCodeMessageRole.User, [new OpenCodeTextMessagePart("Initial prompt")]),
                CreateTestMessage("msg-assistant-streaming", OpenCodeMessageRole.Assistant, [new OpenCodeTextMessagePart("Still answering")]),
                CreateTestMessage("msg-follow-up", OpenCodeMessageRole.User, [new OpenCodeTextMessagePart("Steer this run")]),
            ];
            var control = new OpenCodeControl { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show();
            await Task.Delay(100);
            Assert.Contains("Queued", VisibleText(window));

            fakeSession.Messages =
            [
                CreateTestMessage("msg-initial", OpenCodeMessageRole.User, [new OpenCodeTextMessagePart("Initial prompt")]),
                CreateTestMessage(
                    "msg-assistant-streaming",
                    OpenCodeMessageRole.Assistant,
                    [new OpenCodeTextMessagePart("Still answering")],
                    new OpenCodeMessageMetadata(null, null) { CompletedAt = now }),
                CreateTestMessage("msg-follow-up", OpenCodeMessageRole.User, [new OpenCodeTextMessagePart("Steer this run")]),
            ];
            fakeSession.RaiseChanged(OpenCodeSessionChangeKind.Transcript);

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
    public async Task TranscriptRemovesQueuedAdornmentWhenTerminalRowClosesFollowUp()
    {
        await _session.Dispatch(async () =>
        {
            var now = DateTimeOffset.UtcNow;
            var fakeSession = FakeSession.CreateWithState(OpenCodeSessionState.Running, "Working");
            fakeSession.Messages =
            [
                CreateTestMessage("msg-initial", OpenCodeMessageRole.User, [new OpenCodeTextMessagePart("Initial prompt")]),
                CreateTestMessage("msg-assistant-streaming", OpenCodeMessageRole.Assistant, [new OpenCodeTextMessagePart("Still answering")]),
                CreateTestMessage("msg-follow-up", OpenCodeMessageRole.User, [new OpenCodeTextMessagePart("Steer this run")]),
            ];
            var control = new OpenCodeControl { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show();
            await Task.Delay(100);
            Assert.Contains("Queued", VisibleText(window));

            fakeSession.Messages =
            [
                CreateTestMessage("msg-initial", OpenCodeMessageRole.User, [new OpenCodeTextMessagePart("Initial prompt")]),
                CreateTestMessage("msg-assistant-streaming", OpenCodeMessageRole.Assistant, [new OpenCodeTextMessagePart("Still answering")]),
                CreateTestMessage("msg-follow-up", OpenCodeMessageRole.User, [new OpenCodeTextMessagePart("Steer this run")]),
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
    public async Task TranscriptRemovesQueuedAdornmentWhenLaterAssistantStartsAfterFollowUp()
    {
        await _session.Dispatch(async () =>
        {
            var fakeSession = FakeSession.CreateWithState(OpenCodeSessionState.Running, "Working");
            fakeSession.Messages =
            [
                CreateTestMessage("msg-initial", OpenCodeMessageRole.User, [new OpenCodeTextMessagePart("Initial prompt")]),
                CreateTestMessage("msg-assistant-streaming", OpenCodeMessageRole.Assistant, [new OpenCodeTextMessagePart("Still answering")]),
                CreateTestMessage("msg-follow-up", OpenCodeMessageRole.User, [new OpenCodeTextMessagePart("Steer this run")]),
            ];
            var control = new OpenCodeControl { Session = fakeSession };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show();
            await Task.Delay(100);
            Assert.Contains("Queued", VisibleText(window));

            fakeSession.Messages =
            [
                CreateTestMessage("msg-initial", OpenCodeMessageRole.User, [new OpenCodeTextMessagePart("Initial prompt")]),
                CreateTestMessage("msg-assistant-streaming", OpenCodeMessageRole.Assistant, [new OpenCodeTextMessagePart("Still answering")]),
                CreateTestMessage("msg-follow-up", OpenCodeMessageRole.User, [new OpenCodeTextMessagePart("Steer this run")]),
                CreateTestMessage("msg-assistant-after-follow-up", OpenCodeMessageRole.Assistant, [new OpenCodeTextMessagePart("Using the follow-up")]),
            ];
            fakeSession.RaiseChanged(OpenCodeSessionChangeKind.Transcript);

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

            window.Show();
            await Task.Delay(100);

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
            var firstWorkingMessageId = OpenCodeTranscriptProjectionKeys.CreateWorkingMessageId(
                OpenCodeTranscriptProjectionKeys.CreateBoundaryProjectionId("reused-work-id", "msg-first-user", "msg-first-final"),
                OpenCodeTranscriptProjectionKeys.SpanPre);
            var secondWorkingMessageId = OpenCodeTranscriptProjectionKeys.CreateWorkingMessageId(
                OpenCodeTranscriptProjectionKeys.CreateBoundaryProjectionId("reused-work-id", "msg-second-user", "msg-second-final"),
                OpenCodeTranscriptProjectionKeys.SpanPre);
            Assert.Equal(
                [
                    "msg-first-user",
                    firstWorkingMessageId,
                    "msg-first-final",
                    "msg-second-user",
                    secondWorkingMessageId,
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
            var workingMessageId = OpenCodeTranscriptProjectionKeys.CreateWorkingMessageId(
                OpenCodeTranscriptProjectionKeys.CreateBoundaryProjectionId("work-final-filter", "msg-start", "msg-final"),
                OpenCodeTranscriptProjectionKeys.SpanPre);
            Assert.Equal(["msg-start", workingMessageId, "msg-final"], messages.Select(message => ReadProperty<string>(message, "Id")).ToArray());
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

    [Fact(Skip = "Superseded by descriptor-window archive materialization coverage.")]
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
            Assert.True(originalPromptCopyBounds.Top <= originalPromptBounds.Top + 1.5, "The copy action should remain visually attached to the compact fallback prompt bubble.");
            Assert.True(originalPromptCopyBounds.Bottom >= originalPromptBounds.Bottom - 1.5, "The compact fallback prompt bubble should not extend below its copy action.");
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
            InvokeNonPublicHandler(control, "OnToolDetailToggleClick", new Button { CommandParameter = preTool }, new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await Task.Delay(100);
            Assert.True(ReadProperty<bool>(preTool, "IsExpanded"));

            InvokeNonPublicHandler(control, "OnTranscriptDetailToggleClick", new Button { CommandParameter = compacted }, new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await Task.Delay(100);
            Assert.False(ReadProperty<bool>(compacted, "IsExpanded"));
            Assert.False(ReadProperty<bool>(nestedPreWorking, "IsExpanded"));
            Assert.False(ReadProperty<bool>(preTool, "IsExpanded"));

            InvokeNonPublicHandler(control, "OnTranscriptDetailToggleClick", new Button { CommandParameter = compacted }, new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await Task.Delay(100);
            compactedMessages = ReadProperty<IEnumerable<object>>(compacted, "Messages").ToArray();
            nestedPreWorkingMessage = Assert.Single(compactedMessages, message => ReadProperty<string>(message, "Id").StartsWith("oca-working:", StringComparison.Ordinal));
            nestedPreWorking = ReadProperty<object>(Assert.Single(ReadTranscriptBlocks(nestedPreWorkingMessage)), "Working");
            InvokeNonPublicHandler(control, "OnTranscriptDetailToggleClick", new Button { CommandParameter = nestedPreWorking }, new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await Task.Delay(100);
            preMessage = Assert.Single(ReadProperty<IEnumerable<object>>(nestedPreWorking, "Messages"));
            preTool = ReadProperty<object>(Assert.Single(ReadProperty<IEnumerable<object>>(preMessage, "Blocks")), "Tool");
            Assert.False(ReadProperty<bool>(preTool, "IsExpanded"));

            InvokeNonPublicHandler(control, "OnTranscriptDetailToggleClick", new Button { CommandParameter = secondWorking }, new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await Task.Delay(100);

            Assert.True(ReadProperty<bool>(secondWorking, "IsExpanded"));
            Assert.Null(fakeSession.LastCompactionRecallDescriptor);
            Assert.Contains(window.GetVisualDescendants().OfType<Control>(), element =>
                element.IsVisible
                && AutomationProperties.GetName(element) == "Compaction summary detail region");
            var secondWorkingMessage = Assert.Single(ReadProperty<IEnumerable<object>>(secondWorking, "Messages"));
            var secondWorkingTool = ReadProperty<object>(Assert.Single(ReadProperty<IEnumerable<object>>(secondWorkingMessage, "Blocks")), "Tool");
            Assert.Equal("post tool output", ReadProperty<string>(secondWorkingTool, "Output"));
            var workingDetailRegions = window.GetVisualDescendants().OfType<ItemsControl>().Where(element => element.Name == "WorkingTranscriptDetailRegion" && IsTranscriptBlockKind(element.DataContext, "Working")).ToArray();
            Assert.True(workingDetailRegions.Length >= 2, "Expanded archive and post-compaction Working rows should both expose normal transcript detail regions.");
            InvokeNonPublicHandler(control, "OnToolDetailToggleClick", new Button { CommandParameter = secondWorkingTool }, new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await Task.Delay(100);
            Assert.True(ReadProperty<bool>(secondWorkingTool, "IsExpanded"));
            InvokeNonPublicHandler(control, "OnTranscriptDetailToggleClick", new Button { CommandParameter = secondWorking }, new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await Task.Delay(100);
            Assert.False(ReadProperty<bool>(secondWorking, "IsExpanded"));
            Assert.False(ReadProperty<bool>(secondWorkingTool, "IsExpanded"));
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

    [Fact(Skip = "Superseded by descriptor-window archive materialization coverage.")]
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
            Assert.Equal("build - openai · gpt-5.5 · low", ReadProperty<string>(messages[4], "TurnFooterText"));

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
            Assert.Equal("plan - anthropic · claude-opus · thinking", ReadProperty<string>(archivedFinal, "TurnFooterText"));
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

    [Fact(Skip = "Superseded by descriptor-window archive materialization coverage.")]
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
            Assert.Contains(thirdCompactedMessages, message => string.Equals(ReadProperty<string>(message, "Id"), "msg-pre-3", StringComparison.Ordinal)
                || ReadProperty<string>(message, "Id").StartsWith("oca-working:", StringComparison.Ordinal));
            Assert.DoesNotContain(thirdCompactedMessages, message => string.Equals(ReadProperty<string>(message, "Id"), "msg-start-1", StringComparison.Ordinal));
            Assert.DoesNotContain(thirdCompactedMessages, message => string.Equals(ReadProperty<string>(message, "Id"), "msg-pre-1", StringComparison.Ordinal));
            Assert.DoesNotContain(thirdCompactedMessages, message => string.Equals(ReadProperty<string>(message, "Id"), "msg-final-1", StringComparison.Ordinal));
            Assert.DoesNotContain(thirdCompactedMessages, message => string.Equals(ReadProperty<string>(message, "Id"), "msg-start-2", StringComparison.Ordinal));
            Assert.DoesNotContain(thirdCompactedMessages, message => string.Equals(ReadProperty<string>(message, "Id"), "msg-pre-2", StringComparison.Ordinal));
            Assert.DoesNotContain(thirdCompactedMessages, message => string.Equals(ReadProperty<string>(message, "Id"), "msg-continue-2", StringComparison.Ordinal));
            Assert.DoesNotContain(thirdCompactedMessages, message => string.Equals(ReadProperty<string>(message, "Id"), "msg-replay-2", StringComparison.Ordinal));
            Assert.DoesNotContain(thirdCompactedMessages, message => string.Equals(ReadProperty<string>(message, "Id"), "msg-final-2", StringComparison.Ordinal));
            Assert.Equal(3, ReadViewModelMessages(control).SelectMany(ReadTranscriptBlocks).Count(block => IsTranscriptBlockKind(block, "CompactionSummary")));

            window.Close();
            await fakeSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact(Skip = "Superseded by descriptor-window archive materialization coverage.")]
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

    [Fact(Skip = "Superseded by descriptor-window archive materialization coverage.")]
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
            await OpenSessionMenuAsync(control);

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

    [Fact(Skip = "Superseded by descriptor-window archive materialization coverage.")]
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
            Assert.Contains("First summary chunk", ReadProperty<string>(initialCompacted, "SummaryPreview"));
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

    [Fact(Skip = "Superseded by descriptor-window archive materialization coverage.")]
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

    [Fact(Skip = "Superseded by descriptor-window archive materialization coverage.")]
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

    [Fact(Skip = "Superseded by descriptor-window archive materialization coverage.")]
    public async Task CompactionExpansionAndFallbackRecallImmediatelyDecorateExactTaskNavigation()
    {
        await _session.Dispatch(async () =>
        {
            var now = DateTimeOffset.UtcNow;
            var localTask = CreateBoundTaskFacts(71, OpenCodeToolStatus.Completed, "parent-local", "Archived task", "done");
            var localSession = FakeSession.CreateReady("parent-local");
            localSession.Messages =
            [
                CreateTestMessage("msg-local-start", OpenCodeMessageRole.User, [new OpenCodeTextMessagePart("Start")]),
                localTask.Message with { Metadata = new OpenCodeMessageMetadata(null, null) { ParentMessageId = "msg-local-start", FinishReason = "tool-calls" } },
                CreateTestMessage("msg-local-compact", OpenCodeMessageRole.User, [new OpenCodeCompactionMessagePart(true, false) { MarkerId = "marker-local", TailStartMessageId = "tail-local" }]),
                CreateTestMessage("msg-local-summary", OpenCodeMessageRole.Assistant, [new OpenCodeTextMessagePart("Local summary")], new OpenCodeMessageMetadata(null, null) { ParentMessageId = "msg-local-compact", IsSummaryMessage = true }),
                CreateTestMessage("msg-local-continue", OpenCodeMessageRole.User, [new OpenCodeTextMessagePart("continue") { IsSynthetic = true, Metadata = new Dictionary<string, string> { ["compaction_continue"] = "true" } }]),
                CreateTestMessage("msg-local-final", OpenCodeMessageRole.Assistant, [new OpenCodeTextMessagePart("Final")], new OpenCodeMessageMetadata(null, null) { ParentMessageId = "msg-local-continue", FinishReason = "stop" }),
            ];
            localSession.ChildTaskLifecycles = [localTask.Lifecycle];
            localSession.Capabilities = localSession.Capabilities with
            {
                SupportsAuthoritativeWorkBoundaries = true,
                SupportsCompactionMarkers = true,
                SupportsChildSessions = true,
                ChildSessions = [localTask.Child],
            };
            localSession.WorkBoundaries =
            [
                new OpenCodeTranscriptWorkBoundary(
                    "work-local",
                    "msg-local-start",
                    [localTask.Message.Id],
                    ["msg-local-compact"],
                    "msg-local-final",
                    OpenCodeTranscriptWorkBoundaryStatus.Complete)
                {
                    CompactionCollapse = new OpenCodeTranscriptCompactionCollapse(
                        "msg-local-compact",
                        "msg-local-summary",
                        "Local summary",
                        "Local summary",
                        [localTask.Message.Id],
                        [],
                        ["msg-local-continue"],
                        [],
                        "marker-local",
                        "tail-local"),
                },
            ];
            var localControl = new OpenCodeControl { Session = localSession };
            var localWindow = new Window { Width = 900, Height = 700, Content = localControl };
            localWindow.Show();
            await Task.Delay(100);

            var localArchiveMessage = Assert.Single(ReadViewModelMessages(localControl), message => ReadProperty<string>(message, "Id").StartsWith("oca-compacted:", StringComparison.Ordinal));
            var localArchive = ReadProperty<object>(Assert.Single(ReadTranscriptBlocks(localArchiveMessage)), "CompactionSummary");
            Assert.Empty(ReadProperty<IEnumerable<object>>(localArchive, "Messages"));
            InvokeNonPublicHandler(localControl, "OnTranscriptDetailToggleClick", new Button { CommandParameter = localArchive }, new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await Task.Delay(100);

            var localWorkingMessage = Assert.Single(ReadProperty<IEnumerable<object>>(localArchive, "Messages"), message => ReadProperty<string>(message, "Id").StartsWith("oca-working:", StringComparison.Ordinal));
            var localWorking = ReadProperty<object>(Assert.Single(ReadProperty<IEnumerable<object>>(localWorkingMessage, "Blocks")), "Working");
            var localNestedTaskMessage = Assert.Single(ReadProperty<IEnumerable<object>>(localWorking, "Messages"));
            var localNestedTask = ReadProperty<object>(Assert.Single(ReadProperty<IEnumerable<object>>(localNestedTaskMessage, "Blocks")), "Tool");
            Assert.Equal(localTask.Child.SessionId, ReadProperty<OpenCodeSessionReference>(localNestedTask, "ChildSessionNavigationTarget").SessionId);

            var recallTask = CreateBoundTaskFacts(72, OpenCodeToolStatus.Completed, "parent-recall", "Recalled task", "done");
            var recallReference = new OpenCodeCompactionRangeReference("marker-recall", "tail-recall", "msg-recall-compact");
            var recallSession = FakeSession.CreateReady("parent-recall");
            recallSession.Messages =
            [
                CreateTestMessage("msg-recall-start", OpenCodeMessageRole.User, [new OpenCodeTextMessagePart("Start")]),
                recallTask.Message with { Metadata = new OpenCodeMessageMetadata(null, null) { ParentMessageId = "msg-recall-start", FinishReason = "tool-calls" } },
                CreateTestMessage("msg-recall-placeholder", OpenCodeMessageRole.User, [new OpenCodeTextMessagePart("replay") { IsSynthetic = true, Metadata = new Dictionary<string, string> { ["compaction_replay"] = "true" } }]),
                CreateTestMessage("msg-recall-compact", OpenCodeMessageRole.User, [new OpenCodeCompactionMessagePart(true, false) { MarkerId = "marker-recall", TailStartMessageId = "tail-recall" }]),
                CreateTestMessage("msg-recall-summary", OpenCodeMessageRole.Assistant, [new OpenCodeTextMessagePart("Recall summary")], new OpenCodeMessageMetadata(null, null) { ParentMessageId = "msg-recall-compact", IsSummaryMessage = true }),
                CreateTestMessage("msg-recall-continue", OpenCodeMessageRole.User, [new OpenCodeTextMessagePart("continue") { IsSynthetic = true, Metadata = new Dictionary<string, string> { ["compaction_continue"] = "true" } }]),
                CreateTestMessage("msg-recall-final", OpenCodeMessageRole.Assistant, [new OpenCodeTextMessagePart("Final")], new OpenCodeMessageMetadata(null, null) { ParentMessageId = "msg-recall-continue", FinishReason = "stop" }),
            ];
            recallSession.ChildTaskLifecycles = [recallTask.Lifecycle];
            recallSession.Capabilities = recallSession.Capabilities with
            {
                SupportsAuthoritativeWorkBoundaries = true,
                SupportsCompactionMarkers = true,
                SupportsCompactionRecall = true,
                SupportsChildSessions = true,
                ChildSessions = [recallTask.Child],
            };
            recallSession.WorkBoundaries =
            [
                new OpenCodeTranscriptWorkBoundary(
                    "work-recall",
                    "msg-recall-start",
                    [recallTask.Message.Id, "msg-recall-placeholder"],
                    ["msg-recall-compact"],
                    "msg-recall-final",
                    OpenCodeTranscriptWorkBoundaryStatus.Complete)
                {
                    CompactionCollapse = new OpenCodeTranscriptCompactionCollapse(
                        "msg-recall-compact",
                        "msg-recall-summary",
                        "Recall summary",
                        "Recall summary",
                        ["msg-recall-placeholder"],
                        [],
                        ["msg-recall-continue"],
                        [],
                        recallReference.MarkerId,
                        recallReference.TailStartMessageId),
                },
            ];
            recallSession.CompactionRecallResult = new OpenCodeCompactedTranscriptRange(
                recallReference,
                [recallTask.Message],
                true,
                "Loaded task range.");
            var recallControl = new OpenCodeControl { Session = recallSession };
            var recallWindow = new Window { Width = 900, Height = 700, Content = recallControl };
            recallWindow.Show();
            await Task.Delay(100);

            var recallArchiveMessage = Assert.Single(ReadViewModelMessages(recallControl), message => ReadProperty<string>(message, "Id").StartsWith("oca-compacted:", StringComparison.Ordinal));
            var recallArchive = ReadProperty<object>(Assert.Single(ReadTranscriptBlocks(recallArchiveMessage)), "CompactionSummary");
            InvokeNonPublicHandler(recallControl, "OnTranscriptDetailToggleClick", new Button { CommandParameter = recallArchive }, new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await WaitUntilAsync(
                () => ReadProperty<IEnumerable<object>>(recallArchive, "Messages")
                    .SelectMany(message => ReadProperty<IEnumerable<object>>(message, "Blocks"))
                    .Any(block => ReadProperty<object?>(block, "Tool") is { } tool
                        && ReadProperty<object?>(tool, "ChildSessionNavigationTarget") is not null),
                TimeSpan.FromSeconds(3));

            var recalledTaskMessage = Assert.Single(
                ReadProperty<IEnumerable<object>>(recallArchive, "Messages"),
                message => ReadProperty<IEnumerable<object>>(message, "Blocks").Any(block => ReadProperty<object?>(block, "Tool") is not null));
            var recalledTask = ReadProperty<object>(Assert.Single(
                ReadProperty<IEnumerable<object>>(recalledTaskMessage, "Blocks"),
                block => ReadProperty<object?>(block, "Tool") is not null), "Tool");
            Assert.Equal(recallTask.Child.SessionId, ReadProperty<OpenCodeSessionReference>(recalledTask, "ChildSessionNavigationTarget").SessionId);

            localWindow.Close();
            recallWindow.Close();
            await localSession.DisposeAsync();
            await recallSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ImportedPresentationStateIgnoresVolatileCompactionSummaryExpansion()
    {
        await _session.Dispatch(async () =>
        {
            var now = DateTimeOffset.UtcNow;
            var messages = new[]
            {
                new OpenCodeMessage("msg-start", OpenCodeMessageRole.User, now.AddMinutes(-6), [new OpenCodeTextMessagePart("Start work")], new OpenCodeMessageMetadata(null, null), Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage("msg-pre", OpenCodeMessageRole.Assistant, now.AddMinutes(-5), [new OpenCodeToolMessagePart("call-pre", "bash", OpenCodeToolStatus.Completed, "pre tool", "pre tool output", null)], new OpenCodeMessageMetadata(null, null) { ParentMessageId = "msg-start", FinishReason = "tool-calls" }, Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage("msg-compact", OpenCodeMessageRole.User, now.AddMinutes(-4), [new OpenCodeCompactionMessagePart(true, false) { MarkerId = "marker-1", TailStartMessageId = "tail-1" }], new OpenCodeMessageMetadata(null, null), Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage("msg-summary", OpenCodeMessageRole.Assistant, now.AddMinutes(-3), [new OpenCodeTextMessagePart("Summary preview with full details")], new OpenCodeMessageMetadata(null, null) { ParentMessageId = "msg-compact", IsSummaryMessage = true }, Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.Copy),
                new OpenCodeMessage("msg-continue", OpenCodeMessageRole.User, now.AddMinutes(-2), [new OpenCodeTextMessagePart("continue") { IsSynthetic = true, Metadata = new Dictionary<string, string> { ["compaction_continue"] = "true" } }], new OpenCodeMessageMetadata(null, null), Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage("msg-final", OpenCodeMessageRole.Assistant, now, [new OpenCodeTextMessagePart("Final answer")], new OpenCodeMessageMetadata(null, null) { ParentMessageId = "msg-continue", FinishReason = "stop" }, Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.Copy),
            };
            var capabilities = new OpenCodeSessionCapabilities
            {
                SupportsAuthoritativeWorkBoundaries = true,
                SupportsCompactionMarkers = true,
                SupportsMessageActions = true,
            };
            var boundaries = new[]
            {
                new OpenCodeTranscriptWorkBoundary("work-1", "msg-start", ["msg-pre"], ["msg-compact"], "msg-final", OpenCodeTranscriptWorkBoundaryStatus.Complete)
                {
                    CompactionCollapse = new OpenCodeTranscriptCompactionCollapse("msg-compact", "msg-summary", "Summary preview", "Summary preview with full details", ["msg-pre"], [], ["msg-continue"], [], "marker-1", "tail-1"),
                },
            };
            var compactionMessageId = OpenCodeTranscriptProjectionKeys.CreateCompactionSummaryMessageId("work-1:msg-compact:msg-summary");
            var importedVolatileState = new OpenCodeTranscriptPresentationState(
            [
                new OpenCodeTranscriptDetailExpansionState(OpenCodeTranscriptProjectionKeys.CreateCompactionSummaryExpansionKey(compactionMessageId), true, now),
                new OpenCodeTranscriptDetailExpansionState("v1:reasoning|message:msg-summary|part:0", true, now),
                new OpenCodeTranscriptDetailExpansionState("v1:unknown|message:msg-summary", true, now),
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
                messages,
                Array.Empty<OpenCodeToolActivity>(),
                capabilities,
                null,
                null,
                null,
                null,
                null,
                Array.Empty<OpenCodeSnapshotCheckpointReference>(),
                Array.Empty<OpenCodeSnapshotNotice>())
            {
                WorkBoundaries = boundaries,
                TranscriptPresentationState = importedVolatileState,
            };
            var importSession = FakeSession.CreateWithState(OpenCodeSessionState.Ready, "Ready");
            importSession.WorkBoundaries = boundaries;
            var control = new OpenCodeControl { Session = importSession };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show();
            await control.ImportSessionSnapshotAsync(snapshot);
            await Task.Delay(150);

            var archiveMessage = ReadViewModelMessages(control).Single(message => ReadProperty<string>(message, "Id").StartsWith("oca-compacted:", StringComparison.Ordinal));
            var compacted = ReadProperty<object>(Assert.Single(ReadTranscriptBlocks(archiveMessage)), "CompactionSummary");
            Assert.False(ReadProperty<bool>(compacted, "IsExpanded"));
            Assert.DoesNotContain("pre tool output", VisibleText(window));

            var exported = await control.ExportSessionSnapshotAsync();
            var exportedKeys = exported.TranscriptPresentationState?.DetailExpansionStates.Select(state => state.DetailKey).ToArray() ?? [];
            Assert.DoesNotContain(exportedKeys, key => key.StartsWith("v1:compaction-summary|", StringComparison.Ordinal));
            Assert.DoesNotContain(exportedKeys, key => key.StartsWith("v1:reasoning|", StringComparison.Ordinal));
            Assert.DoesNotContain(exportedKeys, key => key.StartsWith("v1:unknown|", StringComparison.Ordinal));

            window.Close();
            await importSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }

    [Fact(Skip = "Superseded by body-free snapshot and archive drain coverage.")]
    public async Task SameControlSnapshotImportClearsRealizedCompactionNestedExpansionState()
    {
        await _session.Dispatch(async () =>
        {
            var now = DateTimeOffset.UtcNow;
            var messages = new[]
            {
                new OpenCodeMessage("msg-start", OpenCodeMessageRole.User, now.AddMinutes(-6), [new OpenCodeTextMessagePart("Start work")], new OpenCodeMessageMetadata(null, null), Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage("msg-pre", OpenCodeMessageRole.Assistant, now.AddMinutes(-5), [new OpenCodeToolMessagePart("call-pre", "bash", OpenCodeToolStatus.Completed, "pre tool", "pre tool output", null)], new OpenCodeMessageMetadata(null, null) { ParentMessageId = "msg-start", FinishReason = "tool-calls" }, Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage("msg-compact", OpenCodeMessageRole.User, now.AddMinutes(-4), [new OpenCodeCompactionMessagePart(true, false) { MarkerId = "marker-1", TailStartMessageId = "tail-1" }], new OpenCodeMessageMetadata(null, null), Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage("msg-summary", OpenCodeMessageRole.Assistant, now.AddMinutes(-3), [new OpenCodeTextMessagePart("Summary preview with full details")], new OpenCodeMessageMetadata(null, null) { ParentMessageId = "msg-compact", IsSummaryMessage = true }, Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.Copy),
                new OpenCodeMessage("msg-continue", OpenCodeMessageRole.User, now.AddMinutes(-2), [new OpenCodeTextMessagePart("continue") { IsSynthetic = true, Metadata = new Dictionary<string, string> { ["compaction_continue"] = "true" } }], new OpenCodeMessageMetadata(null, null), Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.None),
                new OpenCodeMessage("msg-final", OpenCodeMessageRole.Assistant, now, [new OpenCodeTextMessagePart("Final answer")], new OpenCodeMessageMetadata(null, null) { ParentMessageId = "msg-continue", FinishReason = "stop" }, Array.Empty<OpenCodeDiagnosticItem>(), OpenCodeMessageActionAvailability.Copy),
            };
            var capabilities = new OpenCodeSessionCapabilities
            {
                SupportsAuthoritativeWorkBoundaries = true,
                SupportsCompactionMarkers = true,
                SupportsMessageActions = true,
            };
            var boundaries = new[]
            {
                new OpenCodeTranscriptWorkBoundary("work-1", "msg-start", ["msg-pre"], ["msg-compact"], "msg-final", OpenCodeTranscriptWorkBoundaryStatus.Complete)
                {
                    CompactionCollapse = new OpenCodeTranscriptCompactionCollapse("msg-compact", "msg-summary", "Summary preview", "Summary preview with full details", ["msg-pre"], [], ["msg-continue"], [], "marker-1", "tail-1"),
                },
            };
            var session = FakeSession.CreateWithState(OpenCodeSessionState.Ready, "Ready");
            session.Messages = messages;
            session.Capabilities = capabilities;
            session.WorkBoundaries = boundaries;
            var control = new OpenCodeControl { Session = session };
            var window = new Window { Width = 900, Height = 700, Content = control };

            window.Show();
            await Task.Delay(100);

            var archiveMessage = ReadViewModelMessages(control).Single(message => ReadProperty<string>(message, "Id").StartsWith("oca-compacted:", StringComparison.Ordinal));
            var compacted = ReadProperty<object>(Assert.Single(ReadTranscriptBlocks(archiveMessage)), "CompactionSummary");
            InvokeNonPublicHandler(control, "OnTranscriptDetailToggleClick", new Button { CommandParameter = compacted }, new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await Task.Delay(100);
            Assert.True(ReadProperty<bool>(compacted, "IsExpanded"));

            var nestedWorkingMessage = ReadProperty<IEnumerable<object>>(compacted, "Messages").Single(message => ReadProperty<string>(message, "Id").StartsWith("oca-working:", StringComparison.Ordinal));
            var nestedWorking = ReadProperty<object>(Assert.Single(ReadTranscriptBlocks(nestedWorkingMessage)), "Working");
            InvokeNonPublicHandler(control, "OnTranscriptDetailToggleClick", new Button { CommandParameter = nestedWorking }, new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await Task.Delay(100);
            Assert.True(ReadProperty<bool>(nestedWorking, "IsExpanded"));
            var nestedToolMessage = Assert.Single(ReadProperty<IEnumerable<object>>(nestedWorking, "Messages"));
            var nestedTool = ReadProperty<object>(Assert.Single(ReadProperty<IEnumerable<object>>(nestedToolMessage, "Blocks")), "Tool");
            InvokeNonPublicHandler(control, "OnToolDetailToggleClick", new Button { CommandParameter = nestedTool }, new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await Task.Delay(100);
            Assert.True(ReadProperty<bool>(nestedTool, "IsExpanded"));
            Assert.Contains("pre tool output", VisibleText(window));

            var compactionMessageId = OpenCodeTranscriptProjectionKeys.CreateCompactionSummaryMessageId("work-1:msg-compact:msg-summary");
            var importedVolatileState = new OpenCodeTranscriptPresentationState(
            [
                new OpenCodeTranscriptDetailExpansionState(OpenCodeTranscriptProjectionKeys.CreateCompactionSummaryExpansionKey(compactionMessageId), true, now),
                new OpenCodeTranscriptDetailExpansionState("v1:reasoning|message:msg-summary|part:0", true, now),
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
                messages,
                Array.Empty<OpenCodeToolActivity>(),
                capabilities,
                null,
                null,
                null,
                null,
                null,
                Array.Empty<OpenCodeSnapshotCheckpointReference>(),
                Array.Empty<OpenCodeSnapshotNotice>())
            {
                WorkBoundaries = boundaries,
                TranscriptPresentationState = importedVolatileState,
            };

            await control.ImportSessionSnapshotAsync(snapshot);
            await Task.Delay(150);

            var importedArchiveMessage = ReadViewModelMessages(control).Single(message => ReadProperty<string>(message, "Id").StartsWith("oca-compacted:", StringComparison.Ordinal));
            var importedCompacted = ReadProperty<object>(Assert.Single(ReadTranscriptBlocks(importedArchiveMessage)), "CompactionSummary");
            Assert.False(ReadProperty<bool>(importedCompacted, "IsExpanded"));
            Assert.DoesNotContain("pre tool output", VisibleText(window));

            InvokeNonPublicHandler(control, "OnTranscriptDetailToggleClick", new Button { CommandParameter = importedCompacted }, new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await Task.Delay(100);

            var reopenedWorkingMessage = ReadProperty<IEnumerable<object>>(importedCompacted, "Messages").Single(message => ReadProperty<string>(message, "Id").StartsWith("oca-working:", StringComparison.Ordinal));
            var reopenedWorking = ReadProperty<object>(Assert.Single(ReadTranscriptBlocks(reopenedWorkingMessage)), "Working");
            Assert.False(ReadProperty<bool>(reopenedWorking, "IsExpanded"));
            InvokeNonPublicHandler(control, "OnTranscriptDetailToggleClick", new Button { CommandParameter = reopenedWorking }, new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await Task.Delay(100);
            var reopenedToolMessage = Assert.Single(ReadProperty<IEnumerable<object>>(reopenedWorking, "Messages"));
            var reopenedTool = ReadProperty<object>(Assert.Single(ReadProperty<IEnumerable<object>>(reopenedToolMessage, "Blocks")), "Tool");
            Assert.False(ReadProperty<bool>(reopenedTool, "IsExpanded"));
            Assert.DoesNotContain("pre tool output", VisibleText(window));

            window.Close();
            await session.DisposeAsync();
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
            var exportNestedMessage = Assert.Single(ReadProperty<IEnumerable<object>>(exportWorking, "Messages"));
            var exportNestedTool = ReadProperty<object>(Assert.Single(ReadProperty<IEnumerable<object>>(exportNestedMessage, "Blocks")), "Tool");
            InvokeNonPublicHandler(exportControl, "OnToolDetailToggleClick", new Button { CommandParameter = exportNestedTool }, new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await Task.Delay(50);
            Assert.True(ReadProperty<bool>(exportNestedTool, "IsExpanded"));

            exportSession.RaiseChanged(OpenCodeSessionChangeKind.Transcript);
            await Task.Delay(100);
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
            importSession.WorkBoundaries = exportSession.WorkBoundaries;
            var importControl = new OpenCodeControl { Session = importSession };
            var importWindow = new Window { Width = 900, Height = 700, Content = importControl };

            importWindow.Show();
            await importControl.ImportSessionSnapshotAsync(snapshot);
            await Task.Delay(150);

            var importedWorkingMessage = ReadViewModelMessages(importControl).Single(message => ReadProperty<string>(message, "Id").StartsWith("oca-working:", StringComparison.Ordinal));
            var importedWorking = ReadProperty<object>(Assert.Single(ReadTranscriptBlocks(importedWorkingMessage)), "Working");
            Assert.True(ReadProperty<bool>(importedWorking, "IsExpanded"));
            var importedNestedMessage = Assert.Single(ReadProperty<IEnumerable<object>>(importedWorking, "Messages"));
            var importedNestedTool = ReadProperty<object>(Assert.Single(ReadProperty<IEnumerable<object>>(importedNestedMessage, "Blocks")), "Tool");
            Assert.True(ReadProperty<bool>(importedNestedTool, "IsExpanded"));

            importWindow.Close();
            await exportSession.DisposeAsync();
            await importSession.DisposeAsync();
            return true;
        }, CancellationToken.None);
    }
}
