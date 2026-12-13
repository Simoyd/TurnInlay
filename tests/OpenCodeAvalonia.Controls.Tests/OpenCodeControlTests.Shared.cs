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
using OpenCodeAvalonia.Core;
using OpenCodeAvalonia.Testing;
using ShapeEllipse = Avalonia.Controls.Shapes.Ellipse;
using ShapePath = Avalonia.Controls.Shapes.Path;

namespace OpenCodeAvalonia.Controls.Tests;

public sealed partial class OpenCodeControlTests : IClassFixture<OpenCodeControlTests.HeadlessFixture>
{
    private readonly SharedHeadlessTestSession _session;

    public OpenCodeControlTests(HeadlessFixture fixture)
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

    private static OpenCodeCompactionSummaryViewItem CreateCompactionSummaryViewItem(bool canRecall, IReadOnlyList<OpenCodeMessage> localMessages)
    {
        var messageCount = Math.Max(1, localMessages.Count);
        return new OpenCodeCompactionSummaryViewItem(
            "v1:test-compaction-summary",
            "Summary preview",
            CreateCompactionRegionDescriptor("msg-start", "marker-1", messageCount, messageCount, "msg-summary", "Summary preview"),
            canRecall);
    }

    private static OpenCodeCompactionRegionDescriptor CreateCompactionRegionDescriptor(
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
        return new OpenCodeCompactionRegionDescriptor(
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

    private static OpenCodeChildTaskLifecycle CreateExactTaskLifecycle(
        OpenCodeSessionReference child,
        string parentSessionId,
        string sourceMessageId,
        string toolCallId,
        OpenCodeToolStatus status,
        DateTimeOffset timestamp,
        string originAgent = "general",
        OpenCodeTaskInputClassification inputClassification = OpenCodeTaskInputClassification.Fresh)
    {
        return new OpenCodeChildTaskLifecycle(
            child,
            parentSessionId,
            sourceMessageId,
            toolCallId,
            status,
            timestamp)
        {
            Authority = OpenCodeTaskBindingAuthority.ExactLiveOrigin,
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
            return new TemporaryDirectory(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "OpenCodeAvalonia.Controls.Tests", Guid.NewGuid().ToString("N")));
        }

        public void Dispose()
        {
            if (Directory.Exists(Path))
            {
                Directory.Delete(Path, recursive: true);
            }
        }
    }

    private sealed class FakeSession : IOpenCodeSession, IOpenCodePromptSubmissionSession, IOpenCodeActiveRunPromptSession, IOpenCodeStagedContextSession, IOpenCodeStagedContextStatusSession, IOpenCodeVisibleContextSession, IOpenCodeSnapshotSession, IOpenCodeAgentSession, IOpenCodeCommandSession, IOpenCodeShellCommandSession, IOpenCodeFileMentionSession, IOpenCodeConversationLifecycleSession, IOpenCodeTranscriptHistorySession, IOpenCodeRuntimeActionSession, IOpenCodeTaskProgressSession, IOpenCodeApprovalHistorySession, IOpenCodeChildTaskLifecycleSession, IOpenCodeChildTaskActivitySession, IOpenCodeRoutedPendingInteractionSession, IOpenCodeBackgroundActivitySession
    {
        public Func<OpenCodeTranscriptInput, OpenCodeTranscriptInput>? OnCaptureTranscriptInput { get; set; }

        public OpenCodeTranscriptInput CaptureTranscriptInput()
        {
            var input = new OpenCodeTranscriptInput(SessionId, Messages, State, Capabilities)
            {
                Baseline = TranscriptBaseline, SelectedRegion = SelectedCompactionRegion,
                RetiredOwnerIds = PhysicallyRetiredTranscriptOwnerIds, TodoItems = TodoItems,
                ChildTasks = ChildTaskLifecycles, ChildTaskActivity = ChildTaskActivitySummaries,
            };
            return OnCaptureTranscriptInput?.Invoke(input) ?? input;
        }
        private readonly object _compactionSelectionGate = new();
        private OpenCodeTranscriptBaseline? _transcriptBaseline;
        private IReadOnlyList<OpenCodeMessage> _messages = Array.Empty<OpenCodeMessage>();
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

        public OpenCodeSessionState State { get; private set; } = OpenCodeSessionState.Ready;

        public string StatusText { get; private set; } = "Ready";

        public bool IsBusy => State != OpenCodeSessionState.Ready;

        public bool CanCancel { get; private set; }

        public bool CanSubmitActiveRunPrompt => Capabilities.SupportsActiveRunPromptFollowUp
                                                && CanCancel
                                                && State is OpenCodeSessionState.Running or OpenCodeSessionState.WaitingForTool;

        public string? LastError { get; private set; }

        public IReadOnlyList<OpenCodeMessage> Messages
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

        public IReadOnlyList<OpenCodeToolActivity> ToolActivities { get; private set; } = Array.Empty<OpenCodeToolActivity>();

        public IReadOnlyList<OpenCodeChildTaskLifecycle> ChildTaskLifecycles { get; set; } = Array.Empty<OpenCodeChildTaskLifecycle>();

        public IReadOnlyList<OpenCodeBackgroundActivity> BackgroundActivities { get; set; } = [];
        public Func<OpenCodeBackgroundActivity, long, int, CancellationToken, Task<OpenCodeBackgroundShellOutputPage>>? ReadShellOutput { get; set; }
        public Task<OpenCodeBackgroundShellOutputPage> ReadBackgroundShellOutputAsync(OpenCodeBackgroundActivity activity, long cursor, int limit, CancellationToken cancellationToken = default) =>
            ReadShellOutput!(activity, cursor, limit, cancellationToken);

        public IReadOnlyDictionary<OpenCodeSessionBoundTaskKey, OpenCodeTaskActivitySummary> ChildTaskActivitySummaries { get; set; } = new Dictionary<OpenCodeSessionBoundTaskKey, OpenCodeTaskActivitySummary>();

        public IReadOnlyList<OpenCodeTodoItem> TodoItems { get; set; } = Array.Empty<OpenCodeTodoItem>();

        public OpenCodeTranscriptBaseline TranscriptBaseline
        {
            get => WithSemanticRows(_transcriptBaseline ?? new OpenCodeTranscriptBaseline(Array.Empty<OpenCodeCompactionRegionDescriptor>()), Messages);
            set => _transcriptBaseline = value;
        }

        private static OpenCodeTranscriptBaseline WithSemanticRows(
            OpenCodeTranscriptBaseline baseline,
            IReadOnlyList<OpenCodeMessage> messages)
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

        private static IReadOnlyList<OpenCodeTranscriptSemanticRow> CreateSemanticRows(IReadOnlyList<OpenCodeMessage> messages) =>
            messages.Select(message => new OpenCodeTranscriptSemanticRow(
                    message.Id,
                    message.Role == OpenCodeMessageRole.Assistant
                        ? OpenCodeTranscriptSemanticRowKind.Final
                        : OpenCodeTranscriptSemanticRowKind.Ordinary,
                    message))
                .ToArray();

        public void SetSemanticRows(params (string MessageId, OpenCodeTranscriptSemanticRowKind Kind, string? SourceMessageId)[] overrides)
        {
            var byMessageId = overrides.ToDictionary(static item => item.MessageId, StringComparer.Ordinal);
            _transcriptBaseline = new OpenCodeTranscriptBaseline(Array.Empty<OpenCodeCompactionRegionDescriptor>())
            {
                CurrentRows = Messages.Select(message =>
                {
                    if (!byMessageId.TryGetValue(message.Id, out var item))
                    {
                        return new OpenCodeTranscriptSemanticRow(
                            message.Id,
                            message.Role == OpenCodeMessageRole.Assistant
                                ? OpenCodeTranscriptSemanticRowKind.Final
                                : OpenCodeTranscriptSemanticRowKind.Ordinary,
                            message);
                    }

                    return new OpenCodeTranscriptSemanticRow(message.Id, item.Kind, message)
                    {
                        SourceMessageId = item.SourceMessageId,
                    };
                }).ToArray(),
            };
        }

        public OpenCodeCompactionRegionBody SelectedCompactionRegion { get; private set; } = OpenCodeCompactionRegionBody.Empty;

        public IReadOnlySet<string> PhysicallyRetiredTranscriptOwnerIds { get; set; } = new HashSet<string>(StringComparer.Ordinal);

        public IReadOnlyList<OpenCodeApprovalHistoryRecord> ApprovalHistory { get; private set; } = Array.Empty<OpenCodeApprovalHistoryRecord>();

        public OpenCodeApprovalRequest? PendingApproval { get; private set; }

        public OpenCodeQuestionRequest? PendingQuestion { get; private set; }

        public OpenCodeSessionCapabilities Capabilities { get; set; } = OpenCodeSessionCapabilities.Empty;

        public event EventHandler<OpenCodeSessionChangedEventArgs>? Changed;

        public OpenCodeApprovalDecision? LastApprovalDecision { get; private set; }

        public OpenCodeApprovalDecision? LastRoutedApprovalDecision { get; private set; }

        public int ApprovalDecisionCount { get; private set; }

        public int RoutedApprovalDecisionCount { get; private set; }

        public OpenCodeQuestionResponse? LastQuestionResponse { get; private set; }

        public OpenCodeQuestionResponse? LastRoutedQuestionResponse { get; private set; }

        public string? LastRoutedQuestionRejectRequestId { get; private set; }

        public string? LastQuestionRejectRequestId { get; private set; }

        public OpenCodePromptSubmission? LastPromptSubmission { get; private set; }

        public OpenCodePromptSubmission? LastActiveRunPromptSubmission { get; private set; }

        public OpenCodeStagedContext? LastStagedContext { get; private set; }

        public OpenCodeVisibleContext? LastVisibleContext { get; private set; }

        public OpenCodeStagedContextStatus StagedContextStatus { get; private set; } = OpenCodeStagedContextStatus.Empty;

        public string? LastSubmittedText { get; private set; }

        public OpenCodeCommandInvocation? LastCommandInvocation { get; private set; }

        public OpenCodeShellCommandInvocation? LastShellCommandInvocation { get; private set; }

        public string? LastSelectedAgent { get; private set; }

        public OpenCodeModelSelection? LastSelectedModel { get; private set; }

        public string? LastSelectedVariant { get; private set; }

        public IReadOnlyList<OpenCodeFileMentionOption>? FileMentionOptions { get; set; }
        public Func<string, CancellationToken, Task<IReadOnlyList<OpenCodeFileMentionOption>>>? FileSearch { get; set; }

        public OpenCodeRuntimeActionKind? LastRuntimeAction { get; private set; }

        public int RuntimeActionCallCount { get; private set; }

        public string? LastRuntimeActionSourceMessageId { get; private set; }

        public Uri? RuntimeActionShareUri { get; set; }

        public TaskCompletionSource<bool>? RuntimeActionRelease { get; set; }
        public OpenCodeEditablePrompt? RuntimeActionRestoredPrompt { get; set; }

        public OpenCodeCompactionRegionDescriptor? LastSelectedRegionDescriptor { get; private set; }

        public OpenCodeCompactionRegionBody? CompactionRegionResult { get; set; }

        public Func<OpenCodeCompactionRegionDescriptor, CancellationToken, Task<OpenCodeCompactionRegionBody>>? CompactionRegionHandler { get; set; }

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

        public TaskCompletionSource<IReadOnlyList<OpenCodeApprovalHistoryRecord>>? LoadApprovalHistoryRelease { get; set; }

        public OpenCodeApprovalRequest? RoutedChildApproval { get; private set; }

        public OpenCodeQuestionRequest? RoutedChildQuestion { get; private set; }

        public OpenCodeApprovalRequest? RoutedPendingApproval => RoutedChildApproval;

        public OpenCodeQuestionRequest? RoutedPendingQuestion => RoutedChildQuestion;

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

        public void SetCanCancelForTest(bool canCancel)
        {
            CanCancel = canCancel;
        }

        public void SetStateForTest(OpenCodeSessionState state, string statusText, OpenCodeSessionChangeKind changeKind = OpenCodeSessionChangeKind.State)
        {
            State = state;
            StatusText = statusText;
            CanCancel = state is OpenCodeSessionState.Running or OpenCodeSessionState.WaitingForTool or OpenCodeSessionState.WaitingForApproval or OpenCodeSessionState.Cancelling;
            RaiseChanged(changeKind);
        }

        public void SetErrorForTest(OpenCodeSessionState state, string? error)
        {
            LastError = error;
            SetStateForTest(state, error ?? state.ToString(), OpenCodeSessionChangeKind.State | OpenCodeSessionChangeKind.Error);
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
                                DisplayDescriptor = new OpenCodeToolDisplayDescriptor(null, null, null)
                                {
                                    PatchProgress = new OpenCodeToolPatchProgressDescriptor("Applying patch", "3 files, +3/-1")
                                    {
                                        Files =
                                        [
                                            new OpenCodeToolPatchProgressFileDescriptor("src/App.cs", "Patched", 1, 1),
                                            new OpenCodeToolPatchProgressFileDescriptor("docs/new.md", "Created", 2, 0),
                                            new OpenCodeToolPatchProgressFileDescriptor("obsolete.txt", "Deleted", 0, 0),
                                        ],
                                    },
                                },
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

        public static FakeSession CreateWithRoutedChildApproval(string parentSessionId, string childSessionId, string requestId)
        {
            var session = CreateReady(parentSessionId);
            session.RoutedChildApproval = new OpenCodeApprovalRequest(
                requestId,
                childSessionId,
                "edit",
                ["src/**"],
                "call-child",
                "msg-child",
                new Dictionary<string, string>());
            session.State = OpenCodeSessionState.WaitingForApproval;
            session.StatusText = "Waiting for approval";
            session.Capabilities = session.Capabilities with
            {
                SupportsApprovalHandling = true,
                SupportsDiagnostics = true,
                SupportsMessageActions = true,
            };
            return session;
        }

        public void SetApprovalForFeedbackTest(OpenCodeApprovalRequest request, bool routed)
        {
            if (routed) RoutedChildApproval = request;
            else PendingApproval = request;
            RaiseChanged(OpenCodeSessionChangeKind.Approval);
        }

        public static FakeSession CreateWithRoutedChildQuestion(string parentSessionId, string childSessionId, string requestId)
        {
            var session = CreateReady(parentSessionId);
            session.RoutedChildQuestion = new OpenCodeQuestionRequest(
                requestId,
                childSessionId,
                [
                    new OpenCodeQuestionPrompt(
                        "Continue",
                        "How should I continue?",
                        [new OpenCodeQuestionOption("continue", "Proceed with the task")],
                        false,
                        false),
                ],
                "call-child-question",
                "msg-child-question");
            session.State = OpenCodeSessionState.WaitingForApproval;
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
            session.RoutedChildApproval = new OpenCodeApprovalRequest(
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
            session.RoutedChildQuestion = new OpenCodeQuestionRequest(
                questionRequestId,
                childSessionId,
                [
                    new OpenCodeQuestionPrompt(
                        "Continue",
                        "How should I continue?",
                        [new OpenCodeQuestionOption("continue", "Proceed with the task")],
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
            State = OpenCodeSessionState.Ready;
            StatusText = "Runtime ready";
            Messages = Array.Empty<OpenCodeMessage>();
            ToolActivities = Array.Empty<OpenCodeToolActivity>();
            PendingApproval = null;
            PendingQuestion = null;
            TodoItems = Array.Empty<OpenCodeTodoItem>();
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

        public void ReplacePendingApproval(string requestId, string? requestSessionId = null)
        {
            PendingApproval = new OpenCodeApprovalRequest(
                requestId,
                requestSessionId ?? SessionId,
                "edit",
                ["src/**"],
                "call-edge",
                Messages.LastOrDefault()?.Id,
                new Dictionary<string, string>());
            State = OpenCodeSessionState.WaitingForApproval;
            StatusText = "Waiting for approval";
            RaiseChanged(OpenCodeSessionChangeKind.Approval);
        }

        public void ReplacePendingApprovalWithSensitiveCanaries(
            string requestId,
            string patternValue,
            string metadataKey,
            string metadataValue)
        {
            PendingApproval = new OpenCodeApprovalRequest(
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
            State = OpenCodeSessionState.WaitingForApproval;
            StatusText = "Waiting for approval";
            RaiseChanged(OpenCodeSessionChangeKind.Approval);
        }

        public void SetApprovalHistoryForTest(IEnumerable<OpenCodeApprovalHistoryRecord> records)
        {
            ApprovalHistory = records.ToArray();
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

        public void ApplyCombinedTerminalMarkdownAndApprovalChange(string messageId, string text, string requestId)
        {
            var message = CreateMessage(
                messageId,
                OpenCodeMessageRole.Assistant,
                text,
                DateTimeOffset.UtcNow,
                format: OpenCodeTextFormat.Markdown);
            Messages = Messages
                .Append(message with
                {
                    Metadata = message.Metadata with { CompletedAt = DateTimeOffset.UtcNow },
                })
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

        public void SetToolActivitiesForTest(IReadOnlyList<OpenCodeToolActivity> activities)
        {
            ToolActivities = activities;
            RaiseChanged(OpenCodeSessionChangeKind.ToolActivity);
        }

        public void SetTodoItemsForTest(IReadOnlyList<OpenCodeTodoItem> items)
        {
            TodoItems = items;
            Capabilities = Capabilities with { TodoItems = items };
            RaiseChanged(OpenCodeSessionChangeKind.TaskProgress);
        }

        public void ReplacePendingQuestion(string requestId, string? requestSessionId = null)
        {
            PendingQuestion = new OpenCodeQuestionRequest(
                requestId,
                requestSessionId ?? SessionId,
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

        public void ReplaceRoutedPendingApproval(string childSessionId, string requestId)
        {
            RoutedChildApproval = new OpenCodeApprovalRequest(
                requestId,
                childSessionId,
                "edit",
                ["src/**"],
                "call-child",
                "msg-child",
                new Dictionary<string, string>());
            State = OpenCodeSessionState.WaitingForApproval;
            StatusText = "Waiting for approval";
            RaiseChanged(OpenCodeSessionChangeKind.Approval);
        }

        public void ReplaceRoutedPendingQuestion(string childSessionId, string requestId)
        {
            RoutedChildQuestion = new OpenCodeQuestionRequest(
                requestId,
                childSessionId,
                [
                    new OpenCodeQuestionPrompt(
                        "Continue",
                        "How should I continue?",
                        [new OpenCodeQuestionOption("continue", "Proceed with the task")],
                        false,
                        false),
                ],
                "call-child-question",
                "msg-child-question");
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
            SubmitStarted?.TrySetResult(true);
            return CompleteSubmitAsync(cancellationToken);
        }

        public Task SubmitAsync(OpenCodePromptSubmission submission, CancellationToken cancellationToken = default)
        {
            SubmitAsyncCallCount++;
            LastPromptSubmission = submission;
            LastSubmittedText = submission.Text;
            StagedContextStatus = OpenCodeStagedContextStatus.Empty;
            SubmitStarted?.TrySetResult(true);
            return CompleteSubmitAsync(cancellationToken);
        }

        public Task SubmitActiveRunPromptAsync(OpenCodePromptSubmission submission, CancellationToken cancellationToken = default)
        {
            ActiveRunSubmitAsyncCallCount++;
            LastActiveRunPromptSubmission = submission;
            LastSubmittedText = submission.Text;
            StagedContextStatus = OpenCodeStagedContextStatus.Empty;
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

        public Task AppendVisibleContextAsync(OpenCodeVisibleContext context, CancellationToken cancellationToken = default)
        {
            AppendVisibleContextAsyncCallCount++;
            LastVisibleContext = context;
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
                Capabilities.CurrentModel,
                Capabilities.CurrentVariant,
                null,
                Array.Empty<OpenCodeSnapshotCheckpointReference>(),
                Array.Empty<OpenCodeSnapshotNotice>(),
                Title));
        }

        public Task ImportSnapshotAsync(OpenCodeSessionSnapshot snapshot, CancellationToken cancellationToken = default)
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
            if (FileSearch is not null) return FileSearch(query, cancellationToken);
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
            SelectedCompactionRegion = OpenCodeCompactionRegionBody.Empty;
        }

        public async Task SelectCompactionRegionAsync(OpenCodeCompactionRegionDescriptor? descriptor, CancellationToken cancellationToken = default)
        {
            BeginCompactionSelection();
            try
            {
                if (descriptor is null)
                {
                    SelectedCompactionRegion = OpenCodeCompactionRegionBody.Empty;
                    return;
                }

                LastSelectedRegionDescriptor = descriptor;
                CompactionRegionLoadCallCount++;
                SelectedCompactionRegion = new OpenCodeCompactionRegionBody(
                    descriptor,
                    OpenCodeCompactionRegionBodyStatus.Loading,
                    Array.Empty<OpenCodeMessage>());
                RaiseChanged(OpenCodeSessionChangeKind.Transcript);
                var result = CompactionRegionHandler is not null
                    ? await CompactionRegionHandler(descriptor, cancellationToken)
                    : CompactionRegionResult ?? new OpenCodeCompactionRegionBody(
                        descriptor,
                        OpenCodeCompactionRegionBodyStatus.Complete,
                        [CreateMessage("msg-recalled", OpenCodeMessageRole.Assistant, "recalled earlier turn", DateTimeOffset.UtcNow)]);
                SelectedCompactionRegion = result with
                {
                    Rows = result.Rows.Count > 0
                        ? result.Rows
                        : CreateSemanticRows(result.Messages),
                };
                RaiseChanged(OpenCodeSessionChangeKind.Transcript);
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

        public async Task<OpenCodeRuntimeActionResult> ExecuteRuntimeActionAsync(OpenCodeRuntimeActionKind action, CancellationToken cancellationToken = default)
        {
            return await ExecuteRuntimeActionAsync(new OpenCodeRuntimeActionInvocation(action), cancellationToken);
        }

        public async Task<OpenCodeRuntimeActionResult> ExecuteRuntimeActionAsync(OpenCodeRuntimeActionInvocation invocation, CancellationToken cancellationToken = default)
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

            var result = new OpenCodeRuntimeActionResult(action, $"{action} completed")
            { RestoredPrompt = RuntimeActionRestoredPrompt };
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
            ApprovalDecisionCount++;
            LastApprovalDecision = decision;
            if (ApprovalReplyHandler is not null) return ApprovalReplyHandler();
            if (PendingApproval is { } request)
            {
                RecordApprovalDecision(request, decision);
            }
            PendingApproval = null;
            State = PendingQuestion is null ? OpenCodeSessionState.Ready : OpenCodeSessionState.WaitingForApproval;
            StatusText = PendingQuestion is null ? "Ready" : "Waiting for input";
            RaiseChanged(OpenCodeSessionChangeKind.Approval);
            return Task.CompletedTask;
        }

        public Func<Task>? ApprovalReplyHandler { get; set; }

        public Task RespondToRoutedApprovalAsync(OpenCodeApprovalRequest request, OpenCodeApprovalDecision decision, CancellationToken cancellationToken = default)
        {
            RoutedApprovalDecisionCount++;
            LastRoutedApprovalDecision = decision;
            RecordApprovalDecision(request, decision);
            RoutedChildApproval = null;
            State = OpenCodeSessionState.Ready;
            StatusText = "Ready";
            RaiseChanged(OpenCodeSessionChangeKind.Approval);
            return Task.CompletedTask;
        }

        private void RecordApprovalDecision(OpenCodeApprovalRequest request, OpenCodeApprovalDecision decision)
        {
            var status = decision.Reply switch
            {
                OpenCodeApprovalReply.Once => OpenCodeApprovalRecordStatus.AllowedOnce,
                OpenCodeApprovalReply.Always => OpenCodeApprovalRecordStatus.AlwaysAllowed,
                OpenCodeApprovalReply.Reject => OpenCodeApprovalRecordStatus.Rejected,
                _ => throw new ArgumentOutOfRangeException(nameof(decision)),
            };
            var recordedAt = DateTimeOffset.UtcNow;
            var record = new OpenCodeApprovalHistoryRecord(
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

        public async Task<IReadOnlyList<OpenCodeApprovalHistoryRecord>> LoadApprovalHistoryAsync(CancellationToken cancellationToken = default)
        {
            LoadApprovalHistoryStarted?.TrySetResult(true);
            if (LoadApprovalHistoryRelease is { } release)
            {
                return await release.Task.WaitAsync(cancellationToken).ConfigureAwait(false);
            }

            return ApprovalHistory;
        }

        public Task RespondToQuestionAsync(OpenCodeQuestionResponse response, CancellationToken cancellationToken = default)
        {
            LastQuestionResponse = response;
            PendingQuestion = null;
            State = PendingApproval is null ? OpenCodeSessionState.Ready : OpenCodeSessionState.WaitingForApproval;
            StatusText = PendingApproval is null ? "Ready" : "Waiting for approval";
            RaiseChanged(OpenCodeSessionChangeKind.Question);
            return Task.CompletedTask;
        }

        public Task RespondToRoutedQuestionAsync(OpenCodeQuestionRequest request, OpenCodeQuestionResponse response, CancellationToken cancellationToken = default)
        {
            LastRoutedQuestionResponse = response;
            RoutedChildQuestion = null;
            RaiseChanged(OpenCodeSessionChangeKind.Question);
            return Task.CompletedTask;
        }

        public Task RejectQuestionAsync(string requestId, CancellationToken cancellationToken = default)
        {
            LastQuestionRejectRequestId = requestId;
            PendingQuestion = null;
            State = PendingApproval is null ? OpenCodeSessionState.Ready : OpenCodeSessionState.WaitingForApproval;
            StatusText = PendingApproval is null ? "Ready" : "Waiting for approval";
            RaiseChanged(OpenCodeSessionChangeKind.Question);
            return Task.CompletedTask;
        }

        public Task RejectRoutedQuestionAsync(OpenCodeQuestionRequest request, CancellationToken cancellationToken = default)
        {
            LastRoutedQuestionRejectRequestId = request.RequestId;
            RoutedChildQuestion = null;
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

        public CancellationToken LastQuestionCancellationToken { get; private set; }

        public Task<OpenCodeApprovalDecision> RequestApprovalAsync(OpenCodeApprovalRequest request, CancellationToken cancellationToken = default)
        {
            LastApprovalCancellationToken = cancellationToken;
            _approvalRequest.TrySetResult(request);
            return _approvalDecision.Task;
        }

        public Task<OpenCodeQuestionResponse> RequestQuestionAsync(OpenCodeQuestionRequest request, CancellationToken cancellationToken = default)
        {
            LastQuestionCancellationToken = cancellationToken;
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
                && grid.DataContext is OpenCodeMessageViewItem message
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

    private static void AssertOffBottomCenterAnchorPreserved(OpenCodeControl control, ScrollViewer scrollViewer, MessageAnchor expectedAnchor, ScrollState expectedState, int messageTolerance)
    {
        var currentState = ReadScrollState(scrollViewer);
        var currentAnchor = GetCenterVisibleMessageAnchor(control, scrollViewer);
        Assert.NotNull(currentAnchor);
        Assert.True(AreWithinLongMessageIds(expectedAnchor.MessageId, currentAnchor!.Value.MessageId, messageTolerance), $"Expected center anchor to stay within {messageTolerance} row(s). Before={expectedAnchor.MessageId}, After={currentAnchor.Value.MessageId}");
        Assert.InRange(Math.Abs(currentState.OffsetY - expectedState.OffsetY), 0, Math.Max(20, scrollViewer.Viewport.Height * 0.25));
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

    private static async Task WaitForTranscriptAsync(OpenCodeControl control)
    {
        // First admit queued session changes, then join their finite preparation.
        // This is deliberately separate from layout barriers: held-parser/frame
        // tests must be able to observe an uncommitted presentation.
        await WaitForLayoutAsync(2);
        var viewModel = Assert.IsType<OpenCodeControlViewModel>(control.DataContext);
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
        OpenCodeControl control,
        params IOpenCodeSession[] hostOwnedSessions)
        => MountControlForPresentation(control, control, hostOwnedSessions);

    private static MountedControlForPresentation MountControlForPresentation(
        OpenCodeControl control,
        Control presentationRoot,
        params IOpenCodeSession[] hostOwnedSessions)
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
        IEnumerable<OpenCodeControl> controls,
        params IOpenCodeSession[] hostOwnedSessions)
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
        private readonly OpenCodeControl[] _controls;
        private readonly List<IOpenCodeSession> _hostOwnedSessions;
        private int _disposed;

        public MountedControlForPresentation(
            Window window,
            IEnumerable<OpenCodeControl> controls,
            IEnumerable<IOpenCodeSession> hostOwnedSessions)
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

        public void Own(IOpenCodeSession session)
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

    private static async Task OpenSessionMenuAsync(OpenCodeControl control, int layoutPasses = 2)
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

    private static Task InvokeNonPublicTaskHandlerAsync(object target, string methodName, params object?[] arguments)
    {
        var method = target.GetType().GetMethod(methodName, BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(method);
        var parameters = method!.GetParameters();
        var supplied = arguments.Concat(parameters.Skip(arguments.Length).Select(parameter => parameter.DefaultValue)).ToArray();
        return Assert.IsAssignableFrom<Task>(method.Invoke(target, supplied));
    }

    private static List<OpenCodeExternalOpenRequest> CaptureDefaultExternalOpens(OpenCodeControl control)
    {
        var opened = new List<OpenCodeExternalOpenRequest>();
        InvokeNonPublicHandler(
            control,
            "SetDefaultExternalOpenForTesting",
            (Func<OpenCodeExternalOpenRequest, CancellationToken, Task>)((request, _) =>
            {
                opened.Add(request);
                return Task.CompletedTask;
            }));

        return opened;
    }

    private static T ReadResource<T>(OpenCodeControl control, string key)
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
        await window.Clipboard!.SetTextAsync("__oca_clipboard_sentinel__");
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

    private static IEnumerable<object> ReadViewModelMessages(OpenCodeControl control)
    {
        Assert.NotNull(control.DataContext);
        return ReadProperty<IEnumerable<object>>(control.DataContext!, "Messages");
    }

    private static string ReadMessagePlainText(OpenCodeControl control, string messageId)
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

        public OpenCodeMarkdownParseResult Render(string markdown)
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
                return OpenCodeMarkdownRenderer.Render(markdown);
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

    private static void AssertTranscriptInteractionStateReset(OpenCodeControl control)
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
