using TurnInlay.Core;

namespace TurnInlay.Controls;

internal sealed partial class AgentSessionViewViewModel
{
    public TurnInlayProjectionDiagnosticSnapshot ExportProjectionDiagnostics(TurnInlayDiagnosticCaptureOptions options)
    {
        if (!options.IncludeText)
        {
            return _lastProjectionDiagnostics;
        }

        return _lastProjectionDiagnostics with
        {
            Rows = Messages.Select((message, index) => BuildProjectionRowDiagnostics(index, message, options)).ToArray(),
        };
    }

    private TurnInlayProjectionDiagnosticSnapshot BuildProjectionDiagnostics(
        IReadOnlyList<TurnInlayMessage> source,
        IReadOnlyList<TurnInlayMessage> projected,
        TurnInlayMessageRenderOptions renderOptions,
        TurnInlayDiagnosticCaptureOptions options)
    {
        var projectedRows = Messages.Select((message, index) => BuildProjectionRowDiagnostics(index, message, options)).ToArray();
        var projectedIds = projected.Select(message => message.Id).ToArray();
        return new TurnInlayProjectionDiagnosticSnapshot(
            DateTimeOffset.UtcNow,
            source.Select(message => message.Id).ToArray(),
            projectedIds,
            projectedRows,
            Array.Empty<string>());
    }

    private static TurnInlayProjectionRowDiagnosticView BuildProjectionRowDiagnostics(
        int index,
        TurnInlayMessageViewItem message,
        TurnInlayDiagnosticCaptureOptions options)
    {
        var redactedText = TurnInlayDiagnosticTextRedactor.RedactText(message.PlainText, options);
        return new TurnInlayProjectionRowDiagnosticView(
            index,
            message.Id,
            message.Role,
            message.ShowHeader,
            message.Blocks.Select(block => block.Kind.ToString()).ToArray(),
            message.Blocks.Select((block, blockIndex) => BuildProjectionBlockDiagnostics(blockIndex, block)).ToArray(),
            message.ToolSegments.Select(tool => tool.CallId).Where(id => !string.IsNullOrWhiteSpace(id)).ToArray(),
            message.PlainText.Length,
            redactedText?.Hash ?? string.Empty,
            redactedText?.Preview);
    }

    private static TurnInlayProjectionBlockDiagnosticView BuildProjectionBlockDiagnostics(
        int index,
        TurnInlayTranscriptBlockViewItem block)
    {
        var nestedMessages = block.Working?.Messages
            ?? block.CompactionSummary?.Messages
            ?? Array.Empty<TurnInlayMessageViewItem>();
        return new TurnInlayProjectionBlockDiagnosticView(
            index,
            block.Kind.ToString(),
            block.Kind == TurnInlayTranscriptBlockKind.ChildSession ? "child-session:redacted" : block.Key,
            block.Working?.Sources.Select(message => message.Id).ToArray()
                ?? nestedMessages.Select(message => message.Id).ToArray(),
            block.CompactionSummary?.SummaryPreview,
            block.Working?.IsExpanded ?? block.CompactionSummary?.IsExpanded,
            (block.Working?.Sources.Sum(message => message.Parts.OfType<TurnInlayToolMessagePart>().Count())
                ?? nestedMessages.Sum(message => message.ToolSegments.Count)) + (block.Tool is null ? 0 : 1));
    }
}
