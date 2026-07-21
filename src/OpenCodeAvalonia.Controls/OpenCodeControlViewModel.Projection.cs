using OpenCodeAvalonia.Core;

namespace OpenCodeAvalonia.Controls;

internal sealed partial class OpenCodeControlViewModel
{
    private const int LegacyTranscriptMessageLimit = 4_096;
    private const int LegacyTranscriptPartLimit = 32_768;
    private const int LegacyTranscriptTextLimit = 8_000_000;

    private sealed record TranscriptProjectionItem(
        OpenCodeTranscriptWorkBoundary Boundary,
        string AnchorMessageId,
        bool HasPreviousCompaction,
        bool HasFollowingCompaction,
        IReadOnlyList<string> HiddenMessageIds,
        OpenCodeCompactionArchiveDescriptor? ArchiveDescriptor,
        string? CarriedArchiveSummaryPreview);

    private sealed record CompactionProjectionContext(
        string AnchorMessageId,
        bool HasPreviousCompaction,
        bool HasFollowingCompaction,
        OpenCodeMessage? SummaryMessage,
        CompactionPromptProjection? PromptProjection,
        OpenCodeMessage? CarriedSummaryMessage,
        CompactionPromptProjection? CarriedPromptProjection);

    private sealed record CompactionPromptProjection(
        OpenCodeMessage Message,
        IReadOnlySet<string> RepresentedMessageIds);

    private static IReadOnlyList<OpenCodeTranscriptWorkBoundary> GetWorkBoundaries(IOpenCodeSession session)
    {
        return session.Capabilities.SupportsAuthoritativeWorkBoundaries
               && session is IOpenCodeTranscriptWorkBoundarySession boundarySession
            ? boundarySession.WorkBoundaries
            : Array.Empty<OpenCodeTranscriptWorkBoundary>();
    }

    private static IReadOnlySet<string> GetCompleteFinalOutputMessageIds(IReadOnlyList<OpenCodeTranscriptWorkBoundary> workBoundaries)
    {
        if (workBoundaries.Count == 0)
        {
            return new HashSet<string>(StringComparer.Ordinal);
        }

        var ids = workBoundaries
            .Where(boundary => boundary.Status == OpenCodeTranscriptWorkBoundaryStatus.Complete)
            .Select(boundary => boundary.FinalOutputMessageId)
            .Where(id => !string.IsNullOrWhiteSpace(id))
            .Select(id => id!)
            .ToHashSet(StringComparer.Ordinal);
        return ids;
    }

    private static IReadOnlyList<OpenCodeMessage> ProjectTranscriptWindow(
        IOpenCodeSession session,
        IReadOnlyList<OpenCodeMessage> source,
        IReadOnlyList<OpenCodeTranscriptWorkBoundary> workBoundaries,
        OpenCodeMessageRenderOptions renderOptions)
    {
        if (session is IOpenCodeTranscriptWindowSession { TranscriptWindow: { } window })
        {
            if (!string.Equals(window.SessionId, session.SessionId, StringComparison.Ordinal))
            {
                return Array.Empty<OpenCodeMessage>();
            }

            var partCount = window.Tail.Sum(static message => message.Parts.Count);
            var markdownBlockEstimate = window.Tail.Sum(static message => message.Parts.Count(static part =>
                part is OpenCodeTextMessagePart or OpenCodeReasoningMessagePart));
            var inlineNodeEstimate = window.Tail.Sum(static message => message.Parts.Sum(static part => part switch
            {
                OpenCodeTextMessagePart text => Math.Max(1L, ((long)text.Text.Length + 63L) / 64L),
                OpenCodeReasoningMessagePart reasoning => Math.Max(1L, ((long)reasoning.Text.Length + 63L) / 64L),
                _ => 1L,
            }));
            if (window.ArchiveDescriptors.Count + window.Tail.Count + partCount > 32_768
                || markdownBlockEstimate > 16_384
                || inlineNodeEstimate > 65_536)
            {
                return CreatePlainTextTailFallback(window.Tail);
            }

            if (window.Status == OpenCodeTranscriptWindowStatus.Stale)
            {
                return ProjectMessagesForWorkBoundaries(
                    window.Tail,
                    workBoundaries.Where(static boundary => boundary.CompactionCollapse is null).ToArray(),
                    renderOptions);
            }

            if (!window.IsArchiveEligible)
            {
                return Array.Empty<OpenCodeMessage>();
            }

            return ProjectMessagesForWorkBoundaries(
                window.Tail,
                workBoundaries,
                renderOptions,
                window.SourceGeneration,
                window.ArchiveDescriptors);
        }

        if (!IsBoundedLegacyTail(source))
        {
            return Array.Empty<OpenCodeMessage>();
        }

        return ProjectMessagesForWorkBoundaries(source, workBoundaries, renderOptions);
    }

    private static IReadOnlyList<OpenCodeMessage> CreatePlainTextTailFallback(IReadOnlyList<OpenCodeMessage> tail)
    {
        return tail.Select(message => message with
        {
            Parts =
            [
                new OpenCodeTextMessagePart(string.Join(
                    Environment.NewLine,
                    message.Parts.Select(static part => part switch
                    {
                        OpenCodeTextMessagePart text => text.Text,
                        OpenCodeReasoningMessagePart reasoning => reasoning.Text,
                        OpenCodeToolMessagePart tool => tool.Summary ?? tool.Title ?? tool.ErrorText ?? tool.ToolName,
                        OpenCodeFileMessagePart file => file.FileName ?? file.Target,
                        OpenCodeChildSessionMessagePart child => child.Reference.DisplayTitle,
                        _ => string.Empty,
                    }).Where(static text => !string.IsNullOrWhiteSpace(text)))),
            ],
            AvailableActions = OpenCodeMessageActionAvailability.Copy,
        }).ToArray();
    }

    private static bool IsBoundedLegacyTail(IReadOnlyList<OpenCodeMessage> source)
    {
        if (source.Count > LegacyTranscriptMessageLimit)
        {
            return false;
        }

        var partCount = 0;
        var textCodeUnits = 0;
        foreach (var message in source)
        {
            partCount = checked(partCount + message.Parts.Count);
            if (partCount > LegacyTranscriptPartLimit
                || message.Parts.Any(part => part is OpenCodeWorkingSpanMessagePart or OpenCodeCompactionSummaryMessagePart))
            {
                return false;
            }

            foreach (var text in message.Parts.OfType<OpenCodeTextMessagePart>())
            {
                textCodeUnits = checked(textCodeUnits + text.Text.Length);
                if (textCodeUnits > LegacyTranscriptTextLimit)
                {
                    return false;
                }
            }
        }

        return true;
    }

    private static IReadOnlyList<OpenCodeMessage> ProjectMessagesForWorkBoundaries(
        IReadOnlyList<OpenCodeMessage> source,
        IReadOnlyList<OpenCodeTranscriptWorkBoundary> workBoundaries,
        OpenCodeMessageRenderOptions renderOptions,
        string? sourceGeneration = null,
        IReadOnlyList<OpenCodeCompactionArchiveDescriptor>? archiveDescriptors = null)
    {
        archiveDescriptors ??= Array.Empty<OpenCodeCompactionArchiveDescriptor>();
        if (source.Count == 0 || workBoundaries.Count == 0)
        {
            return PrependArchiveDescriptors(source, sourceGeneration, archiveDescriptors);
        }

        var sourceIds = source.Select(message => message.Id).ToHashSet(StringComparer.Ordinal);
        var sourceById = source.ToDictionary(message => message.Id, StringComparer.Ordinal);
        var completeBoundaries = workBoundaries
            .Where(boundary => CanProjectWorkBoundary(boundary, sourceById, renderOptions))
            .GroupBy(GetProjectionDeduplicationKey, StringComparer.Ordinal)
            .Select(group => group.First())
            .ToArray();
        if (completeBoundaries.Length == 0)
        {
            return PrependArchiveDescriptors(source, sourceGeneration, archiveDescriptors);
        }

        var boundaryTerminalIds = completeBoundaries
            .SelectMany(boundary => new[] { boundary.StartMessageId, boundary.FinalOutputMessageId })
            .Where(id => !string.IsNullOrWhiteSpace(id))
            .ToHashSet(StringComparer.Ordinal);
        var finalOutputIds = completeBoundaries
            .Select(boundary => boundary.FinalOutputMessageId)
            .Where(id => !string.IsNullOrWhiteSpace(id))
            .ToHashSet(StringComparer.Ordinal);
        var compactionOrdinals = completeBoundaries
            .Where(boundary => boundary.CompactionCollapse is { IsComplete: true })
            .OrderBy(boundary => FindMessageIndex(source, boundary.CompactionCollapse!.CompactionMessageId))
            .Select((boundary, ordinal) => new { ProjectionId = GetCompactionProjectionId(boundary, boundary.CompactionCollapse!), Ordinal = ordinal })
            .ToDictionary(item => item.ProjectionId, item => item.Ordinal, StringComparer.Ordinal);
        var compactionCount = compactionOrdinals.Count;
        var projectionItems = SelectNonOverlappingProjectionItems(completeBoundaries
            .Select(boundary =>
            {
                var hasPreviousCompaction = false;
                var hasFollowingCompaction = false;
                if (boundary.CompactionCollapse is { IsComplete: true } currentCompaction
                    && compactionOrdinals.TryGetValue(GetCompactionProjectionId(boundary, currentCompaction), out var compactionOrdinal))
                {
                    hasPreviousCompaction = compactionOrdinal > 0;
                    hasFollowingCompaction = compactionOrdinal < compactionCount - 1;
                }

                var rawHiddenMessageIds = boundary.CompactionCollapse is { IsComplete: true }
                    ? GetHiddenMessageIds(boundary, source, sourceById, hasPreviousCompaction, hasFollowingCompaction)
                        .Concat([boundary.StartMessageId])
                        .Distinct(StringComparer.Ordinal)
                        .ToArray()
                    : GetHiddenMessageIds(boundary, source, sourceById);
                var anchorMessageId = boundary.CompactionCollapse is { IsComplete: true }
                    ? GetCompactionProjectionAnchorMessageId(boundary)
                    : boundary.StartMessageId;
                var hiddenMessageIds = rawHiddenMessageIds
                    .Where(id => sourceIds.Contains(id)
                        && !IsRuntimeTerminalPromptMessage(sourceById[id])
                        && !string.Equals(id, anchorMessageId, StringComparison.Ordinal)
                        && (!string.Equals(id, boundary.FinalOutputMessageId, StringComparison.Ordinal) || hasFollowingCompaction)
                        && (boundary.CompactionCollapse is { IsComplete: true } || !finalOutputIds.Contains(id))
                        && (boundary.CompactionCollapse is { IsComplete: true } || !boundaryTerminalIds.Contains(id)))
                    .ToArray();

                var archiveDescriptor = boundary.CompactionCollapse is { IsComplete: true } collapse
                    ? FindMatchingArchiveDescriptor(boundary, collapse, archiveDescriptors)
                    : null;
                var carriedArchiveSummaryPreview = FindPreviousArchiveDescriptor(archiveDescriptor, archiveDescriptors)?.SummaryPreview;
                return new TranscriptProjectionItem(boundary, anchorMessageId, hasPreviousCompaction, hasFollowingCompaction, hiddenMessageIds, archiveDescriptor, carriedArchiveSummaryPreview);
            })
            .Where(item => item.HiddenMessageIds.Count > 0), source)
            .ToArray();
        if (projectionItems.Length == 0)
        {
            return PrependArchiveDescriptors(source, sourceGeneration, archiveDescriptors);
        }

        var projectionByAnchor = projectionItems
            .GroupBy(item => item.AnchorMessageId, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.First(), StringComparer.Ordinal);
        var compactionContexts = BuildCompactionProjectionContexts(projectionItems, source, sourceById)
            .ToDictionary(context => context.AnchorMessageId, StringComparer.Ordinal);
        var hiddenMessageIds = projectionItems
            .SelectMany(item => item.HiddenMessageIds)
            .ToHashSet(StringComparer.Ordinal);
        var representedArchiveIds = projectionItems
            .Select(static item => item.ArchiveDescriptor?.ArchiveId)
            .Where(static id => !string.IsNullOrWhiteSpace(id))
            .Select(static id => id!)
            .ToHashSet(StringComparer.Ordinal);
        var projected = new List<OpenCodeMessage>(source.Count + completeBoundaries.Length + archiveDescriptors.Count);
        projected.AddRange(archiveDescriptors
            .Select((descriptor, ordinal) => new { descriptor, ordinal })
            .Where(item => !representedArchiveIds.Contains(item.descriptor.ArchiveId))
            .Select(item => CreateCompactionArchiveMessage(
                sourceGeneration!,
                item.descriptor,
                item.ordinal,
                item.ordinal > 0 ? archiveDescriptors[item.ordinal - 1].SummaryPreview : null)));
        foreach (var message in source)
        {
            if (projectionByAnchor.TryGetValue(message.Id, out var item))
            {
                var boundary = item.Boundary;
                if (boundary.CompactionCollapse is { IsComplete: true } compaction)
                {
                    AddCompactionProjection(
                        projected,
                        boundary,
                        compaction,
                        source,
                        sourceById,
                        message.CreatedAt,
                        compactionContexts[item.AnchorMessageId],
                        sourceGeneration,
                        item.ArchiveDescriptor,
                        item.CarriedArchiveSummaryPreview);
                    continue;
                }

                projected.Add(message);
                var hidden = GetMessagesById(item.HiddenMessageIds, sourceById);
                projected.Add(CreateWorkingSpanMessage(GetBoundaryProjectionId(boundary), OpenCodeTranscriptProjectionKeys.SpanPre, hidden, message.CreatedAt));
                continue;
            }

            if (hiddenMessageIds.Contains(message.Id))
            {
                continue;
            }

            projected.Add(message);
        }

        return projected.ToReadOnly();
    }

    internal static IReadOnlyList<OpenCodeMessage> ProjectArchiveTranscriptMessages(
        IReadOnlyList<OpenCodeMessage> source,
        IReadOnlyList<OpenCodeTranscriptWorkBoundary> workBoundaries,
        OpenCodeMessageRenderOptions renderOptions,
        string? archiveId,
        string? carriedSummaryPreview)
    {
        var projected = ProjectMessagesForWorkBoundaries(source, workBoundaries, renderOptions);
        if (string.IsNullOrWhiteSpace(archiveId) || string.IsNullOrWhiteSpace(carriedSummaryPreview))
        {
            return projected;
        }

        return new[] { CreateArchiveSummaryContinuityMessage(archiveId, carriedSummaryPreview) }
            .Concat(projected)
            .ToArray();
    }

    private static IReadOnlyList<OpenCodeMessage> PrependArchiveDescriptors(
        IReadOnlyList<OpenCodeMessage> source,
        string? sourceGeneration,
        IReadOnlyList<OpenCodeCompactionArchiveDescriptor> archiveDescriptors)
    {
        if (archiveDescriptors.Count == 0 || string.IsNullOrWhiteSpace(sourceGeneration))
        {
            return source;
        }

        return archiveDescriptors
            .Select((descriptor, ordinal) => CreateCompactionArchiveMessage(
                sourceGeneration,
                descriptor,
                ordinal,
                ordinal > 0 ? archiveDescriptors[ordinal - 1].SummaryPreview : null))
            .Concat(source)
            .ToArray();
    }

    private static OpenCodeCompactionArchiveDescriptor? FindPreviousArchiveDescriptor(
        OpenCodeCompactionArchiveDescriptor? descriptor,
        IReadOnlyList<OpenCodeCompactionArchiveDescriptor> archiveDescriptors)
    {
        if (descriptor is null)
        {
            return null;
        }

        for (var index = 1; index < archiveDescriptors.Count; index++)
        {
            if (string.Equals(archiveDescriptors[index].ArchiveId, descriptor.ArchiveId, StringComparison.Ordinal))
            {
                return archiveDescriptors[index - 1];
            }
        }

        return null;
    }

    private static OpenCodeCompactionArchiveDescriptor? FindMatchingArchiveDescriptor(
        OpenCodeTranscriptWorkBoundary boundary,
        OpenCodeTranscriptCompactionCollapse compaction,
        IReadOnlyList<OpenCodeCompactionArchiveDescriptor> archiveDescriptors)
    {
        var markerId = string.IsNullOrWhiteSpace(compaction.RecallMarkerId)
            ? compaction.CompactionMessageId
            : compaction.RecallMarkerId;
        var matches = archiveDescriptors
            .Where(descriptor => string.Equals(descriptor.MarkerId, markerId, StringComparison.Ordinal)
                && (string.IsNullOrWhiteSpace(compaction.RecallTailStartMessageId)
                    || string.Equals(descriptor.TailStartMessageId, compaction.RecallTailStartMessageId, StringComparison.Ordinal)))
            .Take(2)
            .ToArray();
        return matches.Length == 1 ? matches[0] : null;
    }

    private static string DescribeProjectionDecision(
        OpenCodeTranscriptWorkBoundary boundary,
        IReadOnlyDictionary<string, OpenCodeMessage> sourceById,
        IReadOnlySet<string> projectedIds,
        OpenCodeMessageRenderOptions renderOptions)
    {
        if (!sourceById.ContainsKey(boundary.StartMessageId))
        {
            return $"{boundary.WorkId}: rejected missing start {boundary.StartMessageId}";
        }

        var hasValidFinalOutput = boundary.IsComplete
                                  && !string.IsNullOrWhiteSpace(boundary.FinalOutputMessageId)
                                  && sourceById.ContainsKey(boundary.FinalOutputMessageId!);

        if (!hasValidFinalOutput && boundary.CompactionBoundaryMessageIds.Count == 0)
        {
            return $"{boundary.WorkId}: rejected incomplete";
        }

        if (boundary.Status == OpenCodeTranscriptWorkBoundaryStatus.Complete && !hasValidFinalOutput)
        {
            return $"{boundary.WorkId}: rejected missing final {boundary.FinalOutputMessageId}";
        }

        if (boundary.CompactionBoundaryMessageIds.Count == 0 && IsDuplicateImplicitFinalOutput(boundary, sourceById))
        {
            return $"{boundary.WorkId}: rejected duplicate implicit final {boundary.FinalOutputMessageId}";
        }

        if (boundary.CompactionBoundaryMessageIds.Count > 0
            && (!renderOptions.ShowCompactionMarkers
                || boundary.CompactionCollapse is not { IsComplete: true } compaction
                || !HasConsistentCompactionCollapseFacts(boundary, compaction, sourceById, requireFinalOutput: hasValidFinalOutput)))
        {
            return $"{boundary.WorkId}: rejected inconsistent compaction facts";
        }

        var expectedProjectionMessageId = boundary.CompactionCollapse is { IsComplete: true } projectionCompaction
            ? OpenCodeTranscriptProjectionKeys.CreateCompactionSummaryMessageId(GetCompactionProjectionId(boundary, projectionCompaction))
            : OpenCodeTranscriptProjectionKeys.CreateWorkingMessageId(GetBoundaryProjectionId(boundary), OpenCodeTranscriptProjectionKeys.SpanPre);
        var accepted = projectedIds.Contains(expectedProjectionMessageId);
        return accepted
            ? $"{boundary.WorkId}: accepted"
            : $"{boundary.WorkId}: valid but not projected, likely no hidden rows or overlap";
    }

    private static IReadOnlyList<TranscriptProjectionItem> SelectNonOverlappingProjectionItems(
        IEnumerable<TranscriptProjectionItem> projectionItems,
        IReadOnlyList<OpenCodeMessage> source)
    {
        var claimedHiddenIds = new HashSet<string>(StringComparer.Ordinal);
        var selected = new List<TranscriptProjectionItem>();

        var items = projectionItems.ToArray();
        foreach (var item in items
                     .Where(IsCompactionProjectionItem)
                     .OrderBy(item => FindMessageIndex(source, item.AnchorMessageId)))
        {
            selected.Add(item);
            foreach (var hiddenId in item.HiddenMessageIds)
            {
                claimedHiddenIds.Add(hiddenId);
            }
        }

        foreach (var item in items
                     .Where(item => !IsCompactionProjectionItem(item))
                     .OrderBy(item => FindMessageIndex(source, item.AnchorMessageId)))
        {
            if (claimedHiddenIds.Contains(item.AnchorMessageId)
                || item.HiddenMessageIds.Any(claimedHiddenIds.Contains))
            {
                continue;
            }

            selected.Add(item);
            foreach (var hiddenId in item.HiddenMessageIds)
            {
                claimedHiddenIds.Add(hiddenId);
            }
        }

        return selected.ToReadOnly();
    }

    private static string GetProjectionDeduplicationKey(OpenCodeTranscriptWorkBoundary boundary)
    {
        return boundary.CompactionCollapse is { IsComplete: true } compaction
            ? GetCompactionProjectionId(boundary, compaction)
            : boundary.StartMessageId;
    }

    private static bool IsCompactionProjectionItem(TranscriptProjectionItem item)
    {
        return item.Boundary.CompactionCollapse is { IsComplete: true };
    }

    private static IReadOnlyList<CompactionProjectionContext> BuildCompactionProjectionContexts(
        IReadOnlyList<TranscriptProjectionItem> projectionItems,
        IReadOnlyList<OpenCodeMessage> source,
        IReadOnlyDictionary<string, OpenCodeMessage> sourceById)
    {
        var compactionItems = projectionItems
            .Where(IsCompactionProjectionItem)
            .OrderBy(item => FindMessageIndex(source, item.AnchorMessageId))
            .ToArray();
        if (compactionItems.Length == 0)
        {
            return Array.Empty<CompactionProjectionContext>();
        }

        var ownFacts = compactionItems
            .Select(item =>
            {
                var compaction = item.Boundary.CompactionCollapse!;
                var projectionId = GetCompactionProjectionId(item.Boundary, compaction);
                var promptCreatedAt = sourceById.TryGetValue(item.AnchorMessageId, out var anchorMessage)
                    ? anchorMessage.CreatedAt
                    : DateTimeOffset.MinValue;
                sourceById.TryGetValue(compaction.SummaryMessageId, out var summaryMessage);
                return new
                {
                    item,
                    summaryMessage,
                    promptProjection = CreateCompactionArchivePromptProjection(item.Boundary, compaction, source, sourceById, promptCreatedAt, projectionId),
                };
            })
            .ToArray();

        var contexts = new List<CompactionProjectionContext>(ownFacts.Length);
        for (var index = 0; index < ownFacts.Length; index++)
        {
            var previous = index > 0 ? ownFacts[index - 1] : null;
            contexts.Add(new CompactionProjectionContext(
                ownFacts[index].item.AnchorMessageId,
                index > 0,
                index < ownFacts.Length - 1,
                ownFacts[index].summaryMessage,
                ownFacts[index].promptProjection,
                previous?.summaryMessage,
                previous?.promptProjection));
        }

        return contexts.ToReadOnly();
    }

    private static string GetCompactionProjectionAnchorMessageId(OpenCodeTranscriptWorkBoundary boundary)
    {
        return boundary.CompactionCollapse?.CompactionMessageId ?? boundary.StartMessageId;
    }

    private static bool CanProjectWorkBoundary(
        OpenCodeTranscriptWorkBoundary boundary,
        IReadOnlyDictionary<string, OpenCodeMessage> sourceById,
        OpenCodeMessageRenderOptions renderOptions)
    {
        if (!sourceById.ContainsKey(boundary.StartMessageId))
        {
            return false;
        }

        if (boundary.CompactionBoundaryMessageIds.Count > 0)
        {
            var hasValidFinalOutput = boundary.IsComplete
                                      && !string.IsNullOrWhiteSpace(boundary.FinalOutputMessageId)
                                      && sourceById.ContainsKey(boundary.FinalOutputMessageId!);
            return renderOptions.ShowCompactionMarkers
                   && (boundary.Status == OpenCodeTranscriptWorkBoundaryStatus.Incomplete || hasValidFinalOutput)
                   && boundary.CompactionCollapse is { IsComplete: true } compaction
                   && HasConsistentCompactionCollapseFacts(boundary, compaction, sourceById, requireFinalOutput: hasValidFinalOutput);
        }

        if (!boundary.IsComplete
            || string.IsNullOrWhiteSpace(boundary.FinalOutputMessageId)
            || !sourceById.ContainsKey(boundary.FinalOutputMessageId!))
        {
            return false;
        }

        return !IsDuplicateImplicitFinalOutput(boundary, sourceById);
    }

    private static bool IsDuplicateImplicitFinalOutput(
        OpenCodeTranscriptWorkBoundary boundary,
        IReadOnlyDictionary<string, OpenCodeMessage> sourceById)
    {
        if (string.IsNullOrWhiteSpace(boundary.FinalOutputMessageId)
            || !sourceById.TryGetValue(boundary.FinalOutputMessageId!, out var finalMessage)
            || finalMessage.Role != OpenCodeMessageRole.Assistant
            || !string.IsNullOrWhiteSpace(finalMessage.Metadata.FinishReason)
            || finalMessage.Parts.OfType<OpenCodeToolMessagePart>().Any())
        {
            return false;
        }

        var finalText = GetPlainText(finalMessage);
        if (string.IsNullOrWhiteSpace(finalText))
        {
            return false;
        }

        return boundary.IntermediateMessageIds.Any(id =>
            sourceById.TryGetValue(id, out var intermediate)
            && intermediate.Role == OpenCodeMessageRole.Assistant
            && string.Equals(finalText, GetPlainText(intermediate), StringComparison.Ordinal));
    }

    private static bool HasConsistentCompactionCollapseFacts(
        OpenCodeTranscriptWorkBoundary boundary,
        OpenCodeTranscriptCompactionCollapse compaction,
        IReadOnlyDictionary<string, OpenCodeMessage> sourceById,
        bool requireFinalOutput = true)
    {
        var hasFinalOutput = !string.IsNullOrWhiteSpace(boundary.FinalOutputMessageId);
        if (!sourceById.TryGetValue(compaction.CompactionMessageId, out var compactionMessage)
            || !sourceById.TryGetValue(compaction.SummaryMessageId, out var summaryMessage)
            || (requireFinalOutput && (!hasFinalOutput || !sourceById.ContainsKey(boundary.FinalOutputMessageId!)))
            || !boundary.CompactionBoundaryMessageIds.Contains(compaction.CompactionMessageId, StringComparer.Ordinal))
        {
            return false;
        }

        var compactionParts = compactionMessage.Parts.OfType<OpenCodeCompactionMessagePart>().ToArray();
        if (compactionParts.Length != 1
            || summaryMessage.Role != OpenCodeMessageRole.Assistant
            || !summaryMessage.Metadata.IsSummaryMessage
            || !string.Equals(summaryMessage.Metadata.ParentMessageId, compaction.CompactionMessageId, StringComparison.Ordinal))
        {
            return false;
        }

        var representedIds = compaction.PreCompactionMessageIds
            .Concat([compaction.CompactionMessageId, compaction.SummaryMessageId])
            .Concat(compaction.SyntheticPromptMessageIds)
            .Concat(compaction.ReplayPromptMessageIds)
            .Concat(compaction.PostCompactionMessageIds)
            .ToArray();
        if (representedIds.Any(string.IsNullOrWhiteSpace)
            || representedIds.Distinct(StringComparer.Ordinal).Count() != representedIds.Length
            || representedIds.Any(id => !sourceById.ContainsKey(id))
            || representedIds.Contains(boundary.StartMessageId, StringComparer.Ordinal)
            || (hasFinalOutput && representedIds.Contains(boundary.FinalOutputMessageId!, StringComparer.Ordinal)))
        {
            return false;
        }

        if (requireFinalOutput
            && compaction.SyntheticPromptMessageIds.Count == 0
            && compaction.ReplayPromptMessageIds.Count == 0)
        {
            return false;
        }

        if (requireFinalOutput && compactionParts[0].IsOverflow && compaction.ReplayPromptMessageIds.Count == 0)
        {
            return false;
        }

        return compaction.SyntheticPromptMessageIds.All(id => HasTextPart(id, sourceById, part => part.IsSynthetic && part.IsCompactionContinue))
               && compaction.ReplayPromptMessageIds.All(id => HasTextPart(id, sourceById, part => part.IsCompactionReplay));
    }

    private static bool HasTextPart(
        string messageId,
        IReadOnlyDictionary<string, OpenCodeMessage> sourceById,
        Func<OpenCodeTextMessagePart, bool> predicate)
    {
        return sourceById.TryGetValue(messageId, out var message)
               && message.Parts.OfType<OpenCodeTextMessagePart>().Any(predicate);
    }

    private static IReadOnlyList<string> GetHiddenMessageIds(
        OpenCodeTranscriptWorkBoundary boundary,
        IReadOnlyList<OpenCodeMessage> source,
        IReadOnlyDictionary<string, OpenCodeMessage> sourceById)
    {
        return GetHiddenMessageIds(boundary, source, sourceById, hasPreviousCompaction: false, hasFollowingCompaction: false);
    }

    private static IReadOnlyList<string> GetHiddenMessageIds(
        OpenCodeTranscriptWorkBoundary boundary,
        IReadOnlyList<OpenCodeMessage> source,
        IReadOnlyDictionary<string, OpenCodeMessage> sourceById,
        bool hasPreviousCompaction,
        bool hasFollowingCompaction)
    {
        if (boundary.CompactionCollapse is not { IsComplete: true } compaction)
        {
            return boundary.IntermediateMessageIds;
        }

        var hiddenIds = new List<string>();
        var compactionIndex = FindMessageIndex(source, compaction.CompactionMessageId);
        if (compactionIndex >= 0)
        {
            var startIndex = FindCompactionArchiveStartIndex(boundary, compaction, source, hasPreviousCompaction);
            var stopIndex = FindCompactionArchiveStopExclusiveIndex(boundary, compaction, source, hasFollowingCompaction);
            hiddenIds.AddRange(source
                .Skip(startIndex)
                .Take(Math.Max(0, stopIndex - startIndex))
                .Select(message => message.Id)
                .Where(id => !string.Equals(id, boundary.StartMessageId, StringComparison.Ordinal)));
        }

        hiddenIds.AddRange(compaction.PreCompactionMessageIds);
        hiddenIds.Add(compaction.CompactionMessageId);
        hiddenIds.Add(compaction.SummaryMessageId);
        hiddenIds.AddRange(compaction.SyntheticPromptMessageIds);
        hiddenIds.AddRange(compaction.ReplayPromptMessageIds);
        hiddenIds.AddRange(GetImplicitCompactionPromptMessageIds(boundary, compaction, source, sourceById));
        hiddenIds.AddRange(compaction.PostCompactionMessageIds);
        if (hasFollowingCompaction && !string.IsNullOrWhiteSpace(boundary.FinalOutputMessageId))
        {
            hiddenIds.Add(boundary.FinalOutputMessageId!);
        }

        return hiddenIds
            .Where(id => !string.IsNullOrWhiteSpace(id))
            .Distinct(StringComparer.Ordinal)
            .ToArray();
    }

    private static int FindCompactionArchiveStartIndex(
        OpenCodeTranscriptWorkBoundary boundary,
        OpenCodeTranscriptCompactionCollapse compaction,
        IReadOnlyList<OpenCodeMessage> source,
        bool hasPreviousCompaction)
    {
        var compactionIndex = FindMessageIndex(source, compaction.CompactionMessageId);
        if (compactionIndex < 0 || !hasPreviousCompaction)
        {
            return 0;
        }

        var startIndex = FindMessageIndex(source, boundary.StartMessageId);
        return startIndex >= 0 && startIndex <= compactionIndex ? startIndex : compactionIndex;
    }

    private static int FindCompactionArchiveStopExclusiveIndex(
        OpenCodeTranscriptWorkBoundary boundary,
        OpenCodeTranscriptCompactionCollapse compaction,
        IReadOnlyList<OpenCodeMessage> source,
        bool hasFollowingCompaction)
    {
        var compactionIndex = FindMessageIndex(source, compaction.CompactionMessageId);
        if (compactionIndex < 0)
        {
            return 0;
        }

        if (hasFollowingCompaction && !string.IsNullOrWhiteSpace(boundary.FinalOutputMessageId))
        {
            var finalIndex = FindMessageIndex(source, boundary.FinalOutputMessageId!);
            if (finalIndex > compactionIndex)
            {
                return finalIndex + 1;
            }
        }

        return compactionIndex;
    }

    private static IReadOnlyList<string> GetImplicitCompactionPromptMessageIds(
        OpenCodeTranscriptWorkBoundary boundary,
        OpenCodeTranscriptCompactionCollapse compaction,
        IReadOnlyList<OpenCodeMessage> source,
        IReadOnlyDictionary<string, OpenCodeMessage> sourceById)
    {
        var compactionIndex = FindMessageIndex(source, compaction.CompactionMessageId);
        if (compactionIndex < 0)
        {
            return Array.Empty<string>();
        }

        var finalIndex = string.IsNullOrWhiteSpace(boundary.FinalOutputMessageId)
            ? -1
            : FindMessageIndex(source, boundary.FinalOutputMessageId!);
        var stopIndex = finalIndex > compactionIndex ? finalIndex : source.Count;
        var knownPromptIds = compaction.SyntheticPromptMessageIds
            .Concat(compaction.ReplayPromptMessageIds)
            .ToHashSet(StringComparer.Ordinal);
        sourceById.TryGetValue(boundary.StartMessageId, out var startMessage);
        var canSuppressSameTextReplay = !string.IsNullOrWhiteSpace(boundary.FinalOutputMessageId)
            && sourceById.ContainsKey(boundary.FinalOutputMessageId!)
            && startMessage is not null;
        var originalPromptText = canSuppressSameTextReplay && startMessage is not null ? GetPlainText(startMessage) : string.Empty;
        canSuppressSameTextReplay = canSuppressSameTextReplay && !string.IsNullOrWhiteSpace(originalPromptText);

        var implicitPromptIds = new List<string>();
        for (var index = compactionIndex + 1; index < stopIndex; index++)
        {
            var message = source[index];
            if (knownPromptIds.Contains(message.Id)
                || string.Equals(message.Id, boundary.StartMessageId, StringComparison.Ordinal)
                || message.Role != OpenCodeMessageRole.User)
            {
                continue;
            }

            var textParts = message.Parts.OfType<OpenCodeTextMessagePart>().ToArray();
            if (textParts.Length == 0)
            {
                continue;
            }

            var text = GetPlainText(message);
            if (textParts.Any(part => part.IsCompactionReplay || part.IsCompactionContinue)
                || (canSuppressSameTextReplay && string.Equals(text, originalPromptText, StringComparison.Ordinal)))
            {
                implicitPromptIds.Add(message.Id);
            }
        }

        return implicitPromptIds.ToReadOnly();
    }

    private static string GetPlainText(OpenCodeMessage message)
    {
        return string.Join(
            Environment.NewLine,
            message.Parts.OfType<OpenCodeTextMessagePart>()
                .Select(part => part.Text)
                .Where(static value => !string.IsNullOrWhiteSpace(value)))
            .Trim();
    }

    private static void AddCompactionProjection(
        ICollection<OpenCodeMessage> projected,
        OpenCodeTranscriptWorkBoundary boundary,
        OpenCodeTranscriptCompactionCollapse compaction,
        IReadOnlyList<OpenCodeMessage> source,
        IReadOnlyDictionary<string, OpenCodeMessage> sourceById,
        DateTimeOffset promptCreatedAt,
        CompactionProjectionContext context,
        string? sourceGeneration,
        OpenCodeCompactionArchiveDescriptor? archiveDescriptor,
        string? carriedArchiveSummaryPreview)
    {
        var projectionId = GetCompactionProjectionId(boundary, compaction);
        var carriedMessages = new[] { context.CarriedSummaryMessage, context.CarriedPromptProjection?.Message }
            .Where(message => message is not null)
            .Select(message => message!)
            .ToArray();
        var representedPromptIds = new HashSet<string>(StringComparer.Ordinal);
        if (context.CarriedPromptProjection is not null)
        {
            representedPromptIds.UnionWith(context.CarriedPromptProjection.RepresentedMessageIds);
        }

        if (context.PromptProjection is not null)
        {
            representedPromptIds.UnionWith(context.PromptProjection.RepresentedMessageIds);
        }

        var compactedMessages = CreateCompactedTranscriptMessages(boundary, compaction, source, sourceById, promptCreatedAt, projectionId, carriedMessages, representedPromptIds, context.HasPreviousCompaction, context.HasFollowingCompaction);
        projected.Add(CreateCompactionSummaryMessage(
            projectionId,
            compaction,
            compactedMessages,
            promptCreatedAt,
            sourceGeneration,
            archiveDescriptor,
            context.CarriedSummaryMessage is null ? carriedArchiveSummaryPreview : null));

        if (!context.HasFollowingCompaction)
        {
            if (context.SummaryMessage is not null)
            {
                projected.Add(context.SummaryMessage);
            }

            if (context.PromptProjection?.Message is not null)
            {
                projected.Add(context.PromptProjection.Message);
            }
        }

        var postCompaction = GetMessagesById(compaction.PostCompactionMessageIds, sourceById)
            .Where(message => !IsRuntimeTerminalPromptMessage(message))
            .ToArray();
        if (!context.HasFollowingCompaction && postCompaction.Length > 0)
        {
            projected.Add(CreateWorkingSpanMessage(projectionId, OpenCodeTranscriptProjectionKeys.SpanPost, postCompaction, promptCreatedAt));
        }
    }

    private static IReadOnlyList<OpenCodeMessage> CreateCompactedTranscriptMessages(
        OpenCodeTranscriptWorkBoundary boundary,
        OpenCodeTranscriptCompactionCollapse compaction,
        IReadOnlyList<OpenCodeMessage> source,
        IReadOnlyDictionary<string, OpenCodeMessage> sourceById,
        DateTimeOffset promptCreatedAt,
        string projectionId,
        IReadOnlyList<OpenCodeMessage> carriedMessages,
        IReadOnlySet<string> representedPromptMessageIds,
        bool hasPreviousCompaction,
        bool hasFollowingCompaction)
    {
        var compactionIndex = FindMessageIndex(source, compaction.CompactionMessageId);
        if (compactionIndex < 0)
        {
            return BuildCompactionArchiveDetailMessages(GetCompactionSystemMessages(compaction, sourceById), carriedMessages, representedPromptMessageIds);
        }

        var preCompactionIds = compaction.PreCompactionMessageIds.ToHashSet(StringComparer.Ordinal);
        var preCompactionMessages = GetMessagesById(compaction.PreCompactionMessageIds, sourceById)
            .Where(message => !IsRuntimeTerminalPromptMessage(message))
            .Where(message => !representedPromptMessageIds.Contains(message.Id))
            .ToArray();
        var startIndex = FindCompactionArchiveStartIndex(boundary, compaction, source, hasPreviousCompaction);
        var stopIndex = FindCompactionArchiveStopExclusiveIndex(boundary, compaction, source, hasFollowingCompaction);
        var compacted = new List<OpenCodeMessage>(Math.Max(0, stopIndex - startIndex) + 1);
        var insertedPreCompactionMessages = false;
        for (var index = startIndex; index < stopIndex; index++)
        {
            var message = source[index];
            if (preCompactionIds.Contains(message.Id)
                || representedPromptMessageIds.Contains(message.Id)
                || IsRawCompactionProjectionSystemMessage(message))
            {
                continue;
            }

            compacted.Add(message);
            if (string.Equals(message.Id, boundary.StartMessageId, StringComparison.Ordinal) && preCompactionMessages.Length > 0)
            {
                compacted.Add(CreateWorkingSpanMessage(projectionId, OpenCodeTranscriptProjectionKeys.SpanPre, preCompactionMessages, promptCreatedAt));
                insertedPreCompactionMessages = true;
            }
        }

        if (!insertedPreCompactionMessages && preCompactionMessages.Length > 0)
        {
            compacted.Add(CreateWorkingSpanMessage(projectionId, OpenCodeTranscriptProjectionKeys.SpanPre, preCompactionMessages, promptCreatedAt));
        }

        return compacted.Count == 0
            ? BuildCompactionArchiveDetailMessages(GetCompactionSystemMessages(compaction, sourceById), carriedMessages, representedPromptMessageIds)
            : BuildCompactionArchiveDetailMessages(compacted, carriedMessages, representedPromptMessageIds);
    }

    private static IReadOnlyList<OpenCodeMessage> BuildCompactionArchiveDetailMessages(
        IReadOnlyList<OpenCodeMessage> archivedMessages,
        IReadOnlyList<OpenCodeMessage> carriedMessages,
        IReadOnlySet<string> representedPromptMessageIds)
    {
        var messages = new List<OpenCodeMessage>(carriedMessages.Count + archivedMessages.Count);
        foreach (var message in carriedMessages)
        {
            if (!messages.Any(existing => string.Equals(existing.Id, message.Id, StringComparison.Ordinal)))
            {
                messages.Add(message);
            }
        }

        foreach (var message in archivedMessages)
        {
            if (!representedPromptMessageIds.Contains(message.Id)
                && !messages.Any(existing => string.Equals(existing.Id, message.Id, StringComparison.Ordinal)))
            {
                messages.Add(message);
            }
        }

        return messages.ToReadOnly();
    }

    private static bool IsRawCompactionProjectionSystemMessage(OpenCodeMessage message)
    {
        return message.Metadata.IsSummaryMessage
               || message.Parts.OfType<OpenCodeCompactionMessagePart>().Any()
               || message.Parts.OfType<OpenCodeTextMessagePart>().Any(part => part.IsCompactionContinue || part.IsCompactionReplay);
    }

    private static IReadOnlyList<OpenCodeMessage> GetCompactionSystemMessages(
        OpenCodeTranscriptCompactionCollapse compaction,
        IReadOnlyDictionary<string, OpenCodeMessage> sourceById)
    {
        return GetMessagesById(
            new[] { compaction.CompactionMessageId, compaction.SummaryMessageId }
                .Concat(compaction.SyntheticPromptMessageIds)
                .Concat(compaction.ReplayPromptMessageIds),
            sourceById);
    }

    private static int FindMessageIndex(IReadOnlyList<OpenCodeMessage> source, string messageId)
    {
        for (var index = 0; index < source.Count; index++)
        {
            if (string.Equals(source[index].Id, messageId, StringComparison.Ordinal))
            {
                return index;
            }
        }

        return -1;
    }

    private static IReadOnlyList<OpenCodeMessage> GetMessagesById(IEnumerable<string> ids, IReadOnlyDictionary<string, OpenCodeMessage> sourceById)
    {
        return ids
            .Select(id => sourceById.TryGetValue(id, out var message) ? message : null)
            .Where(message => message is not null)
            .Select(message => message!)
            .ToArray();
    }

    private static string GetBoundaryProjectionId(OpenCodeTranscriptWorkBoundary boundary)
    {
        return OpenCodeTranscriptProjectionKeys.CreateBoundaryProjectionId(
            boundary.WorkId,
            boundary.StartMessageId,
            string.IsNullOrWhiteSpace(boundary.FinalOutputMessageId)
                ? OpenCodeTranscriptProjectionKeys.PendingFinalOutputId
                : boundary.FinalOutputMessageId);
    }

    private static string GetCompactionProjectionId(
        OpenCodeTranscriptWorkBoundary boundary,
        OpenCodeTranscriptCompactionCollapse compaction)
    {
        return OpenCodeTranscriptProjectionKeys.CreateCompactionProjectionId(
            boundary.WorkId,
            compaction.CompactionMessageId,
            compaction.SummaryMessageId);
    }

    private static bool ShouldShowFallbackPromptAfterCompaction(
        OpenCodeTranscriptWorkBoundary boundary,
        IReadOnlyDictionary<string, OpenCodeMessage> sourceById)
    {
        return boundary.IsComplete
               && !string.IsNullOrWhiteSpace(boundary.FinalOutputMessageId)
               && sourceById.ContainsKey(boundary.FinalOutputMessageId!);
    }

    private static CompactionPromptProjection? CreateCompactionArchivePromptProjection(
        OpenCodeTranscriptWorkBoundary boundary,
        OpenCodeTranscriptCompactionCollapse compaction,
        IReadOnlyList<OpenCodeMessage> source,
        IReadOnlyDictionary<string, OpenCodeMessage> sourceById,
        DateTimeOffset promptCreatedAt,
        string projectionId)
    {
        if (FindCompactionReplayPromptMessage(boundary, compaction, source, sourceById) is { } replayPrompt)
        {
            var message = TryCreateOriginalPromptMessage(projectionId, replayPrompt, promptCreatedAt, isDisplayOnlyFallback: false);
            return message is null
                ? null
                : new CompactionPromptProjection(message, GetRepresentedReplayPromptMessageIds(replayPrompt, compaction));
        }

        if (!ShouldShowFallbackPromptAfterCompaction(boundary, sourceById))
        {
            return null;
        }

        var originalPromptSource = FindFallbackOriginalPromptMessage(boundary, compaction, source, sourceById);
        var fallbackMessage = TryCreateOriginalPromptMessage(projectionId, originalPromptSource, promptCreatedAt, isDisplayOnlyFallback: true);
        return fallbackMessage is null || originalPromptSource is null
            ? null
            : new CompactionPromptProjection(fallbackMessage, new HashSet<string>([originalPromptSource.Id], StringComparer.Ordinal));
    }

    private static IReadOnlySet<string> GetRepresentedReplayPromptMessageIds(
        OpenCodeMessage replayPrompt,
        OpenCodeTranscriptCompactionCollapse compaction)
    {
        var represented = new HashSet<string>(StringComparer.Ordinal) { replayPrompt.Id };
        foreach (var id in compaction.ReplayPromptMessageIds)
        {
            represented.Add(id);
        }

        foreach (var sourceId in replayPrompt.Parts.OfType<OpenCodeTextMessagePart>()
                     .Select(part => part.CompactionReplaySourceMessageId)
                     .Where(id => !string.IsNullOrWhiteSpace(id)))
        {
            represented.Add(sourceId!);
        }

        return represented;
    }

    private static OpenCodeMessage? FindFallbackOriginalPromptMessage(
        OpenCodeTranscriptWorkBoundary boundary,
        OpenCodeTranscriptCompactionCollapse compaction,
        IReadOnlyList<OpenCodeMessage> source,
        IReadOnlyDictionary<string, OpenCodeMessage> sourceById)
    {
        if (sourceById.TryGetValue(boundary.StartMessageId, out var startMessage)
            && IsUserAuthoredPromptMessage(startMessage))
        {
            return startMessage;
        }

        var compactionIndex = FindMessageIndex(source, compaction.CompactionMessageId);
        for (var index = compactionIndex - 1; index >= 0; index--)
        {
            var message = source[index];
            if (IsUserAuthoredPromptMessage(message))
            {
                return message;
            }
        }

        return startMessage;
    }

    private static OpenCodeMessage? FindCompactionReplayPromptMessage(
        OpenCodeTranscriptWorkBoundary boundary,
        OpenCodeTranscriptCompactionCollapse compaction,
        IReadOnlyList<OpenCodeMessage> source,
        IReadOnlyDictionary<string, OpenCodeMessage> sourceById)
    {
        var compactionIndex = FindMessageIndex(source, compaction.CompactionMessageId);
        var summaryIndex = FindMessageIndex(source, compaction.SummaryMessageId);
        if (compactionIndex < 0)
        {
            return null;
        }

        var startIndex = summaryIndex > compactionIndex ? summaryIndex + 1 : compactionIndex + 1;
        var finalIndex = string.IsNullOrWhiteSpace(boundary.FinalOutputMessageId)
            ? -1
            : FindMessageIndex(source, boundary.FinalOutputMessageId!);
        var stopIndex = finalIndex > startIndex ? finalIndex : source.Count;
        for (var index = startIndex; index < stopIndex; index++)
        {
            var message = source[index];
            if (message.Role == OpenCodeMessageRole.Assistant)
            {
                stopIndex = index;
                break;
            }
        }

        foreach (var id in compaction.ReplayPromptMessageIds)
        {
            if (sourceById.TryGetValue(id, out var message)
                && IsCompactionReplayPromptMessage(message))
            {
                var index = FindMessageIndex(source, message.Id);
                if (index >= startIndex && index < stopIndex)
                {
                    return message;
                }
            }
        }

        for (var index = startIndex; index < stopIndex; index++)
        {
            var message = source[index];
            if (IsCompactionReplayPromptMessage(message))
            {
                return message;
            }
        }

        return null;
    }

    private static bool IsCompactionReplayPromptMessage(OpenCodeMessage message)
    {
        return message.Role == OpenCodeMessageRole.User
               && message.Parts.OfType<OpenCodeTextMessagePart>().Any(part => part.IsCompactionReplay);
    }

    private static bool IsUserAuthoredPromptMessage(OpenCodeMessage message)
    {
        if (message.Role != OpenCodeMessageRole.User
            || message.Parts.OfType<OpenCodeCompactionMessagePart>().Any())
        {
            return false;
        }

        var textParts = message.Parts.OfType<OpenCodeTextMessagePart>().ToArray();
        return textParts.Any(part => !string.IsNullOrWhiteSpace(part.Text))
               && textParts.All(part => !part.IsSynthetic && !part.IsCompactionContinue && !part.IsCompactionReplay);
    }

    private static bool IsRuntimeTerminalPromptMessage(OpenCodeMessage message)
    {
        return message.Role == OpenCodeMessageRole.Assistant
            && message.Parts.OfType<OpenCodeTextMessagePart>().Any(part =>
                part.Metadata.TryGetValue("source", out var source)
                && (string.Equals(source, "opencodeavalonia_runtime_prompt_error", StringComparison.Ordinal)
                    || string.Equals(source, "opencodeavalonia_runtime_prompt_interrupted", StringComparison.Ordinal)));
    }

    private static OpenCodeMessage CreateWorkingSpanMessage(string workId, string spanId, IReadOnlyList<OpenCodeMessage> hiddenMessages, DateTimeOffset promptCreatedAt)
    {
        return new OpenCodeMessage(
            OpenCodeTranscriptProjectionKeys.CreateWorkingMessageId(workId, spanId),
            OpenCodeMessageRole.Assistant,
            promptCreatedAt.AddTicks(1),
            [new OpenCodeWorkingSpanMessagePart(hiddenMessages.ToArray())],
            new OpenCodeMessageMetadata(null, null),
            Array.Empty<OpenCodeDiagnosticItem>(),
            OpenCodeMessageActionAvailability.None);
    }

    private static OpenCodeMessage CreateCompactionSummaryMessage(
        string workId,
        OpenCodeTranscriptCompactionCollapse compaction,
        IReadOnlyList<OpenCodeMessage> compactedMessages,
        DateTimeOffset promptCreatedAt,
        string? sourceGeneration,
        OpenCodeCompactionArchiveDescriptor? archiveDescriptor,
        string? carriedSummaryPreview)
    {
        return new OpenCodeMessage(
            OpenCodeTranscriptProjectionKeys.CreateCompactionSummaryMessageId(workId),
            OpenCodeMessageRole.Assistant,
            promptCreatedAt.AddTicks(2),
            [new OpenCodeCompactionSummaryMessagePart(compaction.SummaryPreview, sourceGeneration, archiveDescriptor, carriedSummaryPreview)],
            new OpenCodeMessageMetadata(null, null),
            Array.Empty<OpenCodeDiagnosticItem>(),
            OpenCodeMessageActionAvailability.None);
    }

    private static OpenCodeMessage CreateCompactionArchiveMessage(
        string sourceGeneration,
        OpenCodeCompactionArchiveDescriptor descriptor,
        int ordinal,
        string? carriedSummaryPreview)
    {
        return new OpenCodeMessage(
            OpenCodeTranscriptProjectionKeys.CreateCompactionSummaryMessageId(descriptor.ArchiveId),
            OpenCodeMessageRole.Assistant,
            DateTimeOffset.UnixEpoch.AddTicks(ordinal),
            [new OpenCodeCompactionSummaryMessagePart(descriptor.SummaryPreview, sourceGeneration, descriptor, carriedSummaryPreview)],
            new OpenCodeMessageMetadata(null, null),
            Array.Empty<OpenCodeDiagnosticItem>(),
            OpenCodeMessageActionAvailability.None);
    }

    private static OpenCodeMessage CreateArchiveSummaryContinuityMessage(string archiveId, string summaryPreview)
    {
        return new OpenCodeMessage(
            OpenCodeTranscriptProjectionKeys.CreateArchiveSummaryMessageId(archiveId),
            OpenCodeMessageRole.Assistant,
            DateTimeOffset.UnixEpoch,
            [new OpenCodeTextMessagePart(summaryPreview.Trim())],
            new OpenCodeMessageMetadata(null, null),
            Array.Empty<OpenCodeDiagnosticItem>(),
            OpenCodeMessageActionAvailability.None);
    }

    private static OpenCodeMessage? TryCreateOriginalPromptMessage(string workId, OpenCodeMessage? prompt, DateTimeOffset promptCreatedAt, bool isDisplayOnlyFallback)
    {
        if (prompt is null)
        {
            return null;
        }

        var text = string.Join(
            Environment.NewLine,
            prompt.Parts.OfType<OpenCodeTextMessagePart>()
                .Select(part => part.Text)
                .Where(static value => !string.IsNullOrWhiteSpace(value)));
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        var diagnostics = isDisplayOnlyFallback
            ? new[] { new OpenCodeDiagnosticItem(OpenCodeTranscriptProjectionKeys.DisplayOnlyFallbackDiagnosticKey, OpenCodeTranscriptProjectionKeys.DisplayOnlyFallbackDiagnosticValue) }
            : Array.Empty<OpenCodeDiagnosticItem>();

        return new OpenCodeMessage(
            OpenCodeTranscriptProjectionKeys.CreateOriginalPromptMessageId(workId),
            OpenCodeMessageRole.User,
            promptCreatedAt.AddTicks(4),
            [new OpenCodeOriginalPromptMessagePart(prompt.Id, text, isDisplayOnlyFallback)],
            new OpenCodeMessageMetadata(null, null),
            diagnostics,
            OpenCodeMessageActionAvailability.Copy);
    }
}
