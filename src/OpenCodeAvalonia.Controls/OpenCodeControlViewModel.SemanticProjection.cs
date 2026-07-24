using OpenCodeAvalonia.Core;

namespace OpenCodeAvalonia.Controls;

internal sealed partial class OpenCodeControlViewModel
{
    private static IReadOnlySet<string> GetFinalOutputMessageIds(IOpenCodeSession session)
    {
        if (session is not IOpenCodeTranscriptHistorySession history)
        {
            return new HashSet<string>(StringComparer.Ordinal);
        }

        return history.TranscriptBaseline.CurrentRows
            .Where(static row => row.Kind == OpenCodeTranscriptSemanticRowKind.Final)
            .Select(static row => row.Message.Id)
            .Concat(session.Messages
                .Where(static message => OpenCodeMessageRenderState.IsAcceptedTerminalFinish(message.Metadata.FinishReason))
                .Select(static message => message.Id))
            .ToHashSet(StringComparer.Ordinal);
    }

    private static IReadOnlyList<OpenCodeMessage> ProjectTranscriptBaseline(
        IOpenCodeSession session,
        IReadOnlyList<OpenCodeMessage> source)
    {
        if (session is not IOpenCodeTranscriptHistorySession historySession)
        {
            return source;
        }

        var representedMessageIds = historySession.TranscriptBaseline.CurrentRows
            .Select(static row => row.Message.Id)
            .ToHashSet(StringComparer.Ordinal);
        return historySession.TranscriptBaseline.Regions
            .Select((descriptor, ordinal) => CreateCompactionRegionMessage(descriptor, ordinal))
            .Concat(ProjectSemanticTranscriptRows(historySession.TranscriptBaseline.CurrentRows))
            .Concat(source.Where(message => !representedMessageIds.Contains(message.Id) && IsRuntimePresentationSupplement(message)))
            .ToArray();
    }

    private static bool IsRuntimePresentationSupplement(OpenCodeMessage message) =>
        message.Diagnostics.Any(static item => string.Equals(item.Key, "snapshotNotice", StringComparison.Ordinal))
        || message.Parts.OfType<OpenCodeTextMessagePart>().Any(static part =>
            part.Metadata.TryGetValue("source", out var source)
            && source is "opencodeavalonia_runtime_prompt_error" or "opencodeavalonia_runtime_prompt_interrupted");

    internal static IReadOnlyList<OpenCodeMessage> ProjectSemanticTranscriptRows(
        IReadOnlyList<OpenCodeTranscriptSemanticRow> rows)
    {
        var projected = new List<OpenCodeMessage>(rows.Count);
        for (var index = 0; index < rows.Count; index++)
        {
            var row = rows[index];
            if (row.Kind != OpenCodeTranscriptSemanticRowKind.Working)
            {
                projected.Add(row.Message with { Id = row.StableId });
                continue;
            }

            var ownerId = row.SourceMessageId ?? row.StableId;
            var children = new List<OpenCodeMessage> { row.Message };
            while (index + 1 < rows.Count
                   && rows[index + 1] is { Kind: OpenCodeTranscriptSemanticRowKind.Working } next
                   && string.Equals(next.SourceMessageId ?? next.StableId, ownerId, StringComparison.Ordinal))
            {
                children.Add(next.Message);
                index++;
            }

            projected.Add(CreateWorkingMessage(ownerId, children, row.Message.CreatedAt));
        }

        return projected;
    }

    internal static IReadOnlySet<string> GetProjectionPresentationOwnerIds(IOpenCodeSession session)
    {
        var owners = new HashSet<string>(StringComparer.Ordinal);
        if (session is not IOpenCodeTranscriptHistorySession history)
        {
            foreach (var message in session.Messages)
            {
                AddProjectionOwner(owners, message.Id);
            }

            return owners;
        }

        AddProjectionPresentationOwnerIds(owners, history.TranscriptBaseline.CurrentRows);
        AddProjectionPresentationOwnerIds(owners, history.SelectedCompactionRegion.Rows);
        if (history.SelectedCompactionRegion.PrecedingSummaryRow is { } predecessor)
        {
            AddProjectionPresentationOwnerIds(owners, predecessor);
        }

        owners.ExceptWith(history.PhysicallyRetiredTranscriptOwnerIds);
        return owners;
    }

    private static void AddProjectionPresentationOwnerIds(
        ISet<string> owners,
        IEnumerable<OpenCodeTranscriptSemanticRow> rows)
    {
        foreach (var row in rows)
        {
            AddProjectionPresentationOwnerIds(owners, row);
        }
    }

    private static void AddProjectionPresentationOwnerIds(
        ISet<string> owners,
        OpenCodeTranscriptSemanticRow row)
    {
        switch (row.Kind)
        {
            case OpenCodeTranscriptSemanticRowKind.Working:
                AddProjectionOwner(owners, row.SourceMessageId ?? row.StableId);
                AddProjectionOwner(owners, row.Message.Id);
                break;
            case OpenCodeTranscriptSemanticRowKind.Replay:
            case OpenCodeTranscriptSemanticRowKind.Ordinary:
            case OpenCodeTranscriptSemanticRowKind.Final:
            case OpenCodeTranscriptSemanticRowKind.PrecedingSummary:
                AddProjectionOwner(owners, row.StableId);
                break;
        }
    }

    private static void AddProjectionOwner(ISet<string> owners, string? owner)
    {
        if (!string.IsNullOrWhiteSpace(owner))
        {
            owners.Add(owner);
        }
    }

    private static OpenCodeMessage CreateWorkingMessage(
        string ownerId,
        IReadOnlyList<OpenCodeMessage> children,
        DateTimeOffset createdAt) =>
        new(
            OpenCodeTranscriptProjectionKeys.CreateWorkingMessageId(ownerId, OpenCodeTranscriptProjectionKeys.SpanPre),
            OpenCodeMessageRole.Assistant,
            createdAt,
            [new OpenCodeWorkingSpanMessagePart(children)],
            new OpenCodeMessageMetadata(null, null),
            Array.Empty<OpenCodeDiagnosticItem>(),
            OpenCodeMessageActionAvailability.None);

    private static OpenCodeMessage CreateCompactionRegionMessage(
        OpenCodeCompactionRegionDescriptor descriptor,
        int ordinal) =>
        new(
            OpenCodeTranscriptProjectionKeys.CreateCompactionSummaryMessageId(descriptor.MarkerId),
            OpenCodeMessageRole.Assistant,
            DateTimeOffset.UnixEpoch.AddTicks(ordinal),
            [new OpenCodeCompactionSummaryMessagePart(descriptor.SummaryPreview, descriptor)],
            new OpenCodeMessageMetadata(null, null),
            Array.Empty<OpenCodeDiagnosticItem>(),
            OpenCodeMessageActionAvailability.None);

    private static bool IsUserAuthoredPromptMessage(OpenCodeMessage message)
    {
        if (message.Role != OpenCodeMessageRole.User
            || message.Parts.OfType<OpenCodeCompactionMessagePart>().Any())
        {
            return false;
        }

        var textParts = message.Parts.OfType<OpenCodeTextMessagePart>().ToArray();
        return textParts.Any(static part => !string.IsNullOrWhiteSpace(part.Text))
               && textParts.All(static part => !part.IsSynthetic && !part.IsCompactionContinue && !part.IsCompactionReplay);
    }
}
