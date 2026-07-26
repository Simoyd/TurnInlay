using System.Collections.ObjectModel;
using OpenCodeAvalonia.Core;

namespace OpenCodeAvalonia.Runtime;

internal static class OpenCodeTranscriptSemanticClassifier
{
    public static IReadOnlyList<OpenCodeTranscriptSemanticRow> Classify(
        IReadOnlyList<OpenCodeMessage> messages,
        IReadOnlyDictionary<string, List<string>> partIdsByMessageId,
        string? ownerMarkerId,
        string? topLevelSummaryMessageId,
        string? revertMessageId,
        string? revertPartId,
        IReadOnlySet<string>? knownExistingMessageIds = null,
        bool missingRevertBoundaryHidesAll = true,
        bool requireTopLevelSummary = false,
        bool admitLiveCompaction = false)
    {
        var visible = ApplyRevertRows(
            messages,
            partIdsByMessageId,
            revertMessageId,
            revertPartId,
            missingRevertBoundaryHidesAll).ToArray();
        var visibleMessageIds = visible
            .Select(static item => item.Message.Id)
            .ToHashSet(StringComparer.Ordinal);
        var liveCompactionMarkerIds = admitLiveCompaction
            ? visible
                .Where(static item => item.Message.Parts.OfType<OpenCodeCompactionMessagePart>().Any())
                .Select(static item => item.Message.Id)
                .ToHashSet(StringComparer.Ordinal)
            : new HashSet<string>(StringComparer.Ordinal);
        if (topLevelSummaryMessageId is { Length: > 0 } requestedSummaryId && requireTopLevelSummary)
        {
            var requested = visible
                .Where(item => string.Equals(item.Message.Id, requestedSummaryId, StringComparison.Ordinal))
                .Select(static item => item.Message)
                .ToArray();
            if (requested.Length != 1 || !IsValidTerminalSummary(requested[0], ownerMarkerId))
            {
                throw new InvalidDataException($"Transcript summary row {requestedSummaryId} does not match its completed compaction descriptor.");
            }
        }
        var existingMessageIds = knownExistingMessageIds is null
            ? visibleMessageIds
            : visibleMessageIds.Concat(knownExistingMessageIds).ToHashSet(StringComparer.Ordinal);
        var replaySourceIds = visible
            .SelectMany(static item => item.Message.Parts.OfType<OpenCodeTextMessagePart>())
            .Where(static part => part.IsCompactionReplay && !string.IsNullOrWhiteSpace(part.CompactionReplaySourceMessageId))
            .Select(static part => part.CompactionReplaySourceMessageId!)
            .Where(existingMessageIds.Contains)
            .ToHashSet(StringComparer.Ordinal);
        var semanticOwnerByProtocolMessageId = new Dictionary<string, string>(StringComparer.Ordinal);
        var replayParentsWithoutCanonicalSource = new HashSet<string>(StringComparer.Ordinal);
        foreach (var item in visible)
        {
            var textParts = item.Message.Parts.OfType<OpenCodeTextMessagePart>().ToArray();
            var replaySourceCandidates = textParts
                .Where(static part => part.IsCompactionReplay)
                .Select(static part => part.CompactionReplaySourceMessageId)
                .Where(static source => !string.IsNullOrWhiteSpace(source))
                .Distinct(StringComparer.Ordinal)
                .ToArray();
            if (replaySourceCandidates.Length == 1)
            {
                if (existingMessageIds.Contains(replaySourceCandidates[0]!))
                {
                    semanticOwnerByProtocolMessageId[item.Message.Id] = replaySourceCandidates[0]!;
                }
                else
                {
                    replayParentsWithoutCanonicalSource.Add(item.Message.Id);
                }
                continue;
            }

            var continuationOwners = textParts
                .Where(static part => part.IsCompactionContinue)
                .Select(static part => part.CompactionOwnerMarkerId)
                .Where(static owner => !string.IsNullOrWhiteSpace(owner))
                .Distinct(StringComparer.Ordinal)
                .ToArray();
            if (continuationOwners.Length == 1)
            {
                semanticOwnerByProtocolMessageId[item.Message.Id] = continuationOwners[0]!;
            }
        }
        var lastAssistantByOwner = visible
            .Where(static item => item.Message.Role == OpenCodeMessageRole.Assistant)
            .Select(static item => item.Message)
            .Where(message => !replayParentsWithoutCanonicalSource.Contains(message.Metadata.ParentMessageId ?? string.Empty))
            .GroupBy(
                message => semanticOwnerByProtocolMessageId.GetValueOrDefault(
                    message.Metadata.ParentMessageId ?? string.Empty,
                    message.Metadata.ParentMessageId ?? string.Empty),
                StringComparer.Ordinal)
            .ToDictionary(static group => group.Key, static group => group.Last().Id, StringComparer.Ordinal);
        var rows = new List<OpenCodeTranscriptSemanticRow>();
        var replaySources = new HashSet<string>(StringComparer.Ordinal);
        foreach (var source in visible)
        {
            var message = source.Message;
            var hasCompactionMarker = message.Parts.OfType<OpenCodeCompactionMessagePart>().Any();
            var isLiveCompactionMarker = admitLiveCompaction
                && liveCompactionMarkerIds.Contains(message.Id);
            var isTopLevelSummary = string.Equals(message.Id, topLevelSummaryMessageId, StringComparison.Ordinal)
                && IsValidTerminalSummary(message, ownerMarkerId);
            var isLiveCompactionSummary = admitLiveCompaction
                && message.Role == OpenCodeMessageRole.Assistant
                && message.Metadata.IsSummaryMessage
                && message.Metadata.ParentMessageId is { Length: > 0 } parentMessageId
                && liveCompactionMarkerIds.Contains(parentMessageId);
            if (!isLiveCompactionMarker
                && !isTopLevelSummary
                && !isLiveCompactionSummary
                && message.Metadata.IsSummaryMessage)
            {
                continue;
            }
            else if (!isLiveCompactionMarker && hasCompactionMarker)
            {
                continue;
            }

            var textParts = message.Parts.OfType<OpenCodeTextMessagePart>().ToArray();
            var replayParts = textParts.Where(static part => part.IsCompactionReplay).ToArray();
            var continuationParts = textParts.Where(static part => part.IsCompactionContinue).ToArray();
            if (replayParts.Length > 0 && continuationParts.Length > 0)
            {
                throw new InvalidDataException($"Transcript protocol row {message.Id} has contradictory replay and continuation roles.");
            }

            if (replayParts.Length > 0)
            {
                var owners = replayParts
                    .Select(static part => part.CompactionOwnerMarkerId)
                    .Distinct(StringComparer.Ordinal)
                    .ToArray();
                var sources = replayParts
                    .Select(static part => part.CompactionReplaySourceMessageId)
                    .Distinct(StringComparer.Ordinal)
                    .ToArray();
                if (owners.Length != 1
                    || string.IsNullOrWhiteSpace(owners[0])
                    || !string.Equals(owners[0], ownerMarkerId, StringComparison.Ordinal)
                    || sources.Length != 1
                    || string.IsNullOrWhiteSpace(sources[0]))
                {
                    throw new InvalidDataException($"Transcript replay row {message.Id} has contradictory ownership metadata.");
                }

                var replaySource = sources[0]!;
                if (!existingMessageIds.Contains(replaySource)
                    || !replaySources.Add(replaySource))
                {
                    continue;
                }

                rows.Add(new OpenCodeTranscriptSemanticRow(
                    replaySource,
                    OpenCodeTranscriptSemanticRowKind.Replay,
                    message)
                {
                    OwnerMarkerId = owners[0],
                    SourceMessageId = replaySource,
                });
                continue;
            }

            if (continuationParts.Length > 0)
            {
                var owners = continuationParts
                    .Select(static part => part.CompactionOwnerMarkerId)
                    .Distinct(StringComparer.Ordinal)
                    .ToArray();
                if (continuationParts.Any(static part => !part.IsSynthetic)
                    || owners.Length != 1
                    || string.IsNullOrWhiteSpace(owners[0])
                    || !string.Equals(owners[0], ownerMarkerId, StringComparison.Ordinal))
                {
                    throw new InvalidDataException($"Transcript continuation row {message.Id} has contradictory ownership metadata.");
                }

                continue;
            }

            if (replaySourceIds.Contains(message.Id))
            {
                continue;
            }

            var physicalParentId = message.Metadata.ParentMessageId ?? string.Empty;
            if (message.Role == OpenCodeMessageRole.Assistant
                && replayParentsWithoutCanonicalSource.Contains(physicalParentId))
            {
                continue;
            }

            var semanticParentId = semanticOwnerByProtocolMessageId.GetValueOrDefault(physicalParentId, physicalParentId);

            var kind = message.Role != OpenCodeMessageRole.Assistant
                ? OpenCodeTranscriptSemanticRowKind.Ordinary
                : IsTerminal(message)
                    ? OpenCodeTranscriptSemanticRowKind.Final
                    : !string.Equals(
                        lastAssistantByOwner[semanticParentId],
                        message.Id,
                        StringComparison.Ordinal)
                        ? OpenCodeTranscriptSemanticRowKind.Working
                        : OpenCodeTranscriptSemanticRowKind.Ordinary;
            rows.Add(new OpenCodeTranscriptSemanticRow(
                message.Id,
                kind,
                message)
            {
                SourceMessageId = string.IsNullOrWhiteSpace(semanticParentId) ? null : semanticParentId,
            });
        }

        return new ReadOnlyCollection<OpenCodeTranscriptSemanticRow>(rows);
    }

    public static OpenCodeTranscriptSemanticRow PrecedingSummary(OpenCodeMessage message) =>
        new(
            message.Id,
            OpenCodeTranscriptSemanticRowKind.PrecedingSummary,
            message);

    internal static bool IsValidTerminalSummary(OpenCodeMessage message, string? ownerMarkerId)
    {
        if (message.Role != OpenCodeMessageRole.Assistant
            || !message.Metadata.IsSummaryMessage
            || string.IsNullOrWhiteSpace(ownerMarkerId)
            || !string.Equals(message.Metadata.ParentMessageId, ownerMarkerId, StringComparison.Ordinal)
            || !IsTerminal(message)
            || message.Parts.OfType<OpenCodeCompactionMessagePart>().Any()
            || message.Parts.OfType<OpenCodeToolMessagePart>()
                .Any(static part => part.Status is OpenCodeToolStatus.Pending or OpenCodeToolStatus.Running))
        {
            return false;
        }

        var finish = message.Metadata.FinishReason?.Trim().Replace('_', '-').ToLowerInvariant();
        if (finish is "error" or "failed" or "interrupted" or "cancelled" or "canceled")
        {
            return false;
        }

        var textParts = message.Parts.OfType<OpenCodeTextMessagePart>().ToArray();
        return textParts.Any(static part => !string.IsNullOrWhiteSpace(part.Text)
                                           && !part.IsSynthetic
                                           && !part.IsCompactionReplay
                                           && !part.IsCompactionContinue)
            && textParts.All(static part => !part.IsCompactionReplay && !part.IsCompactionContinue);
    }

    public static IReadOnlyList<OpenCodeMessage> ApplyVisibility(
        IReadOnlyList<OpenCodeMessage> messages,
        IReadOnlyDictionary<string, List<string>> partIdsByMessageId,
        string? revertMessageId,
        string? revertPartId,
        bool missingRevertBoundaryHidesAll = true) =>
        ApplyRevertRows(messages, partIdsByMessageId, revertMessageId, revertPartId, missingRevertBoundaryHidesAll)
            .Select(static item => item.Message)
            .ToArray();

    private static IEnumerable<(OpenCodeMessage Message, IReadOnlyList<string> PartIds)> ApplyRevertRows(
        IReadOnlyList<OpenCodeMessage> messages,
        IReadOnlyDictionary<string, List<string>> partIdsByMessageId,
        string? revertMessageId,
        string? revertPartId,
        bool missingRevertBoundaryHidesAll)
    {
        if (string.IsNullOrWhiteSpace(revertMessageId))
        {
            foreach (var message in messages)
            {
                yield return (
                    message,
                    partIdsByMessageId.TryGetValue(message.Id, out var partIds)
                        ? partIds
                        : Array.Empty<string>());
            }

            yield break;
        }

        var boundaryIndex = messages.ToList().FindIndex(message => string.Equals(message.Id, revertMessageId, StringComparison.Ordinal));
        if (boundaryIndex < 0)
        {
            if (missingRevertBoundaryHidesAll)
            {
                yield break;
            }

            foreach (var message in messages)
            {
                yield return (
                    message,
                    partIdsByMessageId.TryGetValue(message.Id, out var partIds)
                        ? partIds
                        : Array.Empty<string>());
            }

            yield break;
        }

        for (var index = 0; index < boundaryIndex; index++)
        {
            var message = messages[index];
            yield return (
                message,
                partIdsByMessageId.TryGetValue(message.Id, out var partIds)
                    ? partIds
                    : Array.Empty<string>());
        }

        if (string.IsNullOrWhiteSpace(revertPartId))
        {
            yield break;
        }

        var boundary = messages[boundaryIndex];
        var ids = partIdsByMessageId.TryGetValue(boundary.Id, out var known)
            ? known
            : Enumerable.Range(0, boundary.Parts.Count)
                .Select(static index => index.ToString(System.Globalization.CultureInfo.InvariantCulture))
                .ToList();
        var cutoff = ids.FindIndex(id => string.Equals(id, revertPartId, StringComparison.Ordinal));
        if (cutoff >= 0)
        {
            yield return (
                boundary with
                {
                    Parts = new ReadOnlyCollection<OpenCodeMessagePart>(boundary.Parts.Take(cutoff).ToList()),
                },
                ids.Take(cutoff).ToArray());
        }
    }

    private static bool IsTerminal(OpenCodeMessage message)
    {
        if (string.IsNullOrWhiteSpace(message.Metadata.FinishReason))
        {
            return false;
        }

        var finishReason = message.Metadata.FinishReason.Trim().Replace('_', '-').ToLowerInvariant();
        return finishReason is not "tool-calls" and not "tool-call" and not "unknown"
            && !message.Parts.OfType<OpenCodeToolMessagePart>()
                .Any(static part => part.Status is OpenCodeToolStatus.Pending or OpenCodeToolStatus.Running);
    }
}
