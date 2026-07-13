using OpenCodeAvalonia.Core;

namespace OpenCodeAvalonia.Controls;

internal sealed partial class OpenCodeControlViewModel
{
    public OpenCodeProjectionDiagnosticSnapshot ExportProjectionDiagnostics(OpenCodeDiagnosticCaptureOptions options)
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

    private OpenCodeProjectionDiagnosticSnapshot BuildProjectionDiagnostics(
        IReadOnlyList<OpenCodeMessage> source,
        IReadOnlyList<OpenCodeTranscriptWorkBoundary> workBoundaries,
        IReadOnlyList<OpenCodeMessage> projected,
        OpenCodeMessageRenderOptions renderOptions,
        OpenCodeDiagnosticCaptureOptions options)
    {
        var sourceById = source.ToDictionary(message => message.Id, StringComparer.Ordinal);
        var projectedRows = Messages.Select((message, index) => BuildProjectionRowDiagnostics(index, message, options)).ToArray();
        var projectedIds = projected.Select(message => message.Id).ToArray();
        var projectedIdSet = projectedIds.ToHashSet(StringComparer.Ordinal);
        return new OpenCodeProjectionDiagnosticSnapshot(
            DateTimeOffset.UtcNow,
            source.Select(message => message.Id).ToArray(),
            workBoundaries.Select(boundary => boundary.WorkId).ToArray(),
            projectedIds,
            projectedRows,
            workBoundaries.Select(boundary => DescribeProjectionDecision(boundary, sourceById, projectedIdSet, renderOptions)).ToArray());
    }

    private static OpenCodeProjectionRowDiagnosticView BuildProjectionRowDiagnostics(
        int index,
        OpenCodeMessageViewItem message,
        OpenCodeDiagnosticCaptureOptions options)
    {
        var redactedText = OpenCodeDiagnosticTextRedactor.RedactText(message.PlainText, options);
        return new OpenCodeProjectionRowDiagnosticView(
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

    private static OpenCodeProjectionBlockDiagnosticView BuildProjectionBlockDiagnostics(
        int index,
        OpenCodeTranscriptBlockViewItem block)
    {
        var nestedMessages = block.Working?.Messages
            ?? block.CompactionSummary?.Messages
            ?? Array.Empty<OpenCodeMessageViewItem>();
        return new OpenCodeProjectionBlockDiagnosticView(
            index,
            block.Kind.ToString(),
            block.Kind == OpenCodeTranscriptBlockKind.ChildSession ? "child-session:redacted" : block.Key,
            nestedMessages.Select(message => message.Id).ToArray(),
            block.CompactionSummary?.SummaryPreview,
            block.Working?.IsExpanded ?? block.CompactionSummary?.IsExpanded,
            nestedMessages.Sum(message => message.ToolSegments.Count) + (block.Tool is null ? 0 : 1));
    }
}
