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

    private OpenCodeTranscriptBaseline? _projectedBaseline;
    private IReadOnlyList<OpenCodeMessage>? _projectedSource;
    private IReadOnlyList<OpenCodeMessage> _projectedMessages = [];

    private IReadOnlyList<OpenCodeMessage> ProjectTranscriptBaseline(
        IOpenCodeSession session,
        IReadOnlyList<OpenCodeMessage> source)
    {
        if (session is not IOpenCodeTranscriptHistorySession historySession)
        {
            return source.SelectMany(ProjectRetryAttempts).ToArray();
        }

        if (ReferenceEquals(_projectedBaseline, historySession.TranscriptBaseline) && ReferenceEquals(_projectedSource, source))
            return _projectedMessages;
        _projectedBaseline = historySession.TranscriptBaseline;
        _projectedSource = source;

        var representedMessageIds = historySession.TranscriptBaseline.CurrentRows
            .Select(static row => row.Message.Id)
            .ToHashSet(StringComparer.Ordinal);
        return _projectedMessages = historySession.TranscriptBaseline.Regions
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
        string? ownerId = null;
        var start = 0;
        for (var index = 0; index < rows.Count; index++)
        {
            var row = rows[index];
            if (!IsRealPrompt(row) && !IsCompactionBoundary(row)) continue;

            AppendInterval(index, closed: true);
            projected.Add(PresentedMessage(row));
            ownerId = row.StableId;
            start = index + 1;
        }
        AppendInterval(rows.Count, closed: false);
        return projected;

        void AppendInterval(int end, bool closed)
        {
            // Do not infer a missing human owner for an unanchored transcript fragment.
            // A current compaction summary supplies the boundary for post-compact work.
            if (ownerId is null)
            {
                AppendRawRows(start, end);
                return;
            }
            // Pending results are still inbox work, not consumed history. They remain
            // visible at the tail even when a queued human prompt closes the interval.
            var deliveredEnd = end;
            while (deliveredEnd > start && rows[deliveredEnd - 1].Message.Metadata.PendingInput is not null) deliveredEnd--;
            var final = -1;
            for (var index = start; index < deliveredEnd; index++)
                if (IsVisibleFinal(rows[index])) final = index;

            // A later prompt/compaction closes unfinished work without manufacturing a
            // Final. Otherwise only the completed prefix folds; the live suffix stays raw.
            // Passive notices (for example an agent switch) cannot invalidate an answer.
            if (closed && final >= 0 && rows.Skip(final + 1).Take(deliveredEnd - final - 1)
                .Any(row => row.Message.Metadata.Failure is not null
                    || row.Message.Role == OpenCodeMessageRole.Assistant && HasVisibleContent(row.Message))) final = -1;
            var foldEnd = closed ? deliveredEnd : final;
            var children = rows.Skip(start).Take(Math.Max(0, foldEnd - start))
                .Where((_, offset) => start + offset != final)
                .Select(PresentedMessage).SelectMany(ProjectRetryAttempts).ToArray();
            if (children.Length > 0)
            {
                projected.Add(CreateWorkingMessage(ownerId,
                    rows[start].StableId, children, rows[start].Message.CreatedAt));
            }
            if (closed && final >= 0) projected.AddRange(ProjectRetryAttempts(PresentedMessage(rows[final])));
            AppendRawRows(Math.Max(start, foldEnd), end);
        }

        void AppendRawRows(int from, int end)
        {
            for (var index = from; index < end; index++)
            {
                var row = rows[index];
                if (row.Message.Metadata.Notice?.Kind != OpenCodeNativeNoticeKind.InstructionLoad)
                {
                    projected.AddRange(ProjectRetryAttempts(PresentedMessage(row)));
                    continue;
                }

                var loads = new List<OpenCodeMessage> { PresentedMessage(row) };
                while (index + 1 < end && rows[index + 1].Message.Metadata.Notice?.Kind == OpenCodeNativeNoticeKind.InstructionLoad)
                    loads.Add(PresentedMessage(rows[++index]));
                if (loads.Count == 1) projected.Add(loads[0]);
                else
                {
                    var count = loads.SelectMany(load => load.Metadata.Notice!.InstructionSources).Distinct(StringComparer.Ordinal).Count();
                    var group = CreateWorkingMessage(row.StableId, "instructions", loads, row.Message.CreatedAt);
                    projected.Add(group with { Parts = [new OpenCodeWorkingSpanMessagePart(loads) { DisplayText = $"Loaded {count} instruction file{(count == 1 ? "" : "s")}" }] });
                }
            }
        }
    }

    private static OpenCodeMessage PresentedMessage(OpenCodeTranscriptSemanticRow row) =>
        row.Message.Id == row.StableId ? row.Message : row.Message with { Id = row.StableId };

    private static bool IsCompactionBoundary(OpenCodeTranscriptSemanticRow row) =>
        row.Kind == OpenCodeTranscriptSemanticRowKind.PrecedingSummary
        || row.Message.Metadata.IsSummaryMessage || row.Message.HasCompactionMarker;

    private static bool IsVisibleFinal(OpenCodeTranscriptSemanticRow row) =>
        row.Kind == OpenCodeTranscriptSemanticRowKind.Final
        && row.Message.Role == OpenCodeMessageRole.Assistant
        && row.Message.Metadata.Failure is null
        && row.Message.Metadata.PendingInput is null
        && !IsRuntimePresentationSupplement(row.Message)
        && row.Message.Parts.Any(part => part switch
        {
            OpenCodeTextMessagePart text => !string.IsNullOrWhiteSpace(text.Text),
            OpenCodeFileMessagePart or OpenCodeToolMessagePart or OpenCodeChildSessionMessagePart => true,
            _ => false,
        });

    private static bool HasVisibleContent(OpenCodeMessage message) => message.Parts.Any(part => part switch
    {
        OpenCodeTextMessagePart text => !string.IsNullOrWhiteSpace(text.Text),
        OpenCodeReasoningMessagePart reasoning => !string.IsNullOrWhiteSpace(reasoning.Text),
        OpenCodeToolMessagePart or OpenCodeFileMessagePart or OpenCodeChildSessionMessagePart => true,
        _ => false,
    });

    // Native notices and host-visible context do not become user boundaries. A queued
    // human prompt does close the preceding displayed interval without owning its output.
    private static bool IsRealPrompt(OpenCodeTranscriptSemanticRow row) =>
        row.Kind == OpenCodeTranscriptSemanticRowKind.Ordinary
        && row.Message.Role == OpenCodeMessageRole.User
        && row.Message.Metadata.Notice is null && row.Message.Metadata.BackgroundResult is null
        && !row.Message.HasCompactionMarker
        && (row.Message.Parts.Any(part => part is OpenCodeFileMessagePart or OpenCodeSkillMessagePart)
            || row.Message.Parts.OfType<OpenCodeTextMessagePart>().Any(part =>
                !string.IsNullOrWhiteSpace(part.Text) && !part.IsSynthetic && !part.IsCompactionContinue && !part.IsCompactionReplay
                && (!part.Metadata.TryGetValue("source", out var source) || source != "host_visible_context")));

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

    internal static IReadOnlySet<string> GetProjectionPresentationOwnerIds(IOpenCodeSession session, IReadOnlyList<OpenCodeMessage>? currentProjection = null)
    {
        var owners = new HashSet<string>(StringComparer.Ordinal);
        if (session is not IOpenCodeTranscriptHistorySession history)
        {
            AddOwners(session.Messages);
            return owners;
        }

        AddOwners(currentProjection ?? ProjectSemanticTranscriptRows(history.TranscriptBaseline.CurrentRows));
        var selected = history.SelectedCompactionRegion;
        var selectedRows = selected.PrecedingSummaryRow is { } predecessor
            ? new[] { predecessor }.Concat(selected.Rows).ToArray() : selected.Rows;
        AddOwners(ProjectSemanticTranscriptRows(selectedRows));
        owners.ExceptWith(history.PhysicallyRetiredTranscriptOwnerIds);
        return owners;

        void AddOwners(IEnumerable<OpenCodeMessage> messages)
        {
            foreach (var message in messages)
            {
                if (message.Parts.FirstOrDefault() is OpenCodeWorkingSpanMessagePart working)
                {
                    if (OpenCodeTranscriptProjectionKeys.TryGetPersistentOwnerMessageId(
                        OpenCodeTranscriptProjectionKeys.CreateWorkingExpansionKey(message.Id), out var owner)) owners.Add(owner);
                    AddOwners(working.Messages);
                }
                else
                {
                    owners.Add(message.Id);
                    if (message.Parts.FirstOrDefault() is OpenCodeRetrySegmentMessagePart segment) owners.Add(segment.Source.Id);
                }
            }
        }
    }

    internal static IEnumerable<string> EnumerateProjectedSourceIds(OpenCodeMessage message)
    {
        yield return message.Id;
        if (message.Parts.FirstOrDefault() is OpenCodeRetrySegmentMessagePart segment) yield return segment.Source.Id;
        if (message.Parts.FirstOrDefault() is OpenCodeWorkingSpanMessagePart working)
            foreach (var id in working.Messages.SelectMany(EnumerateProjectedSourceIds)) yield return id;
    }

    private static IEnumerable<OpenCodeMessage> EnumerateProjectedMessages(OpenCodeMessage message)
    {
        yield return message;
        if (message.Parts.FirstOrDefault() is OpenCodeWorkingSpanMessagePart working)
            foreach (var child in working.Messages.SelectMany(EnumerateProjectedMessages)) yield return child;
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
