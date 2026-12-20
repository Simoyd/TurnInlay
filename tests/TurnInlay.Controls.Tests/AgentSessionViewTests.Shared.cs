using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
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
using TurnInlay.Testing;
using ShapeEllipse = Avalonia.Controls.Shapes.Ellipse;
using ShapePath = Avalonia.Controls.Shapes.Path;

namespace TurnInlay.Controls.Tests;

public sealed partial class AgentSessionViewTests : IClassFixture<AgentSessionViewTests.HeadlessFixture>
{
    private readonly SharedHeadlessTestSession _session;

    public AgentSessionViewTests(HeadlessFixture fixture)
    {
        _session = fixture.Headless;
    }

    public sealed class HeadlessFixture : IDisposable
    {
        internal SharedHeadlessTestSession Headless { get; } = new(typeof(HeadlessTestApp));

        public void Dispose()
        {
            Headless.Dispose();
        }
    }

    private static TurnInlayCompactionSummaryViewItem CreateCompactionSummaryViewItem(bool canRecall, IReadOnlyList<TurnInlayMessage> localMessages)
    {
        var messageCount = Math.Max(1, localMessages.Count);
        return new TurnInlayCompactionSummaryViewItem(
            "v1:test-compaction-summary",
            "Summary preview",
            CreateCompactionRegionDescriptor("msg-start", "marker-1", messageCount, messageCount, "msg-summary", "Summary preview"),
            canRecall);
    }

    private static TurnInlayCompactionRegionDescriptor CreateCompactionRegionDescriptor(
        string startMessageId,
        string markerId,
        int physicalMessageCount,
        int semanticMessageCount,
        string summaryMessageId,
        string summaryPreview,
        DateTimeOffset? startCreatedAt = null,
        DateTimeOffset? markerCreatedAt = null,
        string? precedingSummaryMessageId = null)
    {
        var start = startCreatedAt ?? DateTimeOffset.UnixEpoch;
        return new TurnInlayCompactionRegionDescriptor(
            startMessageId,
            start,
            markerId,
            markerCreatedAt ?? start.AddMilliseconds(1),
            physicalMessageCount,
            semanticMessageCount,
            summaryMessageId,
            summaryPreview)
        {
            PrecedingSummaryMessageId = precedingSummaryMessageId,
        };
    }

    private static TurnInlayMessage CreateTestMessage(
        string id,
        TurnInlayMessageRole role,
        IReadOnlyList<TurnInlayMessagePart> parts,
        TurnInlayMessageMetadata? metadata = null)
    {
        return new TurnInlayMessage(
            id,
            role,
            DateTimeOffset.UtcNow,
            parts,
            metadata ?? new TurnInlayMessageMetadata(null, null),
            Array.Empty<TurnInlayDiagnosticItem>(),
            TurnInlayMessageActionAvailability.None);
    }

    private static TurnInlayChildTaskLifecycle CreateExactTaskLifecycle(
        TurnInlaySessionReference child,
        string parentSessionId,
        string sourceMessageId,
        string toolCallId,
        TurnInlayToolStatus status,
        DateTimeOffset timestamp,
        string originAgent = "general",
        TurnInlayTaskInputClassification inputClassification = TurnInlayTaskInputClassification.Fresh)
    {
        return new TurnInlayChildTaskLifecycle(
            child,
            parentSessionId,
            sourceMessageId,
            toolCallId,
            status,
            timestamp)
        {
            Authority = TurnInlayTaskBindingAuthority.ExactLiveOrigin,
            OriginAgent = originAgent,
            OriginBackground = false,
            InputClassification = inputClassification,
        };
    }

    private sealed class TemporaryDirectory : IDisposable
    {
        private TemporaryDirectory(string path)
        {
            Path = path;
            Directory.CreateDirectory(path);
        }

        public string Path { get; }

        public static TemporaryDirectory Create()
        {
            return new TemporaryDirectory(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "TurnInlay.Controls.Tests", Guid.NewGuid().ToString("N")));
        }

        public void Dispose()
        {
            if (Directory.Exists(Path))
            {
                Directory.Delete(Path, recursive: true);
            }
        }
    }

    private sealed class FakeSession : ITurnInlaySession, ITurnInlayPromptSubmissionSession, ITurnInlayActiveRunPromptSession, ITurnInlayStagedContextSession, ITurnInlayStagedContextStatusSession, ITurnInlayVisibleContextSession, ITurnInlaySnapshotSession, ITurnInlayAgentSession, ITurnInlayCommandSession, ITurnInlayShellCommandSession, ITurnInlayFileMentionSession, ITurnInlayConversationLifecycleSession, ITurnInlayTranscriptHistorySession, ITurnInlayRuntimeActionSession, ITurnInlayTaskProgressSession, ITurnInlayApprovalHistorySession, ITurnInlayChildTaskLifecycleSession, ITurnInlayChildTaskActivitySession, ITurnInlayRoutedPendingInteractionSession, ITurnInlayBackgroundActivitySession
    {
        public Func<TurnInlayTranscriptInput, TurnInlayTranscriptInput>? OnCaptureTranscriptInput { get; set; }

        public TurnInlayTranscriptInput CaptureTranscriptInput()
        {
            var input = new TurnInlayTranscriptInput(SessionId, Messages, State, Capabilities)
            {
                Baseline = TranscriptBaseline, SelectedRegion = SelectedCompactionRegion,
                RetiredOwnerIds = PhysicallyRetiredTranscriptOwnerIds, TodoItems = TodoItems,
                ChildTasks = ChildTaskLifecycles, ChildTaskActivity = ChildTaskActivitySummaries,
            };
            return OnCaptureTranscriptInput?.Invoke(input) ?? input;
        }
        private readonly object _compactionSelectionGate = new();
        private TurnInlayTranscriptBaseline? _transcriptBaseline;
        private IReadOnlyList<TurnInlayMessage> _messages = Array.Empty<TurnInlayMessage>();
        private TaskCompletionSource _compactionSelectionDrain = CreateCompletedCompactionSelectionDrain();
        private int _activeCompactionSelectionCount;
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

        private static TaskCompletionSource CreateCompletedCompactionSelectionDrain()
        {
            var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            completion.SetResult();
            return completion;
        }

        public static FakeSession CreateReady(string sessionId = "ses-test")
        {
            return new FakeSession { SessionId = sessionId };
        }

        public string SessionId { get; private set; } = "ses-test";

        public string? ExecutionDirectory { get; set; }

        public string? Title { get; private set; }

        public TurnInlaySessionState State { get; private set; } = TurnInlaySessionState.Ready;

        public string StatusText { get; private set; } = "Ready";

        public bool IsBusy => State != TurnInlaySessionState.Ready;

        public bool CanCancel { get; private set; }

        public bool CanSubmitActiveRunPrompt => Capabilities.SupportsActiveRunPromptFollowUp
                                                && CanCancel
                                                && State is TurnInlaySessionState.Running or TurnInlaySessionState.WaitingForTool;

        public string? LastError { get; private set; }

        public IReadOnlyList<TurnInlayMessage> Messages
        {
            get => _messages;
            set
            {
                _messages = value;
                if (_transcriptBaseline is not null)
                {
                    _transcriptBaseline = _transcriptBaseline with
                    {
                        CurrentRows = CreateSemanticRows(value),
                    };
                }
            }
        }

        public IReadOnlyList<TurnInlayToolActivity> ToolActivities { get; private set; } = Array.Empty<TurnInlayToolActivity>();

        public IReadOnlyList<TurnInlayChildTaskLifecycle> ChildTaskLifecycles { get; set; } = Array.Empty<TurnInlayChildTaskLifecycle>();

        public IReadOnlyList<TurnInlayBackgroundActivity> BackgroundActivities { get; set; } = [];
        public Func<TurnInlayBackgroundActivity, long, int, CancellationToken, Task<TurnInlayBackgroundShellOutputPage>>? ReadShellOutput { get; set; }
        public Task<TurnInlayBackgroundShellOutputPage> ReadBackgroundShellOutputAsync(TurnInlayBackgroundActivity activity, long cursor, int limit, CancellationToken cancellationToken = default) =>
            ReadShellOutput!(activity, cursor, limit, cancellationToken);

        public IReadOnlyDictionary<TurnInlaySessionBoundTaskKey, TurnInlayTaskActivitySummary> ChildTaskActivitySummaries { get; set; } = new Dictionary<TurnInlaySessionBoundTaskKey, TurnInlayTaskActivitySummary>();

        public IReadOnlyList<TurnInlayTodoItem> TodoItems { get; set; } = Array.Empty<TurnInlayTodoItem>();

        public TurnInlayTranscriptBaseline TranscriptBaseline
        {
            get => WithSemanticRows(_transcriptBaseline ?? new TurnInlayTranscriptBaseline(Array.Empty<TurnInlayCompactionRegionDescriptor>()), Messages);
            set => _transcriptBaseline = value;
        }

        private static TurnInlayTranscriptBaseline WithSemanticRows(
            TurnInlayTranscriptBaseline baseline,
            IReadOnlyList<TurnInlayMessage> messages)
        {
            if (baseline.CurrentRows.Count > 0 || messages.Count == 0)
            {
                return baseline;
            }

            return baseline with
            {
                CurrentRows = CreateSemanticRows(messages),
            };
        }

        private static IReadOnlyList<TurnInlayTranscriptSemanticRow> CreateSemanticRows(IReadOnlyList<TurnInlayMessage> messages) =>
            messages.Select(message => new TurnInlayTranscriptSemanticRow(
                    message.Id,
                    message.Role == TurnInlayMessageRole.Assistant
                        ? TurnInlayTranscriptSemanticRowKind.Final
                        : TurnInlayTranscriptSemanticRowKind.Ordinary,
                    message))
                .ToArray();

        public void SetSemanticRows(params (string MessageId, TurnInlayTranscriptSemanticRowKind Kind, string? SourceMessageId)[] overrides)
        {
            var byMessageId = overrides.ToDictionary(static item => item.MessageId, StringComparer.Ordinal);
            _transcriptBaseline = new TurnInlayTranscriptBaseline(Array.Empty<TurnInlayCompactionRegionDescriptor>())
            {
                CurrentRows = Messages.Select(message =>
                {
                    if (!byMessageId.TryGetValue(message.Id, out var item))
                    {
                        return new TurnInlayTranscriptSemanticRow(
                            message.Id,
                            message.Role == TurnInlayMessageRole.Assistant
                                ? TurnInlayTranscriptSemanticRowKind.Final
                                : TurnInlayTranscriptSemanticRowKind.Ordinary,
                            message);
                    }

                    return new TurnInlayTranscriptSemanticRow(message.Id, item.Kind, message)
                    {
                        SourceMessageId = item.SourceMessageId,
                    };
                }).ToArray(),
            };
        }

        public TurnInlayCompactionRegionBody SelectedCompactionRegion { get; private set; } = TurnInlayCompactionRegionBody.Empty;

        public IReadOnlySet<string> PhysicallyRetiredTranscriptOwnerIds { get; set; } = new HashSet<string>(StringComparer.Ordinal);

        public IReadOnlyList<TurnInlayApprovalHistoryRecord> ApprovalHistory { get; private set; } = Array.Empty<TurnInlayApprovalHistoryRecord>();

        public TurnInlayApprovalRequest? PendingApproval { get; private set; }

        public TurnInlayQuestionRequest? PendingQuestion { get; private set; }

        public TurnInlaySessionCapabilities Capabilities { get; set; } = TurnInlaySessionCapabilities.Empty;

        public event EventHandler<TurnInlaySessionChangedEventArgs>? Changed;

        public TurnInlayApprovalDecision? LastApprovalDecision { get; private set; }

        public TurnInlayApprovalDecision? LastRoutedApprovalDecision { get; private set; }

        public int ApprovalDecisionCount { get; private set; }

        public int RoutedApprovalDecisionCount { get; private set; }

        public TurnInlayQuestionResponse? LastQuestionResponse { get; private set; }

        public TurnInlayQuestionResponse? LastRoutedQuestionResponse { get; private set; }

        public string? LastRoutedQuestionRejectRequestId { get; private set; }

        public string? LastQuestionRejectRequestId { get; private set; }

        public TurnInlayPromptSubmission? LastPromptSubmission { get; private set; }

        public TurnInlayPromptSubmission? LastActiveRunPromptSubmission { get; private set; }

        public TurnInlayStagedContext? LastStagedContext { get; private set; }

        public TurnInlayVisibleContext? LastVisibleContext { get; private set; }

        public TurnInlayStagedContextStatus StagedContextStatus { get; private set; } = TurnInlayStagedContextStatus.Empty;

        public string? LastSubmittedText { get; private set; }

        public TurnInlayCommandInvocation? LastCommandInvocation { get; private set; }

        public TurnInlayShellCommandInvocation? LastShellCommandInvocation { get; private set; }

        public string? LastSelectedAgent { get; private set; }

        public TurnInlayModelSelection? LastSelectedModel { get; private set; }

        public string? LastSelectedVariant { get; private set; }

        public IReadOnlyList<TurnInlayFileMentionOption>? FileMentionOptions { get; set; }
        public Func<string, CancellationToken, Task<IReadOnlyList<TurnInlayFileMentionOption>>>? FileSearch { get; set; }

        public TurnInlayRuntimeActionKind? LastRuntimeAction { get; private set; }

        public int RuntimeActionCallCount { get; private set; }

        public string? LastRuntimeActionSourceMessageId { get; private set; }

        public Uri? RuntimeActionShareUri { get; set; }

        public TaskCompletionSource<bool>? RuntimeActionRelease { get; set; }
        public TurnInlayEditablePrompt? RuntimeActionRestoredPrompt { get; set; }

        public TurnInlayCompactionRegionDescriptor? LastSelectedRegionDescriptor { get; private set; }

        public TurnInlayCompactionRegionBody? CompactionRegionResult { get; set; }

        public Func<TurnInlayCompactionRegionDescriptor, CancellationToken, Task<TurnInlayCompactionRegionBody>>? CompactionRegionHandler { get; set; }

        public int CompactionRegionLoadCallCount { get; private set; }

        public int SubmitAsyncCallCount { get; private set; }

        public int ActiveRunSubmitAsyncCallCount { get; private set; }

        public int StageContextAsyncCallCount { get; private set; }

        public int AppendVisibleContextAsyncCallCount { get; private set; }

        public int CancelAsyncCallCount { get; private set; }

        public int RetryLastTurnAsyncCallCount { get; private set; }

        public int SetVariantAsyncCallCount { get; private set; }

        public int StartNewConversationAsyncCallCount { get; private set; }

        public int DisposeAsyncCallCount { get; private set; }

        public int TranscriptPresentationAttachCallCount { get; private set; }

        public int TranscriptPresentationDetachCallCount { get; private set; }

        public object? TranscriptPresentationOwner { get; private set; }

        public Exception? SubmitException { get; set; }

        public TaskCompletionSource<bool>? SubmitStarted { get; set; }

        public TaskCompletionSource<bool>? SubmitRelease { get; set; }

        public Exception? CommandException { get; set; }

        public Exception? ShellException { get; set; }

        public Exception? RuntimeActionException { get; set; }

        public Exception? RetryException { get; set; }

        public Exception? ImportSnapshotException { get; set; }

        public TaskCompletionSource<bool>? LoadApprovalHistoryStarted { get; set; }

        public TaskCompletionSource<IReadOnlyList<TurnInlayApprovalHistoryRecord>>? LoadApprovalHistoryRelease { get; set; }

        public TurnInlayApprovalRequest? RoutedChildApproval { get; private set; }

        public TurnInlayQuestionRequest? RoutedChildQuestion { get; private set; }

        public TurnInlayApprovalRequest? RoutedPendingApproval => RoutedChildApproval;

        public TurnInlayQuestionRequest? RoutedPendingQuestion => RoutedChildQuestion;

        public static FakeSession CreateBaseline()
        {
            var session = new FakeSession
            {
                State = TurnInlaySessionState.WaitingForApproval,
                StatusText = "Waiting for approval",
                CanCancel = true,
                Messages =
                [
                    new TurnInlayMessage(
                        "msg-user",
                        TurnInlayMessageRole.User,
                        DateTimeOffset.UtcNow.AddMinutes(-1),
                        [new TurnInlayTextMessagePart("Inspect the repo")],
                        new TurnInlayMessageMetadata(new TurnInlayModelSelection("openai", "gpt-5.4-mini-fast"), "build"),
                        Array.Empty<TurnInlayDiagnosticItem>(),
                        TurnInlayMessageActionAvailability.Copy | TurnInlayMessageActionAvailability.Retry),
                    new TurnInlayMessage(
                        "msg-assistant",
                        TurnInlayMessageRole.Assistant,
                        DateTimeOffset.UtcNow,
                        [new TurnInlayTextMessagePart("I need approval before editing files.")],
                        new TurnInlayMessageMetadata(new TurnInlayModelSelection("openai", "gpt-5.4-mini-fast"), "build"),
                        Array.Empty<TurnInlayDiagnosticItem>(),
                        TurnInlayMessageActionAvailability.Copy),
                ],
                ToolActivities =
                [
                    new TurnInlayToolActivity("call-1", "bash", TurnInlayToolStatus.Running, "Checking repo", "git status --short", DateTimeOffset.UtcNow),
                ],
                PendingApproval = new TurnInlayApprovalRequest(
                    "perm-1",
                    "ses-test",
                    "edit",
                    ["src/**"],
                    "call-1",
                    "msg-assistant",
                    new Dictionary<string, string>()),
                Capabilities = new TurnInlaySessionCapabilities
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
                State = TurnInlaySessionState.Ready,
                StatusText = "Ready",
                Messages =
                [
                    new TurnInlayMessage(
                        "msg-pong",
                        TurnInlayMessageRole.Assistant,
                        DateTimeOffset.UtcNow,
                        [new TurnInlayTextMessagePart("pong")],
                        new TurnInlayMessageMetadata(new TurnInlayModelSelection("openai", "gpt-5.4-mini-fast"), "build"),
                        Array.Empty<TurnInlayDiagnosticItem>(),
                        TurnInlayMessageActionAvailability.Copy),
                ],
                Capabilities = new TurnInlaySessionCapabilities
                {
                    SupportsMessageActions = true,
                },
            };
        }

        public static FakeSession CreateRich()
        {
            var models = new[]
            {
                new TurnInlayModelOption("openai", "gpt-5.4-mini-fast", "GPT 5.4 Mini Fast", ["balanced", "deep"], true)
                {
                    ProviderName = "OpenAI",
                    ContextWindowTokens = 409_600,
                },
                new TurnInlayModelOption("anthropic", "claude-opus", "Claude Opus", ["thinking"], true)
                {
                    ProviderName = "Anthropic",
                    ContextWindowTokens = 200_000,
                },
            };

            return new FakeSession
            {
                State = TurnInlaySessionState.Ready,
                StatusText = "Ready",
                Messages =
                [
                    new TurnInlayMessage(
                        "msg-rich",
                        TurnInlayMessageRole.Assistant,
                        DateTimeOffset.UtcNow,
                        [
                            new TurnInlayReasoningMessagePart("Reasoning trace"),
                            new TurnInlayTextMessagePart("Summary"),
                            new TurnInlayCompactionMessagePart(true, false),
                        ],
                        new TurnInlayMessageMetadata(new TurnInlayModelSelection("openai", "gpt-5.4-mini-fast", "balanced"), "build"),
                        [new TurnInlayDiagnosticItem("tokens.total", "4100")],
                        TurnInlayMessageActionAvailability.Copy),
                ],
                Capabilities = new TurnInlaySessionCapabilities
                {
                    SupportsModelSelection = true,
                    SupportsVariantSelection = true,
                    SupportsReasoning = true,
                    SupportsCompactionMarkers = true,
                    SupportsDiagnostics = true,
                    SupportsMessageActions = true,
                    AvailableModels = models,
                    CurrentModel = new TurnInlayModelSelection("openai", "gpt-5.4-mini-fast", "balanced"),
                    AvailableVariants = ["balanced", "deep"],
                    CurrentVariant = "balanced",
                },
            };
        }

        public static FakeSession CreateRichWithActiveTool()
        {
            var session = CreateRich();
            session.State = TurnInlaySessionState.WaitingForTool;
            session.StatusText = "Running tools";
            session.CanCancel = true;
            session.ToolActivities =
            [
                new TurnInlayToolActivity("call-1", "bash", TurnInlayToolStatus.Running, "Checking repo", "git status --short", DateTimeOffset.UtcNow),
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
                    new TurnInlayAgentOption("build", "Build and modify code", TurnInlayAgentMode.Primary, true, false),
                    new TurnInlayAgentOption("plan", "Plan implementation work", TurnInlayAgentMode.Primary, true, false),
                    new TurnInlayAgentOption("explore", "Inspect code without edits", TurnInlayAgentMode.Subagent, true, false),
                ],
                CurrentAgent = "build",
                AvailableCommands =
                [
                    new TurnInlayCommandOption("review", "Review the current changes", TurnInlayCommandSource.RuntimeCommand),
                    new TurnInlayCommandOption("test", "Run test guidance", TurnInlayCommandSource.RuntimeCommand),
                ],
            };
            return session;
        }

        public static FakeSession CreateRuntimeReadyNoActiveSession()
        {
            return new FakeSession
            {
                SessionId = string.Empty,
                State = TurnInlaySessionState.Ready,
                StatusText = "Runtime ready",
                Capabilities = new TurnInlaySessionCapabilities
                {
                    SupportsAgentSelection = true,
                    SupportsSlashCommands = true,
                    SupportsShellCommands = true,
                    AvailableAgents =
                    [
                        new TurnInlayAgentOption("build", "Build and modify code", TurnInlayAgentMode.Primary, true, false),
                    ],
                    AvailableCommands =
                    [
                        new TurnInlayCommandOption("review", "Review the current changes", TurnInlayCommandSource.RuntimeCommand),
                    ],
                },
            };
        }

        public void SetCanCancelForTest(bool canCancel)
        {
            CanCancel = canCancel;
        }

        public void SetStateForTest(TurnInlaySessionState state, string statusText, TurnInlaySessionChangeKind changeKind = TurnInlaySessionChangeKind.State)
        {
            State = state;
            StatusText = statusText;
            CanCancel = state is TurnInlaySessionState.Running or TurnInlaySessionState.WaitingForTool or TurnInlaySessionState.WaitingForApproval or TurnInlaySessionState.Cancelling;
            RaiseChanged(changeKind);
        }

        public void SetErrorForTest(TurnInlaySessionState state, string? error)
        {
            LastError = error;
            SetStateForTest(state, error ?? state.ToString(), TurnInlaySessionChangeKind.State | TurnInlaySessionChangeKind.Error);
        }

        public static FakeSession CreateWithState(TurnInlaySessionState state, string? statusText = null)
        {
            return new FakeSession
            {
                State = state,
                StatusText = statusText ?? state.ToString(),
                CanCancel = state is TurnInlaySessionState.Running or TurnInlaySessionState.WaitingForTool or TurnInlaySessionState.WaitingForApproval or TurnInlaySessionState.Cancelling,
            };
        }

        public static FakeSession CreateLongTranscript(int count, bool includeCompactionMarkers = false)
        {
            var start = DateTimeOffset.UtcNow.AddMinutes(-count);
            var messages = Enumerable.Range(0, count)
                .Select(index => CreateMessage(
                    $"msg-long-{index}",
                    index % 2 == 0 ? TurnInlayMessageRole.User : TurnInlayMessageRole.Assistant,
                    index % 2 == 0 ? $"user prompt {index}" : $"assistant response {index}",
                    start.AddSeconds(index),
                    includeCompactionMarker: includeCompactionMarkers && index > 0 && index % 12 == 0,
                    isOverflow: includeCompactionMarkers && index > 0 && index % 24 == 0))
                .ToArray();

            return new FakeSession
            {
                State = TurnInlaySessionState.Ready,
                StatusText = "Ready",
                Messages = messages,
                Capabilities = new TurnInlaySessionCapabilities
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
                    var format = index % 11 == 0 ? TurnInlayTextFormat.Markdown : TurnInlayTextFormat.PlainText;
                    var parts = new List<TurnInlayMessagePart>();
                    if (index % 13 == 0)
                    {
                        parts.Add(new TurnInlayReasoningMessagePart(CreateMultilineText($"reasoning {index}", 5)));
                    }

                    if (index % 17 == 0)
                    {
                        parts.Add(new TurnInlayToolMessagePart($"tool-{index}", "bash", TurnInlayToolStatus.Completed, "List files", CreateMultilineText($"file {index}", 10), null)
                        {
                            Input = $"{{\"command\":\"ls fixture {index}\"}}",
                        });
                    }

                    return CreateMessage(
                        $"msg-variable-{index}",
                        index % 2 == 0 ? TurnInlayMessageRole.User : TurnInlayMessageRole.Assistant,
                        format == TurnInlayTextFormat.Markdown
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
                State = TurnInlaySessionState.Ready,
                StatusText = "Ready",
                Messages = messages,
                Capabilities = new TurnInlaySessionCapabilities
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
                    var format = index % 41 == 0 ? TurnInlayTextFormat.Markdown : TurnInlayTextFormat.PlainText;
                    var parts = new List<TurnInlayMessagePart>();

                    if (index % 53 == 0)
                    {
                        parts.Add(new TurnInlayReasoningMessagePart(CreateMultilineText($"huge reasoning {index:D4}", 6)));
                    }

                    if (index % 47 == 0)
                    {
                        parts.Add(new TurnInlayToolMessagePart($"tool-huge-{index:D4}", "bash", TurnInlayToolStatus.Completed, "List generated fixture files", CreateMultilineText($"tool output {index:D4}", 8), null)
                        {
                            Input = $"{{\"command\":\"ls huge-fixture-{index:D4}\"}}",
                        });
                    }

                    if (index % 67 == 0)
                    {
                        parts.Add(new TurnInlayFileMessagePart($"file:///tmp/huge-{index:D4}.txt", "text/plain", $"huge-{index:D4}.txt"));
                    }

                    var messageText = format == TurnInlayTextFormat.Markdown
                        ? $"# Huge Message {index:D4}\n\n{text}\n\n- item {index:D4}\n- item {index + 1:D4}\n\n```text\n{CreateMultilineText($"huge code {index:D4}", 10)}\n```"
                        : text;

                    return CreateMessage(
                        $"msg-huge-{index:D4}",
                        index % 2 == 0 ? TurnInlayMessageRole.User : TurnInlayMessageRole.Assistant,
                        messageText,
                        start.AddSeconds(index),
                        includeCompactionMarker: index > 0 && index % 97 == 0,
                        isOverflow: index > 0 && index % 194 == 0,
                        format: format,
                        additionalParts: parts,
                        diagnostics: index % 89 == 0 ? [new TurnInlayDiagnosticItem("tokens.total", (1000 + index).ToString(CultureInfo.InvariantCulture))] : null);
                })
                .ToArray();

            return new FakeSession
            {
                State = TurnInlaySessionState.Ready,
                StatusText = "Ready",
                Messages = messages,
                Capabilities = new TurnInlaySessionCapabilities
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
                TurnInlayMessageRole.Assistant,
                "Preparing directory list...",
                DateTimeOffset.UtcNow,
                format: TurnInlayTextFormat.Markdown);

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
            var tail = new TurnInlayMessage(
                "msg-reasoning-tail",
                TurnInlayMessageRole.Assistant,
                DateTimeOffset.UtcNow,
                [
                    new TurnInlayReasoningMessagePart(reasoning),
                    new TurnInlayTextMessagePart("Final answer after the reasoning trace."),
                ],
                new TurnInlayMessageMetadata(new TurnInlayModelSelection("openai", "gpt-5.4-mini-fast"), "build"),
                Array.Empty<TurnInlayDiagnosticItem>(),
                TurnInlayMessageActionAvailability.Copy);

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
                State = TurnInlaySessionState.Ready,
                StatusText = "Ready",
                Messages =
                [
                    CreateMessage(
                        "msg-markdown",
                        TurnInlayMessageRole.Assistant,
                        MarkdownSample,
                        DateTimeOffset.UtcNow,
                        format: TurnInlayTextFormat.Markdown),
                ],
                Capabilities = new TurnInlaySessionCapabilities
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
                State = TurnInlaySessionState.Ready,
                StatusText = "Ready",
                Messages =
                [
                    CreateMessage(
                        "msg-runtime-default-markdown",
                        TurnInlayMessageRole.Assistant,
                        RuntimeDefaultedMarkdownSample,
                        DateTimeOffset.UtcNow,
                        format: TurnInlayTextFormat.Markdown),
                ],
                Capabilities = new TurnInlaySessionCapabilities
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
                State = TurnInlaySessionState.Ready,
                StatusText = "Ready",
                Messages =
                [
                    CreateMessage(
                        "msg-user-plain",
                        TurnInlayMessageRole.User,
                        "Inspect the current control state.",
                        DateTimeOffset.UtcNow.AddMinutes(-1),
                        actions: TurnInlayMessageActionAvailability.Copy),
                    new TurnInlayMessage(
                        "msg-mixed",
                        TurnInlayMessageRole.Assistant,
                        DateTimeOffset.UtcNow,
                        new TurnInlayMessagePart[]
                        {
                            new TurnInlayTextMessagePart("""
# Summary

```json
{"value": 42}
```
""", TurnInlayTextFormat.Markdown),
                            new TurnInlayReasoningMessagePart("Reasoning trace"),
                            new TurnInlayToolMessagePart("tool-1", "bash", TurnInlayToolStatus.Completed, "Bash", "git status --short", null)
                            {
                                Input = "{\"command\":\"git status --short\"}",
                                Details = new Dictionary<string, string>
                                {
                                    ["duration"] = "15ms",
                                },
                            },
                            new TurnInlayFileMessagePart("C:\\repo\\README.md", "text/markdown", "README.md"),
                        },
                        new TurnInlayMessageMetadata(new TurnInlayModelSelection("openai", "gpt-5.4-mini-fast"), "build"),
                        new TurnInlayDiagnosticItem[]
                        {
                            new("tokens.total", "42"),
                            new("finish", "stop"),
                        },
                        TurnInlayMessageActionAvailability.Copy | TurnInlayMessageActionAvailability.OpenExternal),
                ],
                Capabilities = new TurnInlaySessionCapabilities
                {
                    SupportsMarkdown = true,
                    SupportsReasoning = true,
                    SupportsDiagnostics = true,
                    SupportsMessageActions = true,
                },
            };
        }

        public static FakeSession CreateToolOnlyTranscript(TurnInlayToolStatus status)
        {
            return new FakeSession
            {
                State = TurnInlaySessionState.WaitingForTool,
                StatusText = "Running tools",
                Messages =
                [
                    new TurnInlayMessage(
                        "msg-tool-only",
                        TurnInlayMessageRole.Assistant,
                        DateTimeOffset.UtcNow,
                        new TurnInlayMessagePart[]
                        {
                            new TurnInlayToolMessagePart("tool-1", "bash", status, "List parent directories", "AudioTunePipeline\nBlazorApp1", null)
                            {
                                Input = "{\"command\":\"ls ..\"}",
                            },
                        },
                        new TurnInlayMessageMetadata(new TurnInlayModelSelection("openai", "gpt-5.4-mini-fast"), "build"),
                        Array.Empty<TurnInlayDiagnosticItem>(),
                        TurnInlayMessageActionAvailability.None),
                ],
                ToolActivities =
                [
                    new TurnInlayToolActivity("tool-1", "bash", status, "List parent directories", "ls ..", DateTimeOffset.UtcNow),
                ],
                Capabilities = new TurnInlaySessionCapabilities(),
            };
        }

        public static FakeSession CreateApplyPatchToolTranscript(TurnInlayToolStatus status)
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
                State = TurnInlaySessionState.WaitingForTool,
                StatusText = "Running tools",
                Messages =
                [
                    new TurnInlayMessage(
                        "msg-patch-tool",
                        TurnInlayMessageRole.Assistant,
                        DateTimeOffset.UtcNow,
                        new TurnInlayMessagePart[]
                        {
                            new TurnInlayToolMessagePart("tool-patch-1", "apply_patch", status, null, null, null)
                            {
                                Input = input,
                                DisplayDescriptor = new TurnInlayToolDisplayDescriptor(null, null, null)
                                {
                                    PatchProgress = new TurnInlayToolPatchProgressDescriptor("Applying patch", "3 files, +3/-1")
                                    {
                                        Files =
                                        [
                                            new TurnInlayToolPatchProgressFileDescriptor("src/App.cs", "Patched", 1, 1),
                                            new TurnInlayToolPatchProgressFileDescriptor("docs/new.md", "Created", 2, 0),
                                            new TurnInlayToolPatchProgressFileDescriptor("obsolete.txt", "Deleted", 0, 0),
                                        ],
                                    },
                                },
                            },
                        },
                        new TurnInlayMessageMetadata(new TurnInlayModelSelection("openai", "gpt-5.4-mini-fast"), "build"),
                        Array.Empty<TurnInlayDiagnosticItem>(),
                        TurnInlayMessageActionAvailability.None),
                ],
                ToolActivities =
                [
                    new TurnInlayToolActivity("tool-patch-1", "apply_patch", status, null, null, DateTimeOffset.UtcNow),
                ],
                Capabilities = new TurnInlaySessionCapabilities(),
            };
        }

        public static FakeSession CreateLongMarkdownTranscript(int count)
        {
            var start = DateTimeOffset.UtcNow.AddMinutes(-count);
            var messages = Enumerable.Range(0, count)
                .Select(index => CreateMessage(
                    $"msg-markdown-{index}",
                    TurnInlayMessageRole.Assistant,
                    $"""
# Message {index}

```csharp
var value = {index};
```
""",
                    start.AddSeconds(index),
                    format: TurnInlayTextFormat.Markdown))
                .ToArray();

            return new FakeSession
            {
                State = TurnInlaySessionState.Ready,
                StatusText = "Ready",
                Messages = messages,
                Capabilities = new TurnInlaySessionCapabilities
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
            session.PendingApproval = new TurnInlayApprovalRequest(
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
                State = TurnInlaySessionState.WaitingForApproval,
                StatusText = "Waiting for input",
                CanCancel = true,
                Messages =
                [
                    new TurnInlayMessage(
                        "msg-assistant",
                        TurnInlayMessageRole.Assistant,
                        DateTimeOffset.UtcNow,
                        [new TurnInlayTextMessagePart("I need an answer before continuing.")],
                        new TurnInlayMessageMetadata(new TurnInlayModelSelection("openai", "gpt-5.4-mini-fast"), "build"),
                        Array.Empty<TurnInlayDiagnosticItem>(),
                        TurnInlayMessageActionAvailability.Copy),
                ],
                PendingQuestion = new TurnInlayQuestionRequest(
                    requestId,
                    sessionId,
                    [
                        new TurnInlayQuestionPrompt(
                            "Continue",
                            "How should I continue?",
                            [new TurnInlayQuestionOption("continue", "Proceed with the task")],
                            false,
                            false),
                    ],
                    "call-2",
                    "msg-assistant"),
                Capabilities = new TurnInlaySessionCapabilities
                {
                    SupportsApprovalHandling = true,
                    SupportsDiagnostics = true,
                    SupportsMessageActions = true,
                },
            };
        }

        public static FakeSession CreateWithRoutedChildApproval(string parentSessionId, string childSessionId, string requestId)
        {
            var session = CreateReady(parentSessionId);
            session.RoutedChildApproval = new TurnInlayApprovalRequest(
                requestId,
                childSessionId,
                "edit",
                ["src/**"],
                "call-child",
                "msg-child",
                new Dictionary<string, string>());
            session.State = TurnInlaySessionState.WaitingForApproval;
            session.StatusText = "Waiting for approval";
            session.Capabilities = session.Capabilities with
            {
                SupportsApprovalHandling = true,
                SupportsDiagnostics = true,
                SupportsMessageActions = true,
            };
            return session;
        }

        public void SetApprovalForFeedbackTest(TurnInlayApprovalRequest request, bool routed)
        {
            if (routed) RoutedChildApproval = request;
            else PendingApproval = request;
            RaiseChanged(TurnInlaySessionChangeKind.Approval);
        }

        public static FakeSession CreateWithRoutedChildQuestion(string parentSessionId, string childSessionId, string requestId)
        {
            var session = CreateReady(parentSessionId);
            session.RoutedChildQuestion = new TurnInlayQuestionRequest(
                requestId,
                childSessionId,
                [
                    new TurnInlayQuestionPrompt(
                        "Continue",
                        "How should I continue?",
                        [new TurnInlayQuestionOption("continue", "Proceed with the task")],
                        false,
                        false),
                ],
                "call-child-question",
                "msg-child-question");
            session.State = TurnInlaySessionState.WaitingForApproval;
            session.StatusText = "Waiting for input";
            session.Capabilities = session.Capabilities with
            {
                SupportsApprovalHandling = true,
                SupportsDiagnostics = true,
                SupportsMessageActions = true,
            };
            return session;
        }

        public static FakeSession CreateWithQuestionAndRoutedChildApproval(string parentSessionId, string childSessionId, string questionRequestId, string approvalRequestId)
        {
            var session = CreateWithQuestion(parentSessionId, questionRequestId);
            session.RoutedChildApproval = new TurnInlayApprovalRequest(
                approvalRequestId,
                childSessionId,
                "edit",
                ["src/**"],
                "call-child",
                "msg-child",
                new Dictionary<string, string>());
            return session;
        }

        public static FakeSession CreateWithApprovalAndRoutedChildQuestion(string parentSessionId, string childSessionId, string approvalRequestId, string questionRequestId)
        {
            var session = CreateWithApproval(parentSessionId, approvalRequestId);
            session.RoutedChildQuestion = new TurnInlayQuestionRequest(
                questionRequestId,
                childSessionId,
                [
                    new TurnInlayQuestionPrompt(
                        "Continue",
                        "How should I continue?",
                        [new TurnInlayQuestionOption("continue", "Proceed with the task")],
                        false,
                        false),
                ],
                "call-child-question",
                "msg-child-question");
            return session;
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
            State = TurnInlaySessionState.Ready;
            StatusText = "Runtime ready";
            Messages = Array.Empty<TurnInlayMessage>();
            ToolActivities = Array.Empty<TurnInlayToolActivity>();
            PendingApproval = null;
            PendingQuestion = null;
            TodoItems = Array.Empty<TurnInlayTodoItem>();
            Capabilities = Capabilities with
            {
                SupportsChildSessions = false,
                ChildSessions = Array.Empty<TurnInlaySessionReference>(),
                SupportsRuntimeActions = false,
                RuntimeActions = Array.Empty<TurnInlayRuntimeActionOption>(),
                SupportsTaskProgress = false,
                TodoItems = Array.Empty<TurnInlayTodoItem>(),
            };
            RaiseChanged(TurnInlaySessionChangeKind.All);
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
                .Where(part => part is not TurnInlayTextMessagePart)
                .Prepend(new TurnInlayTextMessagePart(text))
                .ToArray();

            Messages = Messages
                .Take(Messages.Count - 1)
                .Append(tail with { Parts = updatedParts })
                .ToArray();

            RaiseChanged(TurnInlaySessionChangeKind.Transcript);
        }

        public void UpdateTitle(string? title)
        {
            Title = title;
            RaiseChanged(TurnInlaySessionChangeKind.Title);
        }

        public void SetTitleForTest(string? title)
        {
            Title = title;
        }

        public void UpdateTailMarkdownText(string text)
        {
            if (Messages.Count == 0)
            {
                return;
            }

            var tail = Messages[^1];
            var updatedParts = tail.Parts
                .Where(part => part is not TurnInlayTextMessagePart)
                .Prepend(new TurnInlayTextMessagePart(text, TurnInlayTextFormat.Markdown))
                .ToArray();

            Messages = Messages
                .Take(Messages.Count - 1)
                .Append(tail with { Parts = updatedParts })
                .ToArray();

            RaiseChanged(TurnInlaySessionChangeKind.Transcript);
        }

        public void UpdateToolOnlyOutput(string output)
        {
            if (Messages.Count == 0)
            {
                return;
            }

            var message = Messages[^1];
            var updatedParts = message.Parts
                .Select(part => part is TurnInlayToolMessagePart tool
                    ? tool with { Summary = output }
                    : part)
                .ToArray();

            Messages = Messages
                .Take(Messages.Count - 1)
                .Append(message with { Parts = updatedParts })
                .ToArray();

            RaiseChanged(TurnInlaySessionChangeKind.Transcript);
        }

        public void AppendAssistantMessage(string messageId, string text, bool includeCompactionMarker = false, bool isOverflow = false)
        {
            Messages = Messages
                .Append(CreateMessage(
                    messageId,
                    TurnInlayMessageRole.Assistant,
                    text,
                    DateTimeOffset.UtcNow,
                    includeCompactionMarker,
                    isOverflow))
                .ToArray();

            RaiseChanged(TurnInlaySessionChangeKind.Transcript);
        }

        public void ReplacePendingApproval(string requestId, string? requestSessionId = null)
        {
            PendingApproval = new TurnInlayApprovalRequest(
                requestId,
                requestSessionId ?? SessionId,
                "edit",
                ["src/**"],
                "call-edge",
                Messages.LastOrDefault()?.Id,
                new Dictionary<string, string>());
            State = TurnInlaySessionState.WaitingForApproval;
            StatusText = "Waiting for approval";
            RaiseChanged(TurnInlaySessionChangeKind.Approval);
        }

        public void ReplacePendingApprovalWithSensitiveCanaries(
            string requestId,
            string patternValue,
            string metadataKey,
            string metadataValue)
        {
            PendingApproval = new TurnInlayApprovalRequest(
                requestId,
                SessionId,
                "edit",
                [patternValue],
                "call-edge",
                Messages.LastOrDefault()?.Id,
                new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    [metadataKey] = metadataValue,
                });
            State = TurnInlaySessionState.WaitingForApproval;
            StatusText = "Waiting for approval";
            RaiseChanged(TurnInlaySessionChangeKind.Approval);
        }

        public void SetApprovalHistoryForTest(IEnumerable<TurnInlayApprovalHistoryRecord> records)
        {
            ApprovalHistory = records.ToArray();
            RaiseChanged(TurnInlaySessionChangeKind.Approval);
        }

        public void ApplyCombinedTranscriptAndApprovalChange(string messageId, string text, string requestId)
        {
            Messages = Messages
                .Append(CreateMessage(messageId, TurnInlayMessageRole.Assistant, text, DateTimeOffset.UtcNow))
                .ToArray();
            PendingApproval = new TurnInlayApprovalRequest(
                requestId,
                SessionId,
                "edit",
                ["src/**"],
                "call-combined",
                messageId,
                new Dictionary<string, string>());
            State = TurnInlaySessionState.WaitingForApproval;
            StatusText = "Waiting for approval";
            RaiseChanged(TurnInlaySessionChangeKind.Transcript | TurnInlaySessionChangeKind.Approval | TurnInlaySessionChangeKind.State);
        }

        public void ApplyCombinedTerminalMarkdownAndApprovalChange(string messageId, string text, string requestId)
        {
            var message = CreateMessage(
                messageId,
                TurnInlayMessageRole.Assistant,
                text,
                DateTimeOffset.UtcNow,
                format: TurnInlayTextFormat.Markdown);
            Messages = Messages
                .Append(message with
                {
                    Metadata = message.Metadata with { CompletedAt = DateTimeOffset.UtcNow },
                })
                .ToArray();
            PendingApproval = new TurnInlayApprovalRequest(
                requestId,
                SessionId,
                "edit",
                ["src/**"],
                "call-combined",
                messageId,
                new Dictionary<string, string>());
            State = TurnInlaySessionState.WaitingForApproval;
            StatusText = "Waiting for approval";
            RaiseChanged(TurnInlaySessionChangeKind.Transcript | TurnInlaySessionChangeKind.Approval | TurnInlaySessionChangeKind.State);
        }

        public void CompleteToolActivities()
        {
            ToolActivities = ToolActivities
                .Select(activity => activity with { Status = TurnInlayToolStatus.Completed })
                .ToArray();
            RaiseChanged(TurnInlaySessionChangeKind.ToolActivity);
        }

        public void SetToolActivitiesForTest(IReadOnlyList<TurnInlayToolActivity> activities)
        {
            ToolActivities = activities;
            RaiseChanged(TurnInlaySessionChangeKind.ToolActivity);
        }

        public void SetTodoItemsForTest(IReadOnlyList<TurnInlayTodoItem> items)
        {
            TodoItems = items;
            Capabilities = Capabilities with { TodoItems = items };
            RaiseChanged(TurnInlaySessionChangeKind.TaskProgress);
        }

        public void ReplacePendingQuestion(string requestId, string? requestSessionId = null)
        {
            PendingQuestion = new TurnInlayQuestionRequest(
                requestId,
                requestSessionId ?? SessionId,
                [
                    new TurnInlayQuestionPrompt(
                        "Continue",
                        "How should I continue?",
                        [new TurnInlayQuestionOption("continue", "Proceed with the task")],
                        false,
                        false),
                ],
                "call-edge-question",
                Messages.LastOrDefault()?.Id);
            State = TurnInlaySessionState.WaitingForApproval;
            StatusText = "Waiting for input";
            RaiseChanged(TurnInlaySessionChangeKind.Question);
        }

        public void ReplaceRoutedPendingApproval(string childSessionId, string requestId)
        {
            RoutedChildApproval = new TurnInlayApprovalRequest(
                requestId,
                childSessionId,
                "edit",
                ["src/**"],
                "call-child",
                "msg-child",
                new Dictionary<string, string>());
            State = TurnInlaySessionState.WaitingForApproval;
            StatusText = "Waiting for approval";
            RaiseChanged(TurnInlaySessionChangeKind.Approval);
        }

        public void ReplaceRoutedPendingQuestion(string childSessionId, string requestId)
        {
            RoutedChildQuestion = new TurnInlayQuestionRequest(
                requestId,
                childSessionId,
                [
                    new TurnInlayQuestionPrompt(
                        "Continue",
                        "How should I continue?",
                        [new TurnInlayQuestionOption("continue", "Proceed with the task")],
                        false,
                        false),
                ],
                "call-child-question",
                "msg-child-question");
            State = TurnInlaySessionState.WaitingForApproval;
            StatusText = "Waiting for input";
            RaiseChanged(TurnInlaySessionChangeKind.Question);
        }

        public Task InitializeAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task SubmitAsync(string text, CancellationToken cancellationToken = default)
        {
            SubmitAsyncCallCount++;
            LastSubmittedText = text;
            StagedContextStatus = TurnInlayStagedContextStatus.Empty;
            SubmitStarted?.TrySetResult(true);
            return CompleteSubmitAsync(cancellationToken);
        }

        public Task SubmitAsync(TurnInlayPromptSubmission submission, CancellationToken cancellationToken = default)
        {
            SubmitAsyncCallCount++;
            LastPromptSubmission = submission;
            LastSubmittedText = submission.Text;
            StagedContextStatus = TurnInlayStagedContextStatus.Empty;
            SubmitStarted?.TrySetResult(true);
            return CompleteSubmitAsync(cancellationToken);
        }

        public Task SubmitActiveRunPromptAsync(TurnInlayPromptSubmission submission, CancellationToken cancellationToken = default)
        {
            ActiveRunSubmitAsyncCallCount++;
            LastActiveRunPromptSubmission = submission;
            LastSubmittedText = submission.Text;
            StagedContextStatus = TurnInlayStagedContextStatus.Empty;
            SubmitStarted?.TrySetResult(true);
            return CompleteSubmitAsync(cancellationToken);
        }

        private async Task CompleteSubmitAsync(CancellationToken cancellationToken)
        {
            var submitRelease = SubmitRelease;
            if (submitRelease is not null)
            {
                await submitRelease.Task.WaitAsync(cancellationToken);
            }

            if (SubmitException is not null)
            {
                throw SubmitException;
            }
        }

        public Task StageContextAsync(TurnInlayStagedContext context, CancellationToken cancellationToken = default)
        {
            StageContextAsyncCallCount++;
            LastStagedContext = context;
            StagedContextStatus = new TurnInlayStagedContextStatus(
                1,
                Encoding.UTF8.GetByteCount(context.Text),
                (long)Math.Round(context.Text.Length / 4d, MidpointRounding.AwayFromZero));
            RaiseChanged(TurnInlaySessionChangeKind.State);
            return Task.CompletedTask;
        }

        public Task ClearStagedContextAsync(string? contextId = null, CancellationToken cancellationToken = default)
        {
            LastStagedContext = null;
            StagedContextStatus = TurnInlayStagedContextStatus.Empty;
            RaiseChanged(TurnInlaySessionChangeKind.State);
            return Task.CompletedTask;
        }

        public Task AppendVisibleContextAsync(TurnInlayVisibleContext context, CancellationToken cancellationToken = default)
        {
            AppendVisibleContextAsyncCallCount++;
            LastVisibleContext = context;
            return Task.CompletedTask;
        }

        public Task<TurnInlaySessionSnapshot> ExportSnapshotAsync(CancellationToken cancellationToken = default)
        {
            return Task.FromResult(new TurnInlaySessionSnapshot(
                TurnInlaySessionSnapshot.CurrentSchemaVersion,
                SessionId,
                DateTimeOffset.UtcNow,
                "C:/repo",
                State,
                State,
                StatusText,
                LastError,
                Capabilities.CurrentModel,
                Capabilities.CurrentVariant,
                null,
                Array.Empty<TurnInlaySnapshotCheckpointReference>(),
                Array.Empty<TurnInlaySnapshotNotice>(),
                Title));
        }

        public Task ImportSnapshotAsync(TurnInlaySessionSnapshot snapshot, CancellationToken cancellationToken = default)
        {
            if (ImportSnapshotException is not null)
            {
                return Task.FromException(ImportSnapshotException);
            }

            SessionId = snapshot.SessionId;
            Title = snapshot.Title;
            State = snapshot.RestoredState;
            StatusText = snapshot.StatusText;
            LastError = snapshot.LastError;
            RaiseChanged(
                TurnInlaySessionChangeKind.Transcript
                | TurnInlaySessionChangeKind.ToolActivity
                | TurnInlaySessionChangeKind.State
                | TurnInlaySessionChangeKind.Capabilities
                | TurnInlaySessionChangeKind.Approval
                | TurnInlaySessionChangeKind.Question
                | TurnInlaySessionChangeKind.Title);
            return Task.CompletedTask;
        }

        public Task CancelAsync(CancellationToken cancellationToken = default)
        {
            CancelAsyncCallCount++;
            State = TurnInlaySessionState.Ready;
            StatusText = "Ready";
            RaiseChanged(TurnInlaySessionChangeKind.State);
            return Task.CompletedTask;
        }

        public Task RetryLastTurnAsync(CancellationToken cancellationToken = default)
        {
            RetryLastTurnAsyncCallCount++;
            return RetryException is null
                ? Task.CompletedTask
                : Task.FromException(RetryException);
        }

        public Task SetModelAsync(TurnInlayModelSelection selection, CancellationToken cancellationToken = default)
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
            RaiseChanged(TurnInlaySessionChangeKind.Capabilities);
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
                    : new TurnInlayModelSelection(currentModel.ProviderId, currentModel.ModelId, variant),
                CurrentVariant = variant,
            };
            RaiseChanged(TurnInlaySessionChangeKind.Capabilities);
            return Task.CompletedTask;
        }

        public Task SetAgentAsync(string agentName, CancellationToken cancellationToken = default)
        {
            LastSelectedAgent = agentName;
            Capabilities = Capabilities with { CurrentAgent = agentName };
            RaiseChanged(TurnInlaySessionChangeKind.Capabilities);
            return Task.CompletedTask;
        }

        public Task ExecuteCommandAsync(TurnInlayCommandInvocation invocation, CancellationToken cancellationToken = default)
        {
            LastCommandInvocation = invocation;
            return CommandException is null
                ? Task.CompletedTask
                : Task.FromException(CommandException);
        }

        public Task ExecuteShellCommandAsync(TurnInlayShellCommandInvocation invocation, CancellationToken cancellationToken = default)
        {
            LastShellCommandInvocation = invocation;
            return ShellException is null
                ? Task.CompletedTask
                : Task.FromException(ShellException);
        }

        public Task<IReadOnlyList<TurnInlayFileMentionOption>> SearchFilesAsync(string query, bool includeDirectories = true, int limit = 50, CancellationToken cancellationToken = default)
        {
            if (FileSearch is not null) return FileSearch(query, cancellationToken);
            IReadOnlyList<TurnInlayFileMentionOption> files = FileMentionOptions ??
            [
                new TurnInlayFileMentionOption("src/TurnInlay.Controls/AgentSessionView.axaml.cs", "src/TurnInlay.Controls/AgentSessionView.axaml.cs", false),
                new TurnInlayFileMentionOption("docs/architecture", "docs/architecture", true),
            ];

            return Task.FromResult<IReadOnlyList<TurnInlayFileMentionOption>>(files
                .Where(file => string.IsNullOrWhiteSpace(query)
                               || file.Display.Contains(query, StringComparison.OrdinalIgnoreCase)
                               || file.Path.Contains(query, StringComparison.OrdinalIgnoreCase))
                .Take(limit)
                .ToArray());
        }

        public void AttachTranscriptPresentation(object owner)
        {
            ArgumentNullException.ThrowIfNull(owner);
            if (TranscriptPresentationOwner is not null && !ReferenceEquals(TranscriptPresentationOwner, owner))
            {
                throw new InvalidOperationException("This session already has an attached transcript presentation owner.");
            }

            TranscriptPresentationOwner = owner;
            TranscriptPresentationAttachCallCount++;
        }

        public void DetachTranscriptPresentation(object owner)
        {
            if (!ReferenceEquals(TranscriptPresentationOwner, owner))
            {
                return;
            }

            TranscriptPresentationOwner = null;
            TranscriptPresentationDetachCallCount++;
            SelectedCompactionRegion = TurnInlayCompactionRegionBody.Empty;
        }

        public async Task SelectCompactionRegionAsync(TurnInlayCompactionRegionDescriptor? descriptor, CancellationToken cancellationToken = default)
        {
            BeginCompactionSelection();
            try
            {
                if (descriptor is null)
                {
                    SelectedCompactionRegion = TurnInlayCompactionRegionBody.Empty;
                    return;
                }

                LastSelectedRegionDescriptor = descriptor;
                CompactionRegionLoadCallCount++;
                SelectedCompactionRegion = new TurnInlayCompactionRegionBody(
                    descriptor,
                    TurnInlayCompactionRegionBodyStatus.Loading,
                    Array.Empty<TurnInlayMessage>());
                RaiseChanged(TurnInlaySessionChangeKind.Transcript);
                var result = CompactionRegionHandler is not null
                    ? await CompactionRegionHandler(descriptor, cancellationToken)
                    : CompactionRegionResult ?? new TurnInlayCompactionRegionBody(
                        descriptor,
                        TurnInlayCompactionRegionBodyStatus.Complete,
                        [CreateMessage("msg-recalled", TurnInlayMessageRole.Assistant, "recalled earlier turn", DateTimeOffset.UtcNow)]);
                SelectedCompactionRegion = result with
                {
                    Rows = result.Rows.Count > 0
                        ? result.Rows
                        : CreateSemanticRows(result.Messages),
                };
                RaiseChanged(TurnInlaySessionChangeKind.Transcript);
            }
            finally
            {
                EndCompactionSelection();
            }
        }

        public Task DrainPresentationAsync(CancellationToken cancellationToken = default)
        {
            Task drain;
            lock (_compactionSelectionGate)
            {
                drain = _compactionSelectionDrain.Task;
            }

            return drain.WaitAsync(cancellationToken);
        }

        private void BeginCompactionSelection()
        {
            lock (_compactionSelectionGate)
            {
                if (_activeCompactionSelectionCount++ == 0)
                {
                    _compactionSelectionDrain = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                }
            }
        }

        private void EndCompactionSelection()
        {
            lock (_compactionSelectionGate)
            {
                if (--_activeCompactionSelectionCount == 0)
                {
                    _compactionSelectionDrain.TrySetResult();
                }
            }
        }

        public async Task<TurnInlayRuntimeActionResult> ExecuteRuntimeActionAsync(TurnInlayRuntimeActionKind action, CancellationToken cancellationToken = default)
        {
            return await ExecuteRuntimeActionAsync(new TurnInlayRuntimeActionInvocation(action), cancellationToken);
        }

        public async Task<TurnInlayRuntimeActionResult> ExecuteRuntimeActionAsync(TurnInlayRuntimeActionInvocation invocation, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(invocation);
            var action = invocation.Kind;
            RuntimeActionCallCount++;
            LastRuntimeAction = action;
            LastRuntimeActionSourceMessageId = invocation.SourceMessageId;
            if (RuntimeActionRelease is not null)
            {
                await RuntimeActionRelease.Task.WaitAsync(cancellationToken);
            }

            if (RuntimeActionException is not null)
            {
                throw RuntimeActionException;
            }

            var result = new TurnInlayRuntimeActionResult(action, $"{action} completed")
            { RestoredPrompt = RuntimeActionRestoredPrompt };
            if (action == TurnInlayRuntimeActionKind.Fork)
            {
                result = result with
                {
                    SessionReference = new TurnInlaySessionReference("ses-fork", SessionId, "Forked session", null, "build", null, Messages.LastOrDefault()?.Id, null),
                };
            }
            else if (action == TurnInlayRuntimeActionKind.Share && RuntimeActionShareUri is not null)
            {
                result = result with { ShareUri = RuntimeActionShareUri };
            }

            return result;
        }

        public Task RespondToApprovalAsync(TurnInlayApprovalDecision decision, CancellationToken cancellationToken = default)
        {
            ApprovalDecisionCount++;
            LastApprovalDecision = decision;
            if (ApprovalReplyHandler is not null) return ApprovalReplyHandler();
            if (PendingApproval is { } request)
            {
                RecordApprovalDecision(request, decision);
            }
            PendingApproval = null;
            State = PendingQuestion is null ? TurnInlaySessionState.Ready : TurnInlaySessionState.WaitingForApproval;
            StatusText = PendingQuestion is null ? "Ready" : "Waiting for input";
            RaiseChanged(TurnInlaySessionChangeKind.Approval);
            return Task.CompletedTask;
        }

        public Func<Task>? ApprovalReplyHandler { get; set; }

        public Task RespondToRoutedApprovalAsync(TurnInlayApprovalRequest request, TurnInlayApprovalDecision decision, CancellationToken cancellationToken = default)
        {
            RoutedApprovalDecisionCount++;
            LastRoutedApprovalDecision = decision;
            RecordApprovalDecision(request, decision);
            RoutedChildApproval = null;
            State = TurnInlaySessionState.Ready;
            StatusText = "Ready";
            RaiseChanged(TurnInlaySessionChangeKind.Approval);
            return Task.CompletedTask;
        }

        private void RecordApprovalDecision(TurnInlayApprovalRequest request, TurnInlayApprovalDecision decision)
        {
            var status = decision.Reply switch
            {
                TurnInlayApprovalReply.Once => TurnInlayApprovalRecordStatus.AllowedOnce,
                TurnInlayApprovalReply.Always => TurnInlayApprovalRecordStatus.AlwaysAllowed,
                TurnInlayApprovalReply.Reject => TurnInlayApprovalRecordStatus.Rejected,
                _ => throw new ArgumentOutOfRangeException(nameof(decision)),
            };
            var recordedAt = DateTimeOffset.UtcNow;
            var record = new TurnInlayApprovalHistoryRecord(
                request.RequestId,
                request.SessionId,
                request.Permission,
                request.Patterns,
                request.ToolCallId,
                request.MessageId,
                status,
                recordedAt)
            {
                Reply = decision.Reply,
                DecisionMessage = decision.Message,
                ResolvedAtUtc = recordedAt,
            };
            ApprovalHistory = ApprovalHistory
                .Where(existing => !string.Equals(existing.RequestId, request.RequestId, StringComparison.Ordinal))
                .Append(record)
                .ToArray();
        }

        public async Task<IReadOnlyList<TurnInlayApprovalHistoryRecord>> LoadApprovalHistoryAsync(CancellationToken cancellationToken = default)
        {
            LoadApprovalHistoryStarted?.TrySetResult(true);
            if (LoadApprovalHistoryRelease is { } release)
            {
                return await release.Task.WaitAsync(cancellationToken).ConfigureAwait(false);
            }

            return ApprovalHistory;
        }

        public Task RespondToQuestionAsync(TurnInlayQuestionResponse response, CancellationToken cancellationToken = default)
        {
            LastQuestionResponse = response;
            PendingQuestion = null;
            State = PendingApproval is null ? TurnInlaySessionState.Ready : TurnInlaySessionState.WaitingForApproval;
            StatusText = PendingApproval is null ? "Ready" : "Waiting for approval";
            RaiseChanged(TurnInlaySessionChangeKind.Question);
            return Task.CompletedTask;
        }

        public Task RespondToRoutedQuestionAsync(TurnInlayQuestionRequest request, TurnInlayQuestionResponse response, CancellationToken cancellationToken = default)
        {
            LastRoutedQuestionResponse = response;
            RoutedChildQuestion = null;
            RaiseChanged(TurnInlaySessionChangeKind.Question);
            return Task.CompletedTask;
        }

        public Task RejectQuestionAsync(string requestId, CancellationToken cancellationToken = default)
        {
            LastQuestionRejectRequestId = requestId;
            PendingQuestion = null;
            State = PendingApproval is null ? TurnInlaySessionState.Ready : TurnInlaySessionState.WaitingForApproval;
            StatusText = PendingApproval is null ? "Ready" : "Waiting for approval";
            RaiseChanged(TurnInlaySessionChangeKind.Question);
            return Task.CompletedTask;
        }

        public Task RejectRoutedQuestionAsync(TurnInlayQuestionRequest request, CancellationToken cancellationToken = default)
        {
            LastRoutedQuestionRejectRequestId = request.RequestId;
            RoutedChildQuestion = null;
            RaiseChanged(TurnInlaySessionChangeKind.Question);
            return Task.CompletedTask;
        }

        public void RaiseChanged(TurnInlaySessionChangeKind kind)
        {
            Changed?.Invoke(this, new TurnInlaySessionChangedEventArgs(kind));
        }

        private static TurnInlayMessage CreateMessage(
            string id,
            TurnInlayMessageRole role,
            string text,
            DateTimeOffset createdAt,
            bool includeCompactionMarker = false,
            bool isOverflow = false,
            TurnInlayTextFormat format = TurnInlayTextFormat.PlainText,
            IReadOnlyList<TurnInlayMessagePart>? additionalParts = null,
            IReadOnlyList<TurnInlayDiagnosticItem>? diagnostics = null,
            TurnInlayMessageActionAvailability? actions = null)
        {
            var parts = new List<TurnInlayMessagePart>
            {
                new TurnInlayTextMessagePart(text, format),
            };

            if (includeCompactionMarker)
            {
                parts.Add(new TurnInlayCompactionMessagePart(true, isOverflow));
            }

            if (additionalParts is not null)
            {
                parts.AddRange(additionalParts);
            }

            var resolvedActions = actions ?? (TurnInlayMessageActionAvailability.Copy
                | (role == TurnInlayMessageRole.User ? TurnInlayMessageActionAvailability.Retry : TurnInlayMessageActionAvailability.None));

            return new TurnInlayMessage(
                id,
                role,
                createdAt,
                parts,
                new TurnInlayMessageMetadata(new TurnInlayModelSelection("openai", "gpt-5.4-mini-fast"), "build"),
                diagnostics ?? Array.Empty<TurnInlayDiagnosticItem>(),
                resolvedActions);
        }
    }

    private sealed class FakeHostBridge : ITurnInlayHostBridge
    {
        private readonly TaskCompletionSource<TurnInlayApprovalRequest> _approvalRequest = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly TaskCompletionSource<TurnInlayApprovalDecision> _approvalDecision = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly TaskCompletionSource<TurnInlayQuestionRequest> _questionRequest = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly TaskCompletionSource<TurnInlayQuestionResponse> _questionResponse = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public CancellationToken LastApprovalCancellationToken { get; private set; }

        public CancellationToken LastQuestionCancellationToken { get; private set; }

        public Task<TurnInlayApprovalDecision> RequestApprovalAsync(TurnInlayApprovalRequest request, CancellationToken cancellationToken = default)
        {
            LastApprovalCancellationToken = cancellationToken;
            _approvalRequest.TrySetResult(request);
            return _approvalDecision.Task;
        }

        public Task<TurnInlayQuestionResponse> RequestQuestionAsync(TurnInlayQuestionRequest request, CancellationToken cancellationToken = default)
        {
            LastQuestionCancellationToken = cancellationToken;
            _questionRequest.TrySetResult(request);
            return _questionResponse.Task;
        }

        public Task OpenExternalAsync(TurnInlayExternalOpenRequest request, CancellationToken cancellationToken = default)
        {
            return Task.CompletedTask;
        }

        public Task<TurnInlayApprovalRequest> WaitForApprovalRequestAsync() => _approvalRequest.Task;

        public Task<TurnInlayQuestionRequest> WaitForQuestionRequestAsync() => _questionRequest.Task;

        public void CompleteApproval(TurnInlayApprovalDecision decision)
        {
            _approvalDecision.TrySetResult(decision);
        }

        public void CompleteQuestion(TurnInlayQuestionResponse response)
        {
            _questionResponse.TrySetResult(response);
        }
    }

    private sealed class CountingPendingHostBridge : ITurnInlayHostBridge
    {
        public int ApprovalRequestCount { get; private set; }

        public int QuestionRequestCount { get; private set; }

        public int ExternalOpenRequestCount { get; private set; }

        public TurnInlayExternalOpenRequest? LastExternalOpenRequest { get; private set; }

        public Task<TurnInlayApprovalDecision> RequestApprovalAsync(TurnInlayApprovalRequest request, CancellationToken cancellationToken = default)
        {
            ApprovalRequestCount++;
            return new TaskCompletionSource<TurnInlayApprovalDecision>(TaskCreationOptions.RunContinuationsAsynchronously).Task;
        }

        public Task<TurnInlayQuestionResponse> RequestQuestionAsync(TurnInlayQuestionRequest request, CancellationToken cancellationToken = default)
        {
            QuestionRequestCount++;
            return new TaskCompletionSource<TurnInlayQuestionResponse>(TaskCreationOptions.RunContinuationsAsynchronously).Task;
        }

        public Task OpenExternalAsync(TurnInlayExternalOpenRequest request, CancellationToken cancellationToken = default)
        {
            ExternalOpenRequestCount++;
            LastExternalOpenRequest = request;
            return Task.CompletedTask;
        }
    }

    private static void BindOwnedSession(AgentSessionView control, ITurnInlaySession session)
    {
        var method = typeof(AgentSessionView).GetMethod("BindSession", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(method);
        method!.Invoke(control, new object?[] { session, true });
    }

    private static bool IsAtScrollBottom(ScrollViewer scrollViewer)
    {
        var bottom = Math.Max(0, scrollViewer.Extent.Height - scrollViewer.Viewport.Height);
        return bottom - scrollViewer.Offset.Y <= 8;
    }

    private static ScrollViewer GetTranscriptScrollViewer(AgentSessionView control)
    {
        var scrollViewer = control.FindControl<ScrollViewer>("TranscriptScrollViewer");
        Assert.NotNull(scrollViewer);
        return scrollViewer!;
    }

    private static ContextMenu GetMessageContextMenu(Window window, string messageId, bool open = true)
    {
        var group = GetMessageGroup(window, messageId);
        Assert.NotNull(group.ContextMenu);
        var menu = group.ContextMenu!;
        if (open)
        {
            menu.PlacementTarget = group;
            menu.Open(group);
        }

        return menu;
    }

    private static Grid GetMessageGroup(Window window, string messageId)
    {
        return window.GetVisualDescendants()
            .OfType<Grid>()
            .Single(grid => grid.Name == "TranscriptMessageGroup"
                && grid.DataContext is TurnInlayMessageViewItem message
                && string.Equals(message.Id, messageId, StringComparison.Ordinal));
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

    private static void AssertOffBottomAnchorPreserved(AgentSessionView control, ScrollViewer scrollViewer, MessageAnchor expectedAnchor, ScrollState expectedState, double tolerance)
    {
        var currentState = ReadScrollState(scrollViewer);
        var currentAnchor = GetFirstVisibleMessageAnchor(control, scrollViewer);
        Assert.NotNull(currentAnchor);
        Assert.Equal(expectedAnchor.MessageId, currentAnchor!.Value.MessageId);
        Assert.InRange(Math.Abs(currentAnchor.Value.Y - expectedAnchor.Y), 0, tolerance);
        Assert.InRange(Math.Abs(currentState.OffsetY - expectedState.OffsetY), 0, tolerance);
        Assert.False(IsAtScrollBottom(scrollViewer));
    }

    private static void AssertOffBottomCenterAnchorPreserved(AgentSessionView control, ScrollViewer scrollViewer, MessageAnchor expectedAnchor, ScrollState expectedState, int messageTolerance)
    {
        var currentState = ReadScrollState(scrollViewer);
        var currentAnchor = GetCenterVisibleMessageAnchor(control, scrollViewer);
        Assert.NotNull(currentAnchor);
        Assert.True(AreWithinLongMessageIds(expectedAnchor.MessageId, currentAnchor!.Value.MessageId, messageTolerance), $"Expected center anchor to stay within {messageTolerance} row(s). Before={expectedAnchor.MessageId}, After={currentAnchor.Value.MessageId}");
        Assert.InRange(Math.Abs(currentState.OffsetY - expectedState.OffsetY), 0, Math.Max(20, scrollViewer.Viewport.Height * 0.25));
        Assert.False(IsAtScrollBottom(scrollViewer));
    }

    private static async Task UserScrollToAsync(AgentSessionView control, ScrollViewer scrollViewer, double offsetY, bool settle)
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

    private static async Task WaitForTranscriptAsync(AgentSessionView control)
    {
        // First admit queued session changes, then join their finite preparation.
        // This is deliberately separate from layout barriers: held-parser/frame
        // tests must be able to observe an uncommitted presentation.
        await WaitForLayoutAsync(2);
        var viewModel = Assert.IsType<AgentSessionViewViewModel>(control.DataContext);
        await viewModel.DrainRenderOperationsAsync();
        await WaitForLayoutAsync(2);
    }

    private static async Task CloseWindowAndDrainAsync(Window window, int passes = 2)
    {
        // UI thread required: headless windows should close before dispatcher teardown and
        // queued render/layout continuations should drain deterministically.
        window.Close();
        await WaitForLayoutAsync(passes);
    }

    private static MountedControlForPresentation MountControlForPresentation(
        AgentSessionView control,
        params ITurnInlaySession[] hostOwnedSessions)
        => MountControlForPresentation(control, control, hostOwnedSessions);

    private static MountedControlForPresentation MountControlForPresentation(
        AgentSessionView control,
        Control presentationRoot,
        params ITurnInlaySession[] hostOwnedSessions)
    {
        var window = new Window
        {
            Width = 900,
            Height = 700,
            Content = presentationRoot,
        };
        window.Show();
        return new MountedControlForPresentation(window, [control], hostOwnedSessions);
    }

    private static MountedControlForPresentation MountControlsForPresentation(
        Control presentationRoot,
        IEnumerable<AgentSessionView> controls,
        params ITurnInlaySession[] hostOwnedSessions)
    {
        var window = new Window
        {
            Width = 900,
            Height = 700,
            Content = presentationRoot,
        };
        window.Show();
        return new MountedControlForPresentation(window, controls, hostOwnedSessions);
    }

    private sealed class MountedControlForPresentation : IAsyncDisposable
    {
        private readonly Window _window;
        private readonly AgentSessionView[] _controls;
        private readonly List<ITurnInlaySession> _hostOwnedSessions;
        private int _disposed;

        public MountedControlForPresentation(
            Window window,
            IEnumerable<AgentSessionView> controls,
            IEnumerable<ITurnInlaySession> hostOwnedSessions)
        {
            _window = window;
            _controls = controls.ToArray();
            _hostOwnedSessions = [];
            foreach (var session in hostOwnedSessions)
            {
                Own(session);
            }
        }

        public Window Window => _window;

        public void Own(ITurnInlaySession session)
        {
            if (!_hostOwnedSessions.Contains(session, ReferenceEqualityComparer.Instance))
            {
                _hostOwnedSessions.Add(session);
            }
        }

        public async ValueTask DisposeAsync()
        {
            if (Interlocked.Exchange(ref _disposed, 1) != 0)
            {
                return;
            }

            Exception? cleanupFailure = null;
            foreach (var control in _controls)
            {
                try
                {
                    await control.ResetAsync();
                }
                catch (Exception ex)
                {
                    cleanupFailure ??= ex;
                }
            }

            try
            {
                await CloseWindowAndDrainAsync(_window);
            }
            catch (Exception ex)
            {
                cleanupFailure ??= ex;
            }

            foreach (var session in _hostOwnedSessions)
            {
                try
                {
                    await session.DisposeAsync();
                }
                catch (Exception ex)
                {
                    cleanupFailure ??= ex;
                }
            }

            if (cleanupFailure is not null)
            {
                System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(cleanupFailure).Throw();
            }
        }
    }

    private static async Task OpenSessionMenuAsync(AgentSessionView control, int layoutPasses = 2)
    {
        var sessionMenuButton = control.FindControl<Button>("SessionMenuButton");
        Assert.NotNull(sessionMenuButton);
        FlyoutBase.ShowAttachedFlyout(sessionMenuButton!);
        await WaitForLayoutAsync(layoutPasses);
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

    private static MessageAnchor? GetFirstVisibleMessageAnchor(AgentSessionView control, ScrollViewer scrollViewer)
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

    private static MessageAnchor? GetCenterVisibleMessageAnchor(AgentSessionView control, ScrollViewer scrollViewer)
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

    private static Task InvokeNonPublicTaskHandlerAsync(object target, string methodName, params object?[] arguments)
    {
        var method = target.GetType().GetMethod(methodName, BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(method);
        var parameters = method!.GetParameters();
        var supplied = arguments.Concat(parameters.Skip(arguments.Length).Select(parameter => parameter.DefaultValue)).ToArray();
        return Assert.IsAssignableFrom<Task>(method.Invoke(target, supplied));
    }

    private static List<TurnInlayExternalOpenRequest> CaptureDefaultExternalOpens(AgentSessionView control)
    {
        var opened = new List<TurnInlayExternalOpenRequest>();
        InvokeNonPublicHandler(
            control,
            "SetDefaultExternalOpenForTesting",
            (Func<TurnInlayExternalOpenRequest, CancellationToken, Task>)((request, _) =>
            {
                opened.Add(request);
                return Task.CompletedTask;
            }));

        return opened;
    }

    private static T ReadResource<T>(AgentSessionView control, string key)
    {
        Assert.True(control.Resources.TryGetResource(key, null, out var value), $"Missing resource '{key}'.");
        return Assert.IsType<T>(value);
    }

    private static void AssertBrushColor(IBrush? brush, string expectedColor, string label)
    {
        var solidBrush = Assert.IsAssignableFrom<ISolidColorBrush>(brush);
        Assert.True(
            Color.Parse(expectedColor) == solidBrush.Color,
            $"{label} should be {expectedColor} but was {solidBrush.Color}.");
    }

    private static Color BrushColor(IBrush? brush)
    {
        return Assert.IsAssignableFrom<ISolidColorBrush>(brush).Color;
    }

    private static string? NormalizeNewlines(string? text)
    {
        return text?.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n');
    }

    private static Rect GetBoundsRelativeTo(Control child, Visual ancestor)
    {
        var point = child.TranslatePoint(new Point(0, 0), ancestor);
        Assert.NotNull(point);
        return new Rect(point!.Value, child.Bounds.Size);
    }

    private static async Task DragSelectTextAsync(Window window, SelectableTextBlock block, bool avoidTopChrome = false, double startLineOffsetMultiplier = 0.5)
    {
        Assert.True(block.Bounds.Width > 0, "Selectable text must be laid out before dragging.");
        Assert.True(block.Bounds.Height > 0, "Selectable text must be laid out before dragging.");

        var bounds = GetBoundsRelativeTo(block, window);
        var lineHeight = ResolveLineHeight(block);
        var startY = avoidTopChrome && bounds.Top < 80
            ? bounds.Top + Math.Min(bounds.Height / 2, lineHeight * 3)
            : bounds.Top + Math.Min(bounds.Height / 2, lineHeight * startLineOffsetMultiplier);
        var start = new Point(bounds.Left + Math.Min(Math.Max(4, bounds.Width / 8), 32), startY);
        var end = new Point(
            bounds.Left + Math.Max(12, Math.Min(bounds.Width - 4, 220)),
            bounds.Top + Math.Max(lineHeight + 2, bounds.Height - (lineHeight / 2)));

        window.MouseMove(start, RawInputModifiers.None);
        await WaitForLayoutAsync(1);
        window.MouseDown(start, MouseButton.Left, RawInputModifiers.LeftMouseButton);
        await WaitForLayoutAsync(1);
        Assert.True(block.IsFocused, "Pointer press should focus the native selectable text owner without test pre-focus.");
        window.MouseMove(new Point(start.X, end.Y), RawInputModifiers.LeftMouseButton);
        await WaitForLayoutAsync(1);
        window.MouseMove(end, RawInputModifiers.LeftMouseButton);
        await WaitForLayoutAsync(1);
        window.MouseUp(end, MouseButton.Left, RawInputModifiers.None);
        await WaitForLayoutAsync(2);
    }

    private static async Task<string?> CopySelectedTextThroughKeyboardAsync(Window window)
    {
        Assert.NotNull(window.Clipboard);
        await window.Clipboard!.SetTextAsync("__turninlay_clipboard_sentinel__");
        window.KeyPressQwerty(PhysicalKey.C, RawInputModifiers.Control);
        await WaitForLayoutAsync(2);
        return NormalizeNewlines(await window.Clipboard.TryGetTextAsync());
    }

    private static void RightClickSelectableText(Window window, SelectableTextBlock block)
    {
        var bounds = GetBoundsRelativeTo(block, window);
        var point = ResolveSelectableHitPoint(window, block, bounds, bounds.Center, ResolveLineHeight(block));
        window.MouseMove(point, RawInputModifiers.None);
        window.MouseDown(point, MouseButton.Right, RawInputModifiers.RightMouseButton);
        window.MouseUp(point, MouseButton.Right, RawInputModifiers.None);
    }

    private static Point ResolveSelectableHitPoint(Window window, SelectableTextBlock block, Rect bounds, Point preferred, double lineHeight)
    {
        PublishHeadlessInputState();
        if (IsSelectableHitTarget(window, block, preferred))
        {
            return preferred;
        }

        foreach (var yOffset in new[] { lineHeight / 2, lineHeight, lineHeight * 1.5, lineHeight * 2 })
        {
            foreach (var xOffset in new[] { 4d, 12d, 24d, 40d, 64d })
            {
                var candidate = new Point(
                    bounds.Left + Math.Min(Math.Max(1, bounds.Width - 1), xOffset),
                    bounds.Top + Math.Min(Math.Max(1, bounds.Height - 1), yOffset));
                if (IsSelectableHitTarget(window, block, candidate))
                {
                    return candidate;
                }
            }
        }

        return preferred;
    }

    private static bool IsSelectableHitTarget(Window window, SelectableTextBlock block, Point point)
    {
        var hit = window.InputHitTest(point);
        return hit is Visual visual && (ReferenceEquals(visual, block) || visual.GetVisualAncestors().Contains(block));
    }

    private static void PublishHeadlessInputState()
    {
        // InputHitTest consumes the published render tree, not only completed measure/arrange.
        Dispatcher.UIThread.RunJobs();
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        Dispatcher.UIThread.RunJobs();
    }

    private static double ResolveLineHeight(TextBlock block)
    {
        return block.LineHeight > 0 && !double.IsNaN(block.LineHeight) && !double.IsInfinity(block.LineHeight)
            ? block.LineHeight
            : Math.Max(1, block.FontSize * 1.4);
    }

    private static Border FindTranscriptTextBubble(Window window, string text)
    {
        var bubbles = window.GetVisualDescendants()
            .OfType<TextBlock>()
            .Where(block => block.IsVisible && string.Equals(NormalizeNewlines(ReadTextBlockText(block)), NormalizeNewlines(text), StringComparison.Ordinal))
            .Select(block => block.GetVisualAncestors()
                .OfType<Border>()
                .FirstOrDefault(border => border.Name == "TranscriptTextBlock"))
            .Where(border => border is not null)
            .Distinct()
            .ToArray();
        return Assert.Single(bubbles)!;
    }

    private static SelectableTextBlock AssertVisibleSelectableText(Window window, string text)
    {
        var block = Assert.Single(window.GetVisualDescendants()
            .OfType<SelectableTextBlock>()
            .Where(candidate => IsEffectivelyVisible(candidate) && string.Equals(NormalizeNewlines(ReadSelectableText(candidate)), NormalizeNewlines(text), StringComparison.Ordinal)));
        Assert.Equal(NormalizeNewlines(text), NormalizeNewlines(ReadSelectableText(block)));
        return block;
    }

    private static SelectableTextBlock AssertVisibleSelectableTextContaining(Window window, string text)
    {
        return Assert.Single(window.GetVisualDescendants()
            .OfType<SelectableTextBlock>()
            .Where(candidate => IsEffectivelyVisible(candidate)
                && NormalizeNewlines(ReadSelectableText(candidate))?.Contains(text, StringComparison.Ordinal) == true));
    }

    private static string? ReadTextBlockText(TextBlock block)
    {
        return block is SelectableTextBlock selectable ? ReadSelectableText(selectable) : block.Text;
    }

    private static string? ReadSelectableText(SelectableTextBlock block)
    {
        if (block.Text is not null)
        {
            return block.Text;
        }

        if (block.Inlines is null)
        {
            return null;
        }

        var builder = new StringBuilder();
        foreach (var inline in block.Inlines)
        {
            if (inline is Run run)
            {
                builder.Append(run.Text);
            }
            else if (inline is LineBreak)
            {
                builder.Append('\n');
            }
        }

        return builder.ToString();
    }

    private static TextBlock AssertVisibleNonSelectableText(Window window, string text)
    {
        var block = Assert.Single(window.GetVisualDescendants()
            .OfType<TextBlock>()
            .Where(candidate => IsEffectivelyVisible(candidate) && string.Equals(candidate.Text, text, StringComparison.Ordinal)));
        Assert.IsNotType<SelectableTextBlock>(block);
        return block;
    }

    private static void AssertTranscriptSelectableHitArea(SelectableTextBlock block)
    {
        Assert.Contains("transcriptSelectableHitArea", block.Classes);
        Assert.Equal(Colors.Transparent, BrushColor(block.Background));
    }

    private static void AssertNoTranscriptSelectableHitArea(TextBlock block)
    {
        Assert.DoesNotContain("transcriptSelectableHitArea", block.Classes);
    }

    private static Border AssertVisibleInlineThinkingIndicator(Window window)
    {
        return Assert.Single(window.GetVisualDescendants()
            .OfType<Border>()
            .Where(border => border.Name == "InlineThinkingIndicatorCard" && IsEffectivelyVisible(border)));
    }

    private static TextBlock AssertVisibleInlineThinkingIndicatorText(Window window)
    {
        return Assert.Single(window.GetVisualDescendants()
            .OfType<TextBlock>()
            .Where(block => block.Name == "InlineThinkingIndicatorTextBlock" && IsEffectivelyVisible(block)));
    }

    private static void AssertNoVisibleInlineThinkingIndicator(Window window)
    {
        Assert.DoesNotContain(window.GetVisualDescendants()
            .OfType<Border>(),
            border => border.Name == "InlineThinkingIndicatorCard" && IsEffectivelyVisible(border));
    }

    private static bool HasVisibleInlineThinkingIndicatorHostedBy(Window window, string messageId)
    {
        return window.GetVisualDescendants()
            .OfType<Border>()
            .Any(border => border.Name == "InlineThinkingIndicatorCard"
                && IsEffectivelyVisible(border)
                && border.DataContext is not null
                && string.Equals(ReadStringProperty(border.DataContext, "Id"), messageId, StringComparison.Ordinal));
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
            nameof(TurnInlayMessageRole.User) => Color.Parse("#7AA2F7"),
            nameof(TurnInlayMessageRole.Tool) => Color.Parse("#7DD3FC"),
            nameof(TurnInlayMessageRole.Assistant) => Color.Parse("#8FD694"),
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

    private static void AddComposerAttachmentsForTest(AgentSessionView control, IReadOnlyList<TurnInlayPromptAttachment> attachments)
    {
        var method = typeof(AgentSessionView).GetMethod("AddComposerAttachments", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(method);
        method!.Invoke(control, [attachments]);
    }

    private static TurnInlayExternalOpenRequest CreateExternalRequestForTest(string target)
    {
        var method = typeof(AgentSessionView).GetMethod("TryCreateExternalRequest", BindingFlags.Static | BindingFlags.NonPublic);
        Assert.NotNull(method);
        var arguments = new object?[] { target, null, null };
        var result = (bool)method!.Invoke(null, arguments)!;
        Assert.True(result);
        return Assert.IsType<TurnInlayExternalOpenRequest>(arguments[1]);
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

    private static T ReadAnyProperty<T>(object instance, string propertyName)
    {
        var property = instance.GetType().GetProperty(propertyName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        Assert.NotNull(property);
        return (T)property!.GetValue(instance)!;
    }

    private static void SetAnyProperty(object instance, string propertyName, object? value)
    {
        var property = instance.GetType().GetProperty(propertyName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        Assert.NotNull(property);
        property!.SetValue(instance, value);
    }

    private static IEnumerable<object> ReadViewModelMessages(AgentSessionView control)
    {
        Assert.NotNull(control.DataContext);
        return ReadProperty<IEnumerable<object>>(control.DataContext!, "Messages");
    }

    private static string ReadMessagePlainText(AgentSessionView control, string messageId)
    {
        var message = ReadViewModelMessages(control).SingleOrDefault(message => string.Equals(ReadStringProperty(message, "Id"), messageId, StringComparison.Ordinal));
        return message is null ? string.Empty : ReadProperty<string>(message, "PlainText");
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

    private static T ReadNonPublicField<T>(object instance, string fieldName)
    {
        var field = instance.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(field);
        return (T)field!.GetValue(instance)!;
    }

    private sealed class ControlledControlMarkdownRenderer
    {
        private readonly object _gate = new();
        private readonly List<ControlledControlMarkdownRenderCall> _calls = [];
        private int _activeRenders;
        private bool _disposed;

        public IReadOnlyList<string> StartedMarkdown
        {
            get
            {
                lock (_gate)
                {
                    return _calls.Select(static call => call.Markdown).ToArray();
                }
            }
        }

        public int StartCount
        {
            get
            {
                lock (_gate)
                {
                    return _calls.Count;
                }
            }
        }

        public TurnInlayMarkdownParseResult Render(string markdown)
        {
            var call = new ControlledControlMarkdownRenderCall(markdown, Dispatcher.UIThread.CheckAccess());
            lock (_gate)
            {
                if (_disposed)
                {
                    call.Dispose();
                    throw new ObjectDisposedException(nameof(ControlledControlMarkdownRenderer));
                }

                _calls.Add(call);
                _activeRenders++;
                Monitor.PulseAll(_gate);
            }

            try
            {
                call.WaitForCompletion();
                return TurnInlayMarkdownRenderer.Render(markdown);
            }
            finally
            {
                lock (_gate)
                {
                    _activeRenders--;
                    Monitor.PulseAll(_gate);
                }
            }
        }

        public Task<ControlledControlMarkdownRenderCall> WaitForStartAsync(string markdown)
        {
            return Task.Run(() =>
            {
                var deadline = DateTime.UtcNow.AddSeconds(5);
                lock (_gate)
                {
                    while (true)
                    {
                        var call = _calls.FirstOrDefault(candidate => string.Equals(candidate.Markdown, markdown, StringComparison.Ordinal));
                        if (call is not null)
                        {
                            return call;
                        }

                        var remaining = deadline - DateTime.UtcNow;
                        if (remaining <= TimeSpan.Zero)
                        {
                            throw new TimeoutException($"Timed out waiting for render start: {markdown}");
                        }

                        Monitor.Wait(_gate, remaining);
                    }
                }
            });
        }

        public Task WaitForActiveRenderCountAsync(int expected)
        {
            return Task.Run(() =>
            {
                var deadline = DateTime.UtcNow.AddSeconds(5);
                lock (_gate)
                {
                    while (_activeRenders != expected)
                    {
                        var remaining = deadline - DateTime.UtcNow;
                        if (remaining <= TimeSpan.Zero)
                        {
                            throw new TimeoutException($"Timed out waiting for {expected} active Markdown render(s).");
                        }

                        Monitor.Wait(_gate, remaining);
                    }
                }
            });
        }

        public async Task ReleaseAllAndDrainAsync()
        {
            ControlledControlMarkdownRenderCall[] calls;
            lock (_gate)
            {
                if (_disposed)
                {
                    return;
                }

                _disposed = true;
                calls = _calls.ToArray();
            }

            foreach (var call in calls)
            {
                call.Complete();
            }

            await WaitForActiveRenderCountAsync(0);
            foreach (var call in calls)
            {
                call.Dispose();
            }
        }
    }

    private sealed class ControlledControlMarkdownRenderCall : IDisposable
    {
        private readonly ManualResetEventSlim _complete = new();

        public ControlledControlMarkdownRenderCall(string markdown, bool startedOnUiThread)
        {
            Markdown = markdown;
            StartedOnUiThread = startedOnUiThread;
        }

        public string Markdown { get; }

        public bool StartedOnUiThread { get; }

        public bool IsCompleted => _complete.IsSet;

        public void Complete() => _complete.Set();

        public void WaitForCompletion()
        {
            if (!_complete.Wait(TimeSpan.FromSeconds(5)))
            {
                throw new TimeoutException($"Timed out waiting to complete render: {Markdown}");
            }
        }

        public void Dispose() => _complete.Dispose();
    }

    private static void AssertTranscriptInteractionStateReset(AgentSessionView control)
    {
        Assert.True(ReadNonPublicField<bool>(control, "_transcriptBottomLocked"));
        Assert.False(ReadNonPublicField<bool>(control, "_transcriptFollowQueued"));
        Assert.False(ReadNonPublicField<bool>(control, "_transcriptUserScrollActive"));
        Assert.False(ReadNonPublicField<bool>(control, "_transcriptUserScrollPending"));
        Assert.Null(ReadNonPublicField<object?>(control, "_transcriptViewportAnchor"));
        Assert.False(ReadNonPublicField<bool>(control, "_transcriptAnchorRestoreQueued"));
        Assert.Null(ReadNonPublicField<Control?>(control, "_pendingTranscriptDetailInteraction"));
        Assert.Null(ReadNonPublicField<Control?>(control, "_pendingTranscriptDetailAnchor"));
        Assert.False(ReadNonPublicField<bool>(control, "_hasPendingTranscriptDetailAnchorPoint"));
    }

    private static bool AreSameOrAdjacentHugeMessageIds(string expected, string actual)
    {
        return AreSameOrAdjacentIndexedMessageIds(expected, actual, "msg-huge-");
    }

    private static bool AreWithinHugeMessageIds(string expected, string actual, int tolerance)
    {
        return AreWithinIndexedMessageIds(expected, actual, "msg-huge-", tolerance);
    }

    private static bool AreWithinLongMessageIds(string expected, string actual, int tolerance)
    {
        return AreWithinIndexedMessageIds(expected, actual, "msg-long-", tolerance);
    }

    private static bool AreSameOrAdjacentVariableMessageIds(string expected, string actual)
    {
        return AreSameOrAdjacentIndexedMessageIds(expected, actual, "msg-variable-");
    }

    private static bool AreSameOrAdjacentIndexedMessageIds(string expected, string actual, string prefix)
    {
        return AreWithinIndexedMessageIds(expected, actual, prefix, tolerance: 1);
    }

    private static bool AreWithinIndexedMessageIds(string expected, string actual, string prefix, int tolerance)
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
            && Math.Abs(expectedIndex - actualIndex) <= tolerance;
    }

    private static string ReadFirstStringSegment(object instance, string propertyName)
    {
        var value = instance.GetType().GetProperty(propertyName)!.GetValue(instance);
        var segments = Assert.IsAssignableFrom<IEnumerable<string>>(value);
        return segments.First();
    }
}
