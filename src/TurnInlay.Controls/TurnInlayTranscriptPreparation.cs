using TurnInlay.Core;

namespace TurnInlay.Controls;

internal sealed record TurnInlayTranscriptDemand(
    IReadOnlyDictionary<string, bool> Expansion,
    string? SelectedMarkerId,
    string? SelectedMessageId,
    IReadOnlyDictionary<string, int> MountedFingerprints);

internal sealed record TurnInlayTranscriptNode(
    TurnInlayPreparedMessageDescription Description,
    TurnInlayMessageRenderOptions Options,
    bool SuppressEmpty,
    bool Streaming,
    bool Expanded,
    bool SelectedBody,
    IReadOnlyList<TurnInlayTranscriptNode> Children);

internal sealed record TurnInlayTranscriptProjectionData(
    IReadOnlyList<TurnInlayMessage> Current,
    IReadOnlyList<TurnInlayTranscriptNode> Nodes,
    IReadOnlySet<string> Owners);

internal sealed record TurnInlayCurrentTranscriptProjection(
    IReadOnlyList<TurnInlayMessage> Rows,
    TurnInlayMessageRenderOptions Options,
    string? SuppressEmptyMessageId,
    int StreamingIndex,
    TurnInlayTranscriptNode? StreamingNode);

// Immutable owner-bound text data, held by one preparation batch, not a cache of
// mutable adapters. Binding and selection-island grouping are pure worker work.
internal sealed record TurnInlayPreparedMarkdownData(TurnInlayMarkdownParseResult Parsed,
    IReadOnlyList<TurnInlayTextBlockViewItem> Blocks, IReadOnlyList<TurnInlayTextBlockViewItem> Rendered);

// Background-only pure transforms. Runtime facts and local demand are captured before
// entry; this owner never consults a live session, binding, dispatcher or visual tree.
internal static class TurnInlayTranscriptPreparation
{
    // Both lanes need current topology and the live row. This is request-owned
    // data only; neither lane waits for the other's details, parsing or commit.
    internal static TurnInlayCurrentTranscriptProjection ProjectCurrent(TurnInlayTranscriptInput input,
        IReadOnlyList<TurnInlaySessionBoundTask> tasks, TurnInlayFeatureToggles toggles, bool diagnostics,
        Func<TurnInlayMessage, TurnInlayMessageRenderOptions, bool, bool, TurnInlayPreparedMessageDescription> describe)
    {
        var current = TurnInlayTranscriptProjection.ProjectTranscriptBaseline(input);
        var finals = TurnInlayTranscriptProjection.GetFinalOutputMessageIds(input);
        var options = TurnInlayMessageRenderOptions.Create(input.Capabilities, toggles, diagnostics, finals) with
        {
            ReplacementContext = TurnInlayTranscriptToolReplacementContext.Create(input, current,
                toggles.ShowTaskProgress && input.Capabilities.SupportsTaskProgress, tasks),
        };
        var suppress = AgentSessionViewViewModel.ResolveLiveEmptyAssistantNoticeSuppressionMessageId(current, input.State);
        var streamingIndex = AgentSessionViewViewModel.ResolveLiveTranscriptMessageIndex(current, input.State, options);
        TurnInlayTranscriptNode? streaming = null;
        if (streamingIndex >= 0)
        {
            var row = current[streamingIndex];
            var suppressEmpty = row.Id == suppress;
            streaming = new(describe(row, options, suppressEmpty, true), options, suppressEmpty, true, false, false, []);
        }
        return new(current, options, suppress, streamingIndex, streaming);
    }

    internal static TurnInlayTranscriptProjectionData ProjectSettled(TurnInlayTranscriptInput input,
        TurnInlayCurrentTranscriptProjection current, TurnInlayTranscriptDemand demand, IReadOnlyList<TurnInlaySessionBoundTask> tasks,
        Func<TurnInlayMessage, TurnInlayMessageRenderOptions, bool, bool, TurnInlayPreparedMessageDescription> describe)
    {
        var selectedProjection = input.Baseline is not null ? TurnInlayTranscriptProjection.ProjectSelectedTranscriptRows(input.SelectedRegion) : [];
        IReadOnlyList<TurnInlayMessage> selected = [];
        if (input.Baseline is { } baseline && input.SelectedRegion.Status == TurnInlayCompactionRegionBodyStatus.Complete)
        {
            // Reuse the raw projection for owner reconciliation; the rendered
            // body omits its current-summary duplicate and historical Retry.
            var currentSummaryIds = baseline.CurrentRows.Where(row => row.Message.Metadata.IsSummaryMessage)
                .Select(row => row.Message.Id).ToHashSet(StringComparer.Ordinal);
            selected = selectedProjection.Where(message => !message.Metadata.IsSummaryMessage || !currentSummaryIds.Contains(message.Id))
                .Select(message => message with { AvailableActions = message.AvailableActions & ~TurnInlayMessageActionAvailability.Retry }).ToArray();
        }
        var options = current.Options;
        var historicalOptions = options with
        {
            // A current and historical presentation of the same canonical tool is
            // not a duplicate tool owner. Historical todos never borrow live state.
            ReplacementContext = TurnInlayTranscriptToolReplacementContext.Create(input, selected, false, tasks),
        };
        var nodes = current.Rows.Select((message, index) => index == current.StreamingIndex
            ? current.StreamingNode!
            : Node(message, options, historical: false)).ToArray();
        return new(current.Rows, nodes,
            TurnInlayTranscriptProjection.GetProjectionPresentationOwnerIds(input, current.Rows, selectedProjection));

        TurnInlayTranscriptNode Node(TurnInlayMessage source, TurnInlayMessageRenderOptions rowOptions, bool historical)
        {
            var expanded = false;
            var selectedBody = false;
            IReadOnlyList<TurnInlayMessage> children = [];
            if (source.Parts.FirstOrDefault() is TurnInlayWorkingSpanMessagePart working)
            {
                var key = TurnInlayTranscriptProjectionKeys.CreateWorkingExpansionKey(source.Id);
                expanded = demand.Expansion.GetValueOrDefault(key)
                    || demand.SelectedMessageId is { } focused
                    && working.Messages.SelectMany(TurnInlayTranscriptProjection.EnumerateProjectedSourceIds).Contains(focused);
                if (expanded) children = working.Messages;
            }
            else if (source.Parts.FirstOrDefault() is TurnInlayCompactionSummaryMessagePart summary)
            {
                expanded = rowOptions.ShowCompactionRecall && summary.Descriptor?.MarkerId == demand.SelectedMarkerId;
                selectedBody = expanded && summary.Descriptor == input.SelectedRegion.Descriptor;
                if (selectedBody && input.SelectedRegion.Status == TurnInlayCompactionRegionBodyStatus.Complete) children = selected;
            }
            var isStreaming = !historical && source.Id == current.StreamingNode?.Description.Source.Id;
            var suppressEmpty = source.Id == current.SuppressEmptyMessageId || historical && source.Metadata.IsSummaryMessage;
            var description = describe(source, rowOptions, suppressEmpty, isStreaming);
            return new(description, rowOptions, suppressEmpty, isStreaming, expanded, selectedBody,
                children.Select(child => Node(child, selectedBody ? historicalOptions : rowOptions, historical || selectedBody)).ToArray());
        }
    }

    internal static IEnumerable<TurnInlayTranscriptNode> EnumerateNodes(IEnumerable<TurnInlayTranscriptNode> nodes)
    {
        foreach (var node in nodes)
        {
            yield return node;
            foreach (var child in EnumerateNodes(node.Children)) yield return child;
        }
    }

    internal static IReadOnlyDictionary<string, TurnInlayMessage> SourceInventory(TurnInlayTranscriptInput input)
    {
        var sources = new Dictionary<string, TurnInlayMessage>(StringComparer.Ordinal);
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
