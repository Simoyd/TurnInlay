using System.Globalization;
using OpenCodeAvalonia.Core;

namespace OpenCodeAvalonia.SampleHost;

public sealed class SampleCompactionDebugSession : IOpenCodeSession, IOpenCodeTranscriptWorkBoundarySession
{
    public const long DefaultFakeContextTokens = 190_000;
    public const long MaximumFakeContextTokens = 10_000_000;

    private const long FakeContextWindowTokens = 200_000;

    private readonly List<OpenCodeMessage> _messages;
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

    public string? Title { get; } = "Transcript collapse UI fixture";

    public OpenCodeSessionState State { get; private set; } = OpenCodeSessionState.Ready;

    public string StatusText { get; private set; } = "Transcript-collapse UI fixture loaded; no runtime compaction or model call was made.";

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
            new OpenCodeDiagnosticItem("fixture", "sample-host transcript collapse UI fixture"),
        };
        var messages = new[]
        {
            Message(
                "fake-prompt",
                OpenCodeMessageRole.User,
                now,
                [
                    new OpenCodeTextMessagePart(
                        "Sample-only transcript-collapse UI fixture. This message represents a prompt boundary for rendering tests only.",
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
                diagnostics,
                new OpenCodeMessageMetadata(ModelSelection(), "sample-host") { ParentMessageId = "fake-prompt", FinishReason = "tool-calls" }),
            Message(
                "fake-compaction-marker",
                OpenCodeMessageRole.User,
                now.AddSeconds(2),
                [new OpenCodeCompactionMessagePart(IsAutomatic: false, IsOverflow: false) { MarkerId = "fixture-marker", TailStartMessageId = "fixture-tail" }],
                diagnostics),
            Message(
                "fake-summary",
                OpenCodeMessageRole.Assistant,
                now.AddSeconds(3),
                [
                    new OpenCodeTextMessagePart(
                        "Sample-host transcript-collapse fixture summary: this is fake UI data for collapsed-row rendering only.",
                        OpenCodeTextFormat.Markdown),
                ],
                diagnostics,
                new OpenCodeMessageMetadata(ModelSelection(), "sample-host") { ParentMessageId = "fake-compaction-marker", IsSummaryMessage = true }),
            Message(
                "fake-continue",
                OpenCodeMessageRole.User,
                now.AddSeconds(4),
                [
                    new OpenCodeTextMessagePart("Continue transcript-collapse rendering fixture.")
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
                        $"Transcript-collapse UI fixture loaded with `{fakeContextTokens.ToString("N0", CultureInfo.InvariantCulture)}` fake context tokens. No runtime compaction, prompt, or provider call was made.",
                        OpenCodeTextFormat.Markdown),
                ],
                diagnostics,
                new OpenCodeMessageMetadata(ModelSelection(), "sample-host") { ParentMessageId = "fake-continue", FinishReason = "stop" }),
        };
        var compaction = new OpenCodeTranscriptCompactionCollapse(
            "fake-compaction-marker",
            "fake-summary",
            "fixture only, no runtime compaction",
            "This sample-host fixture represents transcript-collapse UI data only. It does not prove automatic context-pressure compaction or provider-backed continuation.",
            ["fake-hidden-work"],
            Array.Empty<string>(),
            ["fake-continue"],
            Array.Empty<string>(),
            "fixture-marker",
            "fixture-tail");
        var boundary = new OpenCodeTranscriptWorkBoundary(
            "fake-collapse-ui-fixture",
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
        cancellationToken.ThrowIfCancellationRequested();
        LastError = "The transcript-collapse UI fixture is read-only. Use Restart to return to the live OpenCode runtime path.";
        Changed?.Invoke(this, new OpenCodeSessionChangedEventArgs(OpenCodeSessionChangeKind.Error));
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
        StatusText = "Transcript-collapse UI fixture disposed.";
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
            AvailableModels = [new OpenCodeModelOption("sample", "fixture-context", "Sample fixture-context model", Array.Empty<string>(), SupportsReasoning: true, SupportsToolCalls: true) { ProviderName = "Sample", ContextWindowTokens = FakeContextWindowTokens }],
            CurrentModel = ModelSelection(),
        };
    }

    private static OpenCodeModelSelection ModelSelection()
    {
        return new OpenCodeModelSelection("sample", "fixture-context");
    }

    private IReadOnlyList<OpenCodeDiagnosticItem> CreateDiagnostics()
    {
        return
        [
            new OpenCodeDiagnosticItem("tokens.total", FakeContextTokens.ToString(CultureInfo.InvariantCulture)),
            new OpenCodeDiagnosticItem("fixture", "sample-host transcript collapse UI fixture"),
        ];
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
