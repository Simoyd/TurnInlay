using OpenCodeAvalonia.Core;

namespace OpenCodeAvalonia.Controls;

internal sealed record OpenCodeTranscriptDemand(
    IReadOnlyDictionary<string, bool> Expansion,
    string? SelectedMarkerId,
    string? SelectedMessageId,
    IReadOnlyDictionary<string, int> MountedFingerprints);

internal sealed record OpenCodeTranscriptNode(
    OpenCodePreparedMessageDescription Description,
    OpenCodeMessageRenderOptions Options,
    bool SuppressEmpty,
    bool Streaming,
    bool Expanded,
    bool SelectedBody,
    IReadOnlyList<OpenCodeTranscriptNode> Children);

internal sealed record OpenCodeTranscriptProjectionData(
    IReadOnlyList<OpenCodeMessage> Current,
    IReadOnlyList<OpenCodeTranscriptNode> Nodes,
    IReadOnlySet<string> Owners);

internal sealed record OpenCodeCurrentTranscriptProjection(
    IReadOnlyList<OpenCodeMessage> Rows,
    OpenCodeMessageRenderOptions Options,
    string? SuppressEmptyMessageId,
    int StreamingIndex,
    OpenCodeTranscriptNode? StreamingNode);

// Immutable owner-bound text data, held by one preparation batch, not a cache of
// mutable adapters. Binding and selection-island grouping are pure worker work.
internal sealed record OpenCodePreparedMarkdownData(OpenCodeMarkdownParseResult Parsed,
    IReadOnlyList<OpenCodeTextBlockViewItem> Blocks, IReadOnlyList<OpenCodeTextBlockViewItem> Rendered);

// Background-only pure transforms. Runtime facts and local demand are captured before
// entry; this owner never consults a live session, binding, dispatcher or visual tree.
internal static class OpenCodeTranscriptPreparation
{
    // Both lanes need current topology and the live row. This is request-owned
    // data only; neither lane waits for the other's details, parsing or commit.
    internal static OpenCodeCurrentTranscriptProjection ProjectCurrent(OpenCodeTranscriptInput input,
        IReadOnlyList<OpenCodeSessionBoundTask> tasks, OpenCodeFeatureToggles toggles, bool diagnostics,
        Func<OpenCodeMessage, OpenCodeMessageRenderOptions, bool, bool, OpenCodePreparedMessageDescription> describe)
    {
        var current = OpenCodeTranscriptProjection.ProjectTranscriptBaseline(input);
        var finals = OpenCodeTranscriptProjection.GetFinalOutputMessageIds(input);
        var options = OpenCodeMessageRenderOptions.Create(input.Capabilities, toggles, diagnostics, finals) with
        {
            ReplacementContext = OpenCodeTranscriptToolReplacementContext.Create(input, current,
                toggles.ShowTaskProgress && input.Capabilities.SupportsTaskProgress, tasks),
        };
        var suppress = OpenCodeControlViewModel.ResolveLiveEmptyAssistantNoticeSuppressionMessageId(current, input.State);
        var streamingIndex = OpenCodeControlViewModel.ResolveLiveTranscriptMessageIndex(current, input.State, options);
        OpenCodeTranscriptNode? streaming = null;
        if (streamingIndex >= 0)
        {
            var row = current[streamingIndex];
            var suppressEmpty = row.Id == suppress;
            streaming = new(describe(row, options, suppressEmpty, true), options, suppressEmpty, true, false, false, []);
        }
        return new(current, options, suppress, streamingIndex, streaming);
    }

    internal static OpenCodeTranscriptProjectionData ProjectSettled(OpenCodeTranscriptInput input,
        OpenCodeCurrentTranscriptProjection current, OpenCodeTranscriptDemand demand, IReadOnlyList<OpenCodeSessionBoundTask> tasks,
        Func<OpenCodeMessage, OpenCodeMessageRenderOptions, bool, bool, OpenCodePreparedMessageDescription> describe)
    {
        var selectedProjection = input.Baseline is not null ? OpenCodeTranscriptProjection.ProjectSelectedTranscriptRows(input.SelectedRegion) : [];
        IReadOnlyList<OpenCodeMessage> selected = [];
        if (input.Baseline is { } baseline && input.SelectedRegion.Status == OpenCodeCompactionRegionBodyStatus.Complete)
        {
            // Reuse the raw projection for owner reconciliation; the rendered
            // body omits its current-summary duplicate and historical Retry.
            var currentSummaryIds = baseline.CurrentRows.Where(row => row.Message.Metadata.IsSummaryMessage)
                .Select(row => row.Message.Id).ToHashSet(StringComparer.Ordinal);
            selected = selectedProjection.Where(message => !message.Metadata.IsSummaryMessage || !currentSummaryIds.Contains(message.Id))
                .Select(message => message with { AvailableActions = message.AvailableActions & ~OpenCodeMessageActionAvailability.Retry }).ToArray();
        }
        var options = current.Options;
        var historicalOptions = options with
        {
            // A current and historical presentation of the same canonical tool is
            // not a duplicate tool owner. Historical todos never borrow live state.
            ReplacementContext = OpenCodeTranscriptToolReplacementContext.Create(input, selected, false, tasks),
        };
        var nodes = current.Rows.Select((message, index) => index == current.StreamingIndex
            ? current.StreamingNode!
            : Node(message, options, historical: false)).ToArray();
        return new(current.Rows, nodes,
            OpenCodeTranscriptProjection.GetProjectionPresentationOwnerIds(input, current.Rows, selectedProjection));

        OpenCodeTranscriptNode Node(OpenCodeMessage source, OpenCodeMessageRenderOptions rowOptions, bool historical)
        {
            var expanded = false;
            var selectedBody = false;
            IReadOnlyList<OpenCodeMessage> children = [];
            if (source.Parts.FirstOrDefault() is OpenCodeWorkingSpanMessagePart working)
            {
                var key = OpenCodeTranscriptProjectionKeys.CreateWorkingExpansionKey(source.Id);
                expanded = demand.Expansion.GetValueOrDefault(key)
                    || demand.SelectedMessageId is { } focused
                    && working.Messages.SelectMany(OpenCodeTranscriptProjection.EnumerateProjectedSourceIds).Contains(focused);
                if (expanded) children = working.Messages;
            }
            else if (source.Parts.FirstOrDefault() is OpenCodeCompactionSummaryMessagePart summary)
            {
                expanded = rowOptions.ShowCompactionRecall && summary.Descriptor?.MarkerId == demand.SelectedMarkerId;
                selectedBody = expanded && summary.Descriptor == input.SelectedRegion.Descriptor;
                if (selectedBody && input.SelectedRegion.Status == OpenCodeCompactionRegionBodyStatus.Complete) children = selected;
            }
            var isStreaming = !historical && source.Id == current.StreamingNode?.Description.Source.Id;
            var suppressEmpty = source.Id == current.SuppressEmptyMessageId || historical && source.Metadata.IsSummaryMessage;
            var description = describe(source, rowOptions, suppressEmpty, isStreaming);
            return new(description, rowOptions, suppressEmpty, isStreaming, expanded, selectedBody,
                children.Select(child => Node(child, selectedBody ? historicalOptions : rowOptions, historical || selectedBody)).ToArray());
        }
    }

    internal static IEnumerable<OpenCodeTranscriptNode> EnumerateNodes(IEnumerable<OpenCodeTranscriptNode> nodes)
    {
        foreach (var node in nodes)
        {
            yield return node;
            foreach (var child in EnumerateNodes(node.Children)) yield return child;
        }
    }

    internal static IReadOnlyDictionary<string, OpenCodeMessage> SourceInventory(OpenCodeTranscriptInput input)
    {
        var sources = new Dictionary<string, OpenCodeMessage>(StringComparer.Ordinal);
        foreach (var message in input.Messages.Concat(input.Baseline?.CurrentRows.Select(row => row.Message) ?? [])
                     .Concat(input.SelectedRegion.Rows.Select(row => row.Message)))
        {
            if (!input.RetiredOwnerIds.Contains(message.Id))
                sources[message.Id] = message;
        }
        if (input.SelectedRegion.PrecedingSummaryRow is { Message: var preceding } && !input.RetiredOwnerIds.Contains(preceding.Id))
            sources[preceding.Id] = preceding;
        return sources;
    }
}
