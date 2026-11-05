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
                .Where(static message => message.Metadata.Failure is null && OpenCodeMessageRenderState.IsAcceptedTerminalFinish(message.Metadata.FinishReason))
                .Select(static message => message.Id))
            .ToHashSet(StringComparer.Ordinal);
    }

    private static IReadOnlyList<OpenCodeMessage> ProjectTranscriptBaseline(
        IOpenCodeSession session,
        IReadOnlyList<OpenCodeMessage> source)
    {
        if (session is not IOpenCodeTranscriptHistorySession historySession)
        {
            return source.SelectMany(ProjectRetryAttempts).ToArray();
        }

        var representedMessageIds = historySession.TranscriptBaseline.CurrentRows
            .Select(static row => row.Message.Id)
            .ToHashSet(StringComparer.Ordinal);
        return historySession.TranscriptBaseline.Regions
            .Select((descriptor, ordinal) => CreateCompactionRegionMessage(descriptor, ordinal))
            .Concat(ProjectSemanticTranscriptRows(
                historySession.TranscriptBaseline.CurrentRows,
                groupWorkingByPrompt: true))
            .Concat(source.Where(message => !representedMessageIds.Contains(message.Id) && IsRuntimePresentationSupplement(message)))
            .ToArray();
    }

    private static bool IsRuntimePresentationSupplement(OpenCodeMessage message) =>
        message.Diagnostics.Any(static item => string.Equals(item.Key, "snapshotNotice", StringComparison.Ordinal))
        || message.Parts.OfType<OpenCodeTextMessagePart>().Any(static part =>
            part.Metadata.TryGetValue("source", out var source)
            && source is "opencodeavalonia_runtime_prompt_error" or "opencodeavalonia_runtime_prompt_interrupted");

    internal static IReadOnlyList<OpenCodeMessage> ProjectSemanticTranscriptRows(
        IReadOnlyList<OpenCodeTranscriptSemanticRow> rows,
        bool groupWorkingByPrompt = false)
    {
        var projected = new List<OpenCodeMessage>(rows.Count);
        string? promptStableId = null;
        for (var index = 0; index < rows.Count; index++)
        {
            var row = rows[index];
            if (row.Message.Metadata.Notice?.Kind == OpenCodeNativeNoticeKind.InstructionLoad)
            {
                var loads = new List<OpenCodeMessage> { row.Message };
                while (index + 1 < rows.Count && rows[index + 1].Message.Metadata.Notice?.Kind == OpenCodeNativeNoticeKind.InstructionLoad)
                    loads.Add(rows[++index].Message);
                if (loads.Count == 1) projected.Add(row.Message with { Id = row.StableId });
                else
                {
                    var count = loads.SelectMany(load => load.Metadata.Notice!.InstructionSources).Distinct(StringComparer.Ordinal).Count();
                    var group = CreateWorkingMessage(row.StableId, "instructions", loads, row.Message.CreatedAt);
                    projected.Add(group with { Parts = [new OpenCodeWorkingSpanMessagePart(loads) { DisplayText = $"Loaded {count} instruction file{(count == 1 ? "" : "s")}" }] });
                }
                continue;
            }
            if (groupWorkingByPrompt && IsRealPrompt(row))
            {
                promptStableId = row.StableId;
            }

            // A source-owned failure or retry boundary is never hidden in Working.
            if (HasProviderNotice(row.Message) || row.Message.Metadata.BackgroundResult is not null)
            {
                projected.AddRange(ProjectRetryAttempts(row.Message with { Id = row.StableId }));
                if (row.Kind == OpenCodeTranscriptSemanticRowKind.Final) promptStableId = null;
                continue;
            }

            if (row.Kind != OpenCodeTranscriptSemanticRowKind.Working)
            {
                projected.Add(row.Message with { Id = row.StableId });
                if (groupWorkingByPrompt && row.Kind == OpenCodeTranscriptSemanticRowKind.Final)
                {
                    promptStableId = null;
                }

                continue;
            }

            var ownerId = groupWorkingByPrompt
                ? promptStableId
                : row.SourceMessageId ?? row.StableId;
            if (string.IsNullOrWhiteSpace(ownerId)
                || groupWorkingByPrompt
                && !HasVisibleWork(row.Message))
            {
                projected.Add(row.Message with { Id = row.StableId });
                continue;
            }

            var children = new List<OpenCodeMessage> { row.Message };
            while (index + 1 < rows.Count
                   && rows[index + 1] is { Kind: OpenCodeTranscriptSemanticRowKind.Working } next
                   && !HasProviderNotice(next.Message)
                   && next.Message.Metadata.BackgroundResult is null
                   && (groupWorkingByPrompt
                        ? HasVisibleWork(next.Message)
                       : string.Equals(next.SourceMessageId ?? next.StableId, ownerId, StringComparison.Ordinal)))
            {
                children.Add(next.Message);
                index++;
            }

            var spanId = groupWorkingByPrompt
                ? row.StableId
                : OpenCodeTranscriptProjectionKeys.SpanPre;
            projected.Add(CreateWorkingMessage(ownerId, spanId, children, row.Message.CreatedAt));
        }

        return projected;
    }

    private static bool HasProviderNotice(OpenCodeMessage message) =>
        message.Metadata.Failure is not null || message.Parts.OfType<OpenCodeRetryMessagePart>().Any();

    // Presentation predicates belong to the semantic-row consumer, not a wire-protocol projector.
    private static bool IsRealPrompt(OpenCodeTranscriptSemanticRow row) =>
        row.Kind == OpenCodeTranscriptSemanticRowKind.Ordinary
        && row.Message.Role == OpenCodeMessageRole.User
        && !row.Message.HasCompactionMarker
        && (row.Message.Parts.Any(part => part is OpenCodeFileMessagePart or OpenCodeSkillMessagePart)
            || row.Message.Parts.OfType<OpenCodeTextMessagePart>().Any(part =>
                !string.IsNullOrWhiteSpace(part.Text) && !part.IsSynthetic && !part.IsCompactionContinue && !part.IsCompactionReplay
                && (!part.Metadata.TryGetValue("source", out var source) || source != "host_visible_context")));

    private static bool HasVisibleWork(OpenCodeMessage message) => message.Parts.Any(part => part switch
    {
        OpenCodeTextMessagePart text => !string.IsNullOrWhiteSpace(text.Text),
        OpenCodeReasoningMessagePart reasoning => !string.IsNullOrWhiteSpace(reasoning.Text),
        OpenCodeToolMessagePart or OpenCodeChildSessionMessagePart or OpenCodeFileMessagePart or OpenCodeCompactionMessagePart => true,
        _ => false,
    });

    internal static IEnumerable<OpenCodeMessage> ProjectRetryAttempts(OpenCodeMessage message)
    {
        if (!message.Parts.OfType<OpenCodeRetryMessagePart>().Any())
        {
            yield return message;
            yield break;
        }

        var start = 0;
        OpenCodeRetryMessagePart? preceding = null;
        for (var index = 0; index < message.Parts.Count; index++)
        {
            if (message.Parts[index] is not OpenCodeRetryMessagePart retry) continue;
            yield return Segment(index + 1);
            start = index + 1;
            preceding = retry;
        }
        // A scheduled, cancelled retry is not an attempt that actually started.
        if (start < message.Parts.Count || preceding?.StartedAt is not null
            && (preceding.NextAttemptMessageId is null || preceding.NextAttemptMessageId == message.Id))
            yield return Segment(message.Parts.Count);

        OpenCodeMessage Segment(int end) => message with
        {
            Id = preceding is null ? message.Id : OpenCodeTranscriptProjectionKeys.CreateRetrySegmentId(message.Id, preceding.SourcePartId),
            Parts = [new OpenCodeRetrySegmentMessagePart(message, start, end, preceding)],
            AvailableActions = preceding is null ? message.AvailableActions : OpenCodeMessageActionAvailability.None,
        };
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

        AddCurrentProjectionPresentationOwnerIds(owners, history.TranscriptBaseline.CurrentRows);
        AddProjectionPresentationOwnerIds(owners, history.SelectedCompactionRegion.Rows);
        if (history.SelectedCompactionRegion.PrecedingSummaryRow is { } predecessor)
        {
            AddProjectionPresentationOwnerIds(owners, predecessor);
        }

        owners.ExceptWith(history.PhysicallyRetiredTranscriptOwnerIds);
        return owners;
    }

    private static void AddCurrentProjectionPresentationOwnerIds(
        ISet<string> owners,
        IEnumerable<OpenCodeTranscriptSemanticRow> rows)
    {
        string? promptStableId = null;
        foreach (var row in rows)
        {
            if (IsRealPrompt(row))
            {
                promptStableId = row.StableId;
            }

            if (row.Kind == OpenCodeTranscriptSemanticRowKind.Working
                && promptStableId is not null
                && HasVisibleWork(row.Message))
            {
                AddProjectionOwner(owners, promptStableId);
                AddProjectionOwner(owners, row.StableId);
                AddProjectionOwner(owners, row.Message.Id);
            }
            else
            {
                AddProjectionOwner(owners, row.StableId);
            }

            if (row.Kind == OpenCodeTranscriptSemanticRowKind.Final)
            {
                promptStableId = null;
            }
        }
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
        string spanId,
        IReadOnlyList<OpenCodeMessage> children,
        DateTimeOffset createdAt) =>
        new(
            OpenCodeTranscriptProjectionKeys.CreateWorkingMessageId(ownerId, spanId),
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
        return message.Parts.Any(part => part is OpenCodeFileMessagePart or OpenCodeSkillMessagePart)
            || textParts.Any(static part => !string.IsNullOrWhiteSpace(part.Text))
               && textParts.All(static part => !part.IsSynthetic && !part.IsCompactionContinue && !part.IsCompactionReplay);
    }
}
