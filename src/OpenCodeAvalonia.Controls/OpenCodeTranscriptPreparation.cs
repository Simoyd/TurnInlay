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
    OpenCodeTranscriptInput Input,
    OpenCodeTranscriptDemand Demand,
    IReadOnlyList<OpenCodeMessage> Current,
    IReadOnlyList<OpenCodeTranscriptNode> Nodes,
    IReadOnlyList<OpenCodeSessionBoundTask> Tasks,
    IReadOnlySet<string> Owners,
    IReadOnlyDictionary<string, OpenCodeMessage> Sources);

// Immutable owner-bound text data, held by one preparation batch, not a cache of
// mutable adapters. Binding and selection-island grouping are pure worker work.
internal sealed record OpenCodePreparedMarkdownData(OpenCodeMarkdownParseResult Parsed,
    IReadOnlyList<OpenCodeTextBlockViewItem> Blocks, IReadOnlyList<OpenCodeTextBlockViewItem> Rendered);

// Background-only pure transforms. Runtime facts and local demand are captured before
// entry; this owner never consults a live session, binding, dispatcher or visual tree.
internal static class OpenCodeTranscriptPreparation
{
    internal static OpenCodeTranscriptProjectionData Project(OpenCodeTranscriptInput input,
        OpenCodeTranscriptDemand demand, OpenCodeFeatureToggles toggles, bool diagnostics,
        Func<OpenCodeMessage, OpenCodeMessageRenderOptions, bool, bool, OpenCodePreparedMessageDescription> describe)
    {
        var current = OpenCodeTranscriptProjection.ProjectTranscriptBaseline(input);
        var selected = ProjectSelected(input);
        var tasks = OpenCodeControl.NormalizeSessionBoundTasks(OpenCodeControl.ProjectSessionBoundTasks(input));
        var finals = OpenCodeTranscriptProjection.GetFinalOutputMessageIds(input);
        var options = OpenCodeMessageRenderOptions.Create(input.Capabilities, toggles, diagnostics, finals) with
        {
            ReplacementContext = OpenCodeTranscriptToolReplacementContext.Create(input, current,
                toggles.ShowTaskProgress && input.Capabilities.SupportsTaskProgress, tasks),
        };
        var historicalOptions = options with
        {
            // A current and historical presentation of the same canonical tool is
            // not a duplicate tool owner. Historical todos never borrow live state.
            ReplacementContext = OpenCodeTranscriptToolReplacementContext.Create(input, selected, false, tasks),
        };
        var suppress = OpenCodeControlViewModel.ResolveLiveEmptyAssistantNoticeSuppressionMessageId(current, input.State);
        var streaming = OpenCodeControlViewModel.ResolveLiveTranscriptMessageId(current, input.State, options);
        var nodes = current.Select(message => Node(message, options, historical: false)).ToArray();
        return new(input, demand, current, nodes, tasks,
            OpenCodeTranscriptProjection.GetProjectionPresentationOwnerIds(input, current), SourceInventory(input));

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
            var isStreaming = !historical && source.Id == streaming;
            var suppressEmpty = source.Id == suppress || historical && source.Metadata.IsSummaryMessage;
            var description = describe(source, rowOptions, suppressEmpty, isStreaming);
            return new(description, rowOptions, suppressEmpty, isStreaming, expanded, selectedBody,
                children.Select(child => Node(child, selectedBody ? historicalOptions : rowOptions, historical || selectedBody)).ToArray());
        }
    }

    private static IReadOnlyList<OpenCodeMessage> ProjectSelected(OpenCodeTranscriptInput input)
    {
        if (input.Baseline is not { } baseline || input.SelectedRegion.Status != OpenCodeCompactionRegionBodyStatus.Complete) return [];
        var selected = input.SelectedRegion;
        var rows = selected.PrecedingSummaryRow is { } predecessor ? new[] { predecessor }.Concat(selected.Rows).ToArray() : selected.Rows;
        var currentSummaryIds = baseline.CurrentRows.Where(row => row.Message.Metadata.IsSummaryMessage)
            .Select(row => row.Message.Id).ToHashSet(StringComparer.Ordinal);
        return OpenCodeTranscriptProjection.ProjectSemanticTranscriptRows(rows)
            .Where(message => !message.Metadata.IsSummaryMessage || !currentSummaryIds.Contains(message.Id))
            .Select(message => message with { AvailableActions = message.AvailableActions & ~OpenCodeMessageActionAvailability.Retry }).ToArray();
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
        return input.Messages.Concat(input.Baseline?.CurrentRows.Select(row => row.Message) ?? [])
            .Concat(input.SelectedRegion.Rows.Select(row => row.Message))
            .Concat(input.SelectedRegion.PrecedingSummaryRow is { } preceding ? [preceding.Message] : [])
            .Where(message => !input.RetiredOwnerIds.Contains(message.Id))
            .GroupBy(message => message.Id, StringComparer.Ordinal).ToDictionary(group => group.Key, group => group.Last(), StringComparer.Ordinal);
    }
}
