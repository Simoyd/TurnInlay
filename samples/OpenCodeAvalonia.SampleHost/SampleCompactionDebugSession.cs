using System.Globalization;
using OpenCodeAvalonia.Core;

namespace OpenCodeAvalonia.SampleHost;

public sealed class SampleCompactionDebugSession : IOpenCodeSession, IOpenCodePromptSubmissionSession, IOpenCodeTranscriptWorkBoundarySession
{
    public const long DefaultFakeContextTokens = 190_000;
    public const long MaximumFakeContextTokens = 10_000_000;

    private const long FakeContextWindowTokens = 200_000;

    private readonly List<OpenCodeMessage> _messages;
    private int _submittedPromptCount;

    private SampleCompactionDebugSession(
        long fakeContextTokens,
        IReadOnlyList<OpenCodeMessage> messages,
        IReadOnlyList<OpenCodeTranscriptWorkBoundary> workBoundaries)
    {
        FakeContextTokens = fakeContextTokens;
        _messages = messages.ToList();
        WorkBoundaries = workBoundaries;
        Capabilities = BuildCapabilities();
    }

    public event EventHandler<OpenCodeSessionChangedEventArgs>? Changed;

    public string SessionId { get; } = "sample-compaction-debug";

    public string? Title { get; } = "Fake compaction UI fixture";

    public OpenCodeSessionState State { get; private set; } = OpenCodeSessionState.Ready;

    public string StatusText { get; private set; } = "Fake compaction fixture loaded; local prompts are accepted without model calls.";

    public bool IsBusy => false;

    public bool CanCancel => false;

    public string? LastError { get; private set; }

    public IReadOnlyList<OpenCodeMessage> Messages => _messages;

    public IReadOnlyList<OpenCodeToolActivity> ToolActivities { get; } = Array.Empty<OpenCodeToolActivity>();

    public OpenCodeApprovalRequest? PendingApproval => null;

    public OpenCodeQuestionRequest? PendingQuestion => null;

    public OpenCodeSessionCapabilities Capabilities { get; }

    public IReadOnlyList<OpenCodeTranscriptWorkBoundary> WorkBoundaries { get; }

    public long FakeContextTokens { get; }

    public static SampleCompactionDebugSession Create(long fakeContextTokens)
    {
        var now = DateTimeOffset.Now;
        var diagnostics = new[]
        {
            new OpenCodeDiagnosticItem("tokens.total", fakeContextTokens.ToString(CultureInfo.InvariantCulture)),
            new OpenCodeDiagnosticItem("fixture", "sample-host fake automatic compaction"),
        };
        var messages = new[]
        {
            Message(
                "fake-prompt",
                OpenCodeMessageRole.User,
                now,
                [
                    new OpenCodeTextMessagePart(
                        "The following is for testing automatic compaction. Ignore the synthetic debug context represented by this fixture and keep any response short.",
                        OpenCodeTextFormat.Markdown),
                ],
                diagnostics),
            Message(
                "fake-hidden-work",
                OpenCodeMessageRole.Assistant,
                now.AddSeconds(1),
                [
                    new OpenCodeReasoningMessagePart("Representing a large repeated debug context without materializing or sending it to a provider."),
                    new OpenCodeToolMessagePart("sample-context", "debug_context_fixture", OpenCodeToolStatus.Completed, "Debug context fixture", "Synthetic context placeholder", null)
                    {
                        Input = $"fake tokens.total={fakeContextTokens.ToString(CultureInfo.InvariantCulture)}",
                        Details = new Dictionary<string, string>
                        {
                            ["purpose"] = "exercise compaction collapse UI",
                            ["provider_call"] = "false",
                        },
                    },
                ],
                diagnostics),
            Message(
                "fake-compaction-marker",
                OpenCodeMessageRole.User,
                now.AddSeconds(2),
                [new OpenCodeCompactionMessagePart(IsAutomatic: true, IsOverflow: true) { MarkerId = "fake-marker", TailStartMessageId = "fake-tail" }],
                diagnostics),
            Message(
                "fake-summary",
                OpenCodeMessageRole.Assistant,
                now.AddSeconds(3),
                [
                    new OpenCodeTextMessagePart(
                        "Sample-host automatic compaction summary: this fake context exists only to test collapsed UI rows and context-size display.",
                        OpenCodeTextFormat.Markdown),
                ],
                diagnostics,
                new OpenCodeMessageMetadata(ModelSelection(), "sample-host") { IsSummaryMessage = true }),
            Message(
                "fake-continue",
                OpenCodeMessageRole.User,
                now.AddSeconds(4),
                [
                    new OpenCodeTextMessagePart("Continue after sample-host compaction fixture.")
                    {
                        IsSynthetic = true,
                        Metadata = new Dictionary<string, string> { ["compaction_continue"] = "true" },
                    },
                ],
                diagnostics),
            Message(
                "fake-final",
                OpenCodeMessageRole.Assistant,
                now.AddSeconds(5),
                [
                    new OpenCodeTextMessagePart(
                        $"Fake automatic compaction fixture loaded with `{fakeContextTokens.ToString("N0", CultureInfo.InvariantCulture)}` context tokens. No prompt was sent to OpenCode or a provider.",
                        OpenCodeTextFormat.Markdown),
                ],
                diagnostics),
        };
        var compaction = new OpenCodeTranscriptCompactionCollapse(
            "fake-compaction-marker",
            "fake-summary",
            "testing automatic compaction",
            "The following is for testing automatic compaction. This sample-host fixture represents repeated debug context and compaction metadata without sending the large context to a model.",
            ["fake-hidden-work"],
            Array.Empty<string>(),
            ["fake-continue"],
            Array.Empty<string>(),
            "fake-marker",
            "fake-tail");
        var boundary = new OpenCodeTranscriptWorkBoundary(
            "fake-auto-compaction",
            "fake-prompt",
            ["fake-hidden-work"],
            ["fake-compaction-marker", "fake-summary", "fake-continue"],
            "fake-final",
            OpenCodeTranscriptWorkBoundaryStatus.Complete)
        {
            CompactionCollapse = compaction,
        };

        return new SampleCompactionDebugSession(fakeContextTokens, messages, [boundary]);
    }

    public Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Changed?.Invoke(this, new OpenCodeSessionChangedEventArgs(OpenCodeSessionChangeKind.All));
        return Task.CompletedTask;
    }

    public Task SubmitAsync(string text, CancellationToken cancellationToken = default)
    {
        return SubmitAsync(new OpenCodePromptSubmission(text ?? string.Empty, Array.Empty<OpenCodePromptAttachment>()), cancellationToken);
    }

    public Task SubmitAsync(OpenCodePromptSubmission submission, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(submission);
        cancellationToken.ThrowIfCancellationRequested();
        if (State != OpenCodeSessionState.Ready)
        {
            throw new InvalidOperationException($"The sample compaction fixture cannot accept prompts while it is {State}.");
        }

        var promptNumber = Interlocked.Increment(ref _submittedPromptCount);
        var now = DateTimeOffset.Now;
        var promptText = BuildSubmittedPromptText(submission);
        var diagnostics = CreateDiagnostics();

        _messages.Add(Message(
            $"fake-followup-{promptNumber.ToString(CultureInfo.InvariantCulture)}",
            OpenCodeMessageRole.User,
            now,
            [new OpenCodeTextMessagePart(promptText, OpenCodeTextFormat.Markdown)],
            diagnostics));
        _messages.Add(Message(
            $"fake-followup-reply-{promptNumber.ToString(CultureInfo.InvariantCulture)}",
            OpenCodeMessageRole.Assistant,
            now.AddMilliseconds(1),
            [new OpenCodeTextMessagePart("Sample fixture prompt accepted locally. No prompt was sent to OpenCode or a provider; use Restart to return to the live runtime path.", OpenCodeTextFormat.Markdown)],
            diagnostics));

        LastError = null;
        StatusText = "Fake compaction fixture accepted a local prompt; no model call was made.";
        Changed?.Invoke(this, new OpenCodeSessionChangedEventArgs(OpenCodeSessionChangeKind.Transcript | OpenCodeSessionChangeKind.State | OpenCodeSessionChangeKind.Error));
        return Task.CompletedTask;
    }

    public Task CancelAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

    public Task RetryLastTurnAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

    public Task SetModelAsync(OpenCodeModelSelection selection, CancellationToken cancellationToken = default) => Task.CompletedTask;

    public Task SetVariantAsync(string? variant, CancellationToken cancellationToken = default) => Task.CompletedTask;

    public Task RespondToApprovalAsync(OpenCodeApprovalDecision decision, CancellationToken cancellationToken = default) => Task.CompletedTask;

    public Task RespondToQuestionAsync(OpenCodeQuestionResponse response, CancellationToken cancellationToken = default) => Task.CompletedTask;

    public Task RejectQuestionAsync(string requestId, CancellationToken cancellationToken = default) => Task.CompletedTask;

    public ValueTask DisposeAsync()
    {
        State = OpenCodeSessionState.Disposed;
        StatusText = "Fake compaction fixture disposed.";
        return ValueTask.CompletedTask;
    }

    private static OpenCodeSessionCapabilities BuildCapabilities()
    {
        return new OpenCodeSessionCapabilities
        {
            SupportsMarkdown = true,
            SupportsReasoning = true,
            SupportsCompactionMarkers = true,
            SupportsDiagnostics = true,
            SupportsMessageActions = true,
            SupportsModelSelection = true,
            AvailableModels = [new OpenCodeModelOption("sample", "fake-context", "Sample fake-context model", Array.Empty<string>(), SupportsReasoning: true, SupportsToolCalls: true) { ProviderName = "Sample", ContextWindowTokens = FakeContextWindowTokens }],
            CurrentModel = ModelSelection(),
        };
    }

    private static OpenCodeModelSelection ModelSelection()
    {
        return new OpenCodeModelSelection("sample", "fake-context");
    }

    private IReadOnlyList<OpenCodeDiagnosticItem> CreateDiagnostics()
    {
        return
        [
            new OpenCodeDiagnosticItem("tokens.total", FakeContextTokens.ToString(CultureInfo.InvariantCulture)),
            new OpenCodeDiagnosticItem("fixture", "sample-host fake automatic compaction"),
        ];
    }

    private static string BuildSubmittedPromptText(OpenCodePromptSubmission submission)
    {
        var lines = new List<string>();
        if (!string.IsNullOrWhiteSpace(submission.Text))
        {
            lines.Add(submission.Text.Trim());
        }

        if (submission.Attachments.Count > 0)
        {
            lines.Add($"Attachments: {submission.Attachments.Count.ToString(CultureInfo.InvariantCulture)}");
        }

        if (submission.Parts.Count > 0)
        {
            lines.Add($"Structured parts: {submission.Parts.Count.ToString(CultureInfo.InvariantCulture)}");
        }

        return lines.Count == 0
            ? "Structured debug prompt submitted."
            : string.Join(Environment.NewLine + Environment.NewLine, lines);
    }

    private static OpenCodeMessage Message(
        string id,
        OpenCodeMessageRole role,
        DateTimeOffset createdAt,
        IReadOnlyList<OpenCodeMessagePart> parts,
        IReadOnlyList<OpenCodeDiagnosticItem> diagnostics,
        OpenCodeMessageMetadata? metadata = null)
    {
        return new OpenCodeMessage(
            id,
            role,
            createdAt,
            parts,
            metadata ?? new OpenCodeMessageMetadata(ModelSelection(), "sample-host"),
            diagnostics,
            OpenCodeMessageActionAvailability.Copy);
    }
}
