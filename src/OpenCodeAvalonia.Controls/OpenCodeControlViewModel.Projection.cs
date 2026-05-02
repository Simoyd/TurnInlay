using OpenCodeAvalonia.Core;

namespace OpenCodeAvalonia.Controls;

internal sealed partial class OpenCodeControlViewModel
{
    private sealed record TranscriptProjectionItem(
        OpenCodeTranscriptWorkBoundary Boundary,
        string AnchorMessageId,
        IReadOnlyList<string> HiddenMessageIds);

    private sealed record CompactionProjectionContext(
        string AnchorMessageId,
        bool HasFollowingCompaction,
        OpenCodeMessage? SummaryMessage,
        CompactionPromptProjection? PromptProjection,
        OpenCodeMessage? CarriedSummaryMessage,
        CompactionPromptProjection? CarriedPromptProjection);

    private sealed record CompactionPromptProjection(
        OpenCodeMessage Message,
        IReadOnlySet<string> RepresentedMessageIds);

    private static string GetBoundaryProjectionId(OpenCodeTranscriptWorkBoundary boundary)
    {
        return string.Join(
            ':',
            boundary.WorkId,
            boundary.StartMessageId,
            string.IsNullOrWhiteSpace(boundary.FinalOutputMessageId) ? OpenCodeTranscriptProjectionKeys.PendingFinalOutputId : boundary.FinalOutputMessageId);
    }

    private static string GetCompactionProjectionId(
        OpenCodeTranscriptWorkBoundary boundary,
        OpenCodeTranscriptCompactionCollapse compaction)
    {
        return string.Join(':', boundary.WorkId, compaction.CompactionMessageId, compaction.SummaryMessageId);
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
        DateTimeOffset promptCreatedAt)
    {
        return new OpenCodeMessage(
            OpenCodeTranscriptProjectionKeys.CreateCompactionSummaryMessageId(workId),
            OpenCodeMessageRole.Assistant,
            promptCreatedAt.AddTicks(2),
            [new OpenCodeCompactionSummaryMessagePart(compaction.SummaryPreview, compaction.FullSummary, compaction.RecallMarkerId, compaction.RecallTailStartMessageId, compaction.CompactionMessageId, compactedMessages.ToArray())],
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
