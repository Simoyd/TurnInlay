using TurnInlay.Core;

namespace TurnInlay.Controls;

internal static class TurnInlayTranscriptProjection
{
    internal static IReadOnlySet<string> GetFinalOutputMessageIds(TurnInlayTranscriptInput input)
    {
        if (input.Baseline is not { } baseline)
        {
            return new HashSet<string>(StringComparer.Ordinal);
        }

        return baseline.CurrentRows
            .Where(static row => row.Kind == TurnInlayTranscriptSemanticRowKind.Final)
            .Select(static row => row.Message.Id)
            .Concat(input.Messages
                .Where(static message => message.Metadata.Failure is null && TurnInlayMessageRenderState.IsAcceptedTerminalFinish(message.Metadata.FinishReason))
                .Select(static message => message.Id))
            .ToHashSet(StringComparer.Ordinal);
    }

    internal static IReadOnlyList<TurnInlayMessage> ProjectTranscriptBaseline(TurnInlayTranscriptInput input)
    {
        var source = input.Messages;
        if (input.Baseline is not { } baseline)
        {
            return source.SelectMany(ProjectRetryAttempts).ToArray();
        }

        var representedMessageIds = baseline.CurrentRows
            .Select(static row => row.Message.Id)
            .ToHashSet(StringComparer.Ordinal);
        return baseline.Regions
            .Select((descriptor, ordinal) => CreateCompactionRegionMessage(descriptor, ordinal))
            .Concat(ProjectSemanticTranscriptRows(baseline.CurrentRows))
            .Concat(source.Where(message => !representedMessageIds.Contains(message.Id) && IsRuntimePresentationSupplement(message)))
            .ToArray();
    }

    private static bool IsRuntimePresentationSupplement(TurnInlayMessage message) =>
        message.Diagnostics.Any(static item => string.Equals(item.Key, "snapshotNotice", StringComparison.Ordinal))
        || message.Parts.OfType<TurnInlayTextMessagePart>().Any(static part =>
            part.Metadata.TryGetValue("source", out var source)
            && source is "turninlay_runtime_prompt_error" or "turninlay_runtime_prompt_interrupted");

    internal static IReadOnlyList<TurnInlayMessage> ProjectSemanticTranscriptRows(
        IReadOnlyList<TurnInlayTranscriptSemanticRow> rows)
    {
        var projected = new List<TurnInlayMessage>(rows.Count);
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
                    || row.Message.Role == TurnInlayMessageRole.Assistant && HasVisibleContent(row.Message))) final = -1;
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
                if (row.Message.Metadata.Notice?.Kind != TurnInlayNativeNoticeKind.InstructionLoad)
                {
                    projected.AddRange(ProjectRetryAttempts(PresentedMessage(row)));
                    continue;
                }

                var loads = new List<TurnInlayMessage> { PresentedMessage(row) };
                while (index + 1 < end && rows[index + 1].Message.Metadata.Notice?.Kind == TurnInlayNativeNoticeKind.InstructionLoad)
                    loads.Add(PresentedMessage(rows[++index]));
                if (loads.Count == 1) projected.Add(loads[0]);
                else
                {
                    var count = loads.SelectMany(load => load.Metadata.Notice!.InstructionSources).Distinct(StringComparer.Ordinal).Count();
                    var group = CreateWorkingMessage(row.StableId, "instructions", loads, row.Message.CreatedAt);
                    projected.Add(group with { Parts = [new TurnInlayWorkingSpanMessagePart(loads) { DisplayText = $"Loaded {count} instruction file{(count == 1 ? "" : "s")}" }] });
                }
            }
        }
    }

    private static TurnInlayMessage PresentedMessage(TurnInlayTranscriptSemanticRow row) =>
        row.Message.Id == row.StableId ? row.Message : row.Message with { Id = row.StableId };

    private static bool IsCompactionBoundary(TurnInlayTranscriptSemanticRow row) =>
        row.Kind == TurnInlayTranscriptSemanticRowKind.PrecedingSummary
        || row.Message.Metadata.IsSummaryMessage || row.Message.HasCompactionMarker;

    private static bool IsVisibleFinal(TurnInlayTranscriptSemanticRow row) =>
        row.Kind == TurnInlayTranscriptSemanticRowKind.Final
        && row.Message.Role == TurnInlayMessageRole.Assistant
        && row.Message.Metadata.Failure is null
        && row.Message.Metadata.PendingInput is null
        && !IsRuntimePresentationSupplement(row.Message)
        && row.Message.Parts.Any(part => part switch
        {
            TurnInlayTextMessagePart text => !string.IsNullOrWhiteSpace(text.Text),
            TurnInlayFileMessagePart or TurnInlayToolMessagePart or TurnInlayChildSessionMessagePart => true,
            _ => false,
        });

    private static bool HasVisibleContent(TurnInlayMessage message) => message.Parts.Any(part => part switch
    {
        TurnInlayTextMessagePart text => !string.IsNullOrWhiteSpace(text.Text),
        TurnInlayReasoningMessagePart reasoning => !string.IsNullOrWhiteSpace(reasoning.Text),
        TurnInlayToolMessagePart or TurnInlayFileMessagePart or TurnInlayChildSessionMessagePart => true,
        _ => false,
    });

    // Native notices and host-visible context do not become user boundaries. A queued
    // human prompt does close the preceding displayed interval without owning its output.
    private static bool IsRealPrompt(TurnInlayTranscriptSemanticRow row) =>
        row.Kind == TurnInlayTranscriptSemanticRowKind.Ordinary
        && row.Message.Role == TurnInlayMessageRole.User
        && row.Message.Metadata.Notice is null && row.Message.Metadata.BackgroundResult is null
        && !row.Message.HasCompactionMarker
        && (row.Message.Parts.Any(part => part is TurnInlayFileMessagePart or TurnInlaySkillMessagePart)
            || row.Message.Parts.OfType<TurnInlayTextMessagePart>().Any(part =>
                !string.IsNullOrWhiteSpace(part.Text) && !part.IsSynthetic && !part.IsCompactionContinue && !part.IsCompactionReplay
                && (!part.Metadata.TryGetValue("source", out var source) || source != "host_visible_context")));

    internal static IEnumerable<TurnInlayMessage> ProjectRetryAttempts(TurnInlayMessage message)
    {
        if (!message.Parts.OfType<TurnInlayRetryMessagePart>().Any())
        {
            yield return message;
            yield break;
        }

        var start = 0;
        TurnInlayRetryMessagePart? preceding = null;
        for (var index = 0; index < message.Parts.Count; index++)
        {
            if (message.Parts[index] is not TurnInlayRetryMessagePart retry) continue;
            yield return Segment(index + 1);
            start = index + 1;
            preceding = retry;
        }
        // A scheduled, cancelled retry is not an attempt that actually started.
        if (start < message.Parts.Count || preceding?.StartedAt is not null
            && (preceding.NextAttemptMessageId is null || preceding.NextAttemptMessageId == message.Id))
            yield return Segment(message.Parts.Count);

        TurnInlayMessage Segment(int end) => message with
        {
            Id = preceding is null ? message.Id : TurnInlayTranscriptProjectionKeys.CreateRetrySegmentId(message.Id, preceding.SourcePartId),
            Parts = [new TurnInlayRetrySegmentMessagePart(message, start, end, preceding)],
            AvailableActions = preceding is null ? message.AvailableActions : TurnInlayMessageActionAvailability.None,
        };
    }

    internal static IReadOnlyList<TurnInlayMessage> ProjectSelectedTranscriptRows(TurnInlayCompactionRegionBody selected) =>
        ProjectSemanticTranscriptRows(selected.PrecedingSummaryRow is { } predecessor ? [predecessor, .. selected.Rows] : selected.Rows);

    internal static IReadOnlySet<string> GetProjectionPresentationOwnerIds(TurnInlayTranscriptInput input,
        IReadOnlyList<TurnInlayMessage>? currentProjection = null, IReadOnlyList<TurnInlayMessage>? selectedProjection = null)
    {
        var owners = new HashSet<string>(StringComparer.Ordinal);
        if (input.Baseline is not { } baseline)
        {
            AddOwners(currentProjection ?? ProjectTranscriptBaseline(input));
            return owners;
        }

        AddOwners(currentProjection ?? ProjectSemanticTranscriptRows(baseline.CurrentRows));
        AddOwners(selectedProjection ?? ProjectSelectedTranscriptRows(input.SelectedRegion));
        owners.ExceptWith(input.RetiredOwnerIds);
        return owners;

        void AddOwners(IEnumerable<TurnInlayMessage> messages)
        {
            foreach (var message in messages)
            {
                if (message.Parts.FirstOrDefault() is TurnInlayWorkingSpanMessagePart working)
                {
                    if (TurnInlayTranscriptProjectionKeys.TryGetPersistentOwnerMessageId(
                        TurnInlayTranscriptProjectionKeys.CreateWorkingExpansionKey(message.Id), out var owner)) owners.Add(owner);
                    AddOwners(working.Messages);
                }
                else
                {
                    owners.Add(message.Id);
                    if (message.Parts.FirstOrDefault() is TurnInlayRetrySegmentMessagePart segment) owners.Add(segment.Source.Id);
                }
            }
        }
    }

    internal static IEnumerable<string> EnumerateProjectedSourceIds(TurnInlayMessage message)
    {
        yield return message.Id;
        if (message.Parts.FirstOrDefault() is TurnInlayRetrySegmentMessagePart segment) yield return segment.Source.Id;
        if (message.Parts.FirstOrDefault() is TurnInlayWorkingSpanMessagePart working)
            foreach (var id in working.Messages.SelectMany(EnumerateProjectedSourceIds)) yield return id;
    }

    internal static IEnumerable<TurnInlayMessage> EnumerateProjectedMessages(TurnInlayMessage message)
    {
        yield return message;
        if (message.Parts.FirstOrDefault() is TurnInlayWorkingSpanMessagePart working)
            foreach (var child in working.Messages.SelectMany(EnumerateProjectedMessages)) yield return child;
    }

    private static TurnInlayMessage CreateWorkingMessage(
        string ownerId,
        string spanId,
        IReadOnlyList<TurnInlayMessage> children,
        DateTimeOffset createdAt) =>
        new(
            TurnInlayTranscriptProjectionKeys.CreateWorkingMessageId(ownerId, spanId),
            TurnInlayMessageRole.Assistant,
            createdAt,
            [new TurnInlayWorkingSpanMessagePart(children)],
            new TurnInlayMessageMetadata(null, null),
            Array.Empty<TurnInlayDiagnosticItem>(),
            TurnInlayMessageActionAvailability.None);

    private static TurnInlayMessage CreateCompactionRegionMessage(
        TurnInlayCompactionRegionDescriptor descriptor,
        int ordinal) =>
        new(
            TurnInlayTranscriptProjectionKeys.CreateCompactionSummaryMessageId(descriptor.MarkerId),
            TurnInlayMessageRole.Assistant,
            DateTimeOffset.UnixEpoch.AddTicks(ordinal),
            [new TurnInlayCompactionSummaryMessagePart(descriptor.SummaryPreview, descriptor)],
            new TurnInlayMessageMetadata(null, null),
            Array.Empty<TurnInlayDiagnosticItem>(),
            TurnInlayMessageActionAvailability.None);

    internal static bool IsUserAuthoredPromptMessage(TurnInlayMessage message)
    {
        if (message.Role != TurnInlayMessageRole.User
            || message.Parts.OfType<TurnInlayCompactionMessagePart>().Any())
        {
            return false;
        }

        var textParts = message.Parts.OfType<TurnInlayTextMessagePart>().ToArray();
        return message.Parts.Any(part => part is TurnInlayFileMessagePart or TurnInlaySkillMessagePart)
            || textParts.Any(static part => !string.IsNullOrWhiteSpace(part.Text))
               && textParts.All(static part => !part.IsSynthetic && !part.IsCompactionContinue && !part.IsCompactionReplay);
    }
}
