using System.Collections.ObjectModel;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using OpenCodeAvalonia.Core;

namespace OpenCodeAvalonia.Runtime;

public sealed partial class OpenCodeRuntimeSession
{
    private readonly object _transcriptPresentationSync = new();
    private readonly object _transcriptAcquisitionSync = new();
    private object? _transcriptPresentationOwner;
    private Task _presentationDrainTask = Task.CompletedTask;
    private Task<TranscriptBaselineAcquisitionResult>? _baselineAcquisitionTask;
    private string? _baselineAcquisitionSessionId;
    private CancellationTokenSource? _baselineAcquisitionCancellation;
    private RuntimeEventConnectionOwnership _baselineConnectionOwnership;
    private Task? _selectedRegionAcquisitionTask;
    private LatestSelectedRegionDemand? _latestSelectedRegionDemand;
    private CancellationTokenSource? _selectedRegionCancellation;
    private RuntimeEventConnectionOwnership _selectedConnectionOwnership;
    private long _selectedRegionGeneration;
    private long _selectedRegionDemandGeneration;
    private long _transcriptBaselineDemandRevision;
    private long _baselineAcquisitionGeneration;
    private bool _transcriptCatalogDirty;
    private bool _mandatoryTranscriptBaselinePending;
    private IReadOnlyList<OpenCodeCompactionRegionDescriptor> _residentCompactionRegions = Array.Empty<OpenCodeCompactionRegionDescriptor>();
    private Dictionary<string, string> _compactionRegionEndCursorsByMarkerId = new(StringComparer.Ordinal);
    private IReadOnlyList<OpenCodeMessage> _selectedRegionResidentMessages = Array.Empty<OpenCodeMessage>();
    private Dictionary<string, List<string>> _selectedRegionPartIdsByMessageId = new(StringComparer.Ordinal);
    private HashSet<string> _selectedRegionResidentOwnerMessageIds = new(StringComparer.Ordinal);
    private IReadOnlyList<OpenCodeMessage> _selectedRegionPredecessorMessages = Array.Empty<OpenCodeMessage>();
    private Dictionary<string, List<string>> _selectedRegionPredecessorPartIdsByMessageId = new(StringComparer.Ordinal);
    private HashSet<string> _selectedRegionPredecessorOwnerMessageIds = new(StringComparer.Ordinal);
    private IReadOnlySet<string> _selectedRegionExistingReplaySourceIds = new HashSet<string>(StringComparer.Ordinal);


    private LiveMessageSnapshot ConvergeBaselineWithLiveState(
        LiveMessageSnapshot fetched,
        long attemptStartRevision,
        IReadOnlySet<string>? exactScopeMessageIds = null,
        Func<OpenCodeMessage, bool>? additionalExactScope = null)
    {
        var originalPromptState = CapturePromptConvergenceState();
        InstallPromptConvergenceState(originalPromptState.Copy());
        try
        {
        var acquisition = _activeTranscriptAcquisition is { } active
            && active.StartRevision == attemptStartRevision
            ? active
            : null;
        var residentMessages = exactScopeMessageIds is null
            ? _liveMessages
            : _liveMessages
                .Concat(_selectedRegionResidentMessages)
                .GroupBy(static message => message.Id, StringComparer.Ordinal)
                .Select(static group => group.Last())
                .ToArray();
        var residentPartIds = _livePartIdsByMessageId.ToDictionary(
            static pair => pair.Key,
            static pair => pair.Value,
            StringComparer.Ordinal);
        if (exactScopeMessageIds is not null)
        {
            foreach (var pair in _selectedRegionPartIdsByMessageId)
            {
                residentPartIds[pair.Key] = pair.Value;
            }
        }
        var fetchedById = fetched.Messages.ToDictionary(static message => message.Id, StringComparer.Ordinal);
        var resurrectedMessageIds = new HashSet<string>(StringComparer.Ordinal);
        var stagedRemovedMessageIds = new HashSet<string>(StringComparer.Ordinal);
        var stagedRemovedPartKeys = new HashSet<(string MessageId, string PartId)>();
        var stagedClearedMessageUpdateIds = new HashSet<string>(StringComparer.Ordinal);
        var stagedClearedDeltaAccumulatorKeys = new HashSet<(string MessageId, string PartId)>();
        var resurrectedPartKeys = new HashSet<(string MessageId, string PartId)>();
        var baselineTemplate = fetched.Baseline ?? OpenCodeTranscriptBaseline.Empty;
        var residentRegions = fetched.ResidentCompactionRegions ?? baselineTemplate.Regions;
        var result = new Dictionary<string, OpenCodeMessage>(StringComparer.Ordinal);
        var partIds = fetched.PartIdsByMessageId.ToDictionary(
            static pair => pair.Key,
            static pair => pair.Value.ToList(),
            StringComparer.Ordinal);
        var optimisticPrompt = _activeSubmittedPromptTurn is { SubmitPending: true } activeSubmit
            ? _liveMessages.FirstOrDefault(message => activeSubmit.MatchesMessageId(message.Id))
            : null;
        var optimisticPromptCoalesced = optimisticPrompt is not null
            && TryCoalesceEquivalentActivePendingSubmittedPrompt(fetched.Messages, partIds, optimisticPrompt);
        var promptStateChanged = optimisticPromptCoalesced;
        var provisionalPromptSuppressed = false;
        if (optimisticPrompt is not null && !optimisticPromptCoalesced)
        {
            provisionalPromptSuppressed = TrySuppressRefreshedProvisionalActivePendingSubmittedPrompt(
                fetched.Messages,
                partIds,
                optimisticPrompt);
            promptStateChanged |= provisionalPromptSuppressed;
        }

        foreach (var fetchedMessage in fetched.Messages)
        {
            var fetchedAttemptStartRevision = fetched.AttemptStartRevisionsByMessageId is not null
                && fetched.AttemptStartRevisionsByMessageId.TryGetValue(fetchedMessage.Id, out var messageAttemptStartRevision)
                    ? messageAttemptStartRevision
                    : attemptStartRevision;
            if (provisionalPromptSuppressed
                && string.Equals(
                    fetchedMessage.Id,
                    _activePendingSubmittedPromptProvisionalMessageId,
                    StringComparison.Ordinal))
            {
                partIds.Remove(fetchedMessage.Id);
                continue;
            }

            if (_removedLiveMessageRevisions.TryGetValue(fetchedMessage.Id, out var removedRevision))
            {
                if (removedRevision > fetchedAttemptStartRevision)
                {
                    partIds.Remove(fetchedMessage.Id);
                    continue;
                }

                resurrectedMessageIds.Add(fetchedMessage.Id);
            }

            var live = residentMessages.FirstOrDefault(message => string.Equals(message.Id, fetchedMessage.Id, StringComparison.Ordinal));
            if (live is null)
            {
                var orphanFetchedIds = GetLivePartIdsSnapshot(fetchedMessage, partIds).ToList();
                var fetchedParts = fetchedMessage.Parts.ToList();
                MergeActiveAcquisitionOrphans(
                    acquisition,
                    fetchedMessage,
                    orphanFetchedIds,
                    fetchedParts,
                    fetchedAttemptStartRevision);
                result[fetchedMessage.Id] = fetchedMessage with
                {
                    Parts = new ReadOnlyCollection<OpenCodeMessagePart>(fetchedParts),
                };
                partIds[fetchedMessage.Id] = orphanFetchedIds;
                continue;
            }

            var fetchedIds = GetLivePartIdsSnapshot(fetchedMessage, partIds);
            var liveIds = GetLivePartIdsSnapshot(live, residentPartIds);
            if (optimisticPrompt is not null
                && TryAdoptActiveSubmittedPromptRefresh(
                    fetchedMessage,
                    fetchedIds,
                    live,
                    liveIds,
                    out var adoptedPrompt))
            {
                promptStateChanged = true;
                result[fetchedMessage.Id] = adoptedPrompt.Message;
                partIds[fetchedMessage.Id] = adoptedPrompt.PartIds;
                continue;
            }

            var parentWasCleared = acquisition?.ClearedParents.Contains(fetchedMessage.Id) == true;
            var mergedParts = parentWasCleared
                ? new List<OpenCodeMessagePart>()
                : fetchedMessage.Parts.ToList();
            var mergedIds = parentWasCleared
                ? new List<string>()
                : fetchedIds.ToList();
            for (var index = mergedIds.Count - 1; index >= 0; index--)
            {
                var fetchedPartId = mergedIds[index];
                var hasRemovedFetchedParts = _removedLivePartRevisionsByMessageId.TryGetValue(
                    fetchedMessage.Id,
                    out var removedFetchedParts);
                if (hasRemovedFetchedParts
                    && removedFetchedParts!.TryGetValue(fetchedPartId, out var fetchedPartRemovedRevision)
                    && fetchedPartRemovedRevision >= fetchedAttemptStartRevision)
                {
                    mergedIds.RemoveAt(index);
                    mergedParts.RemoveAt(index);
                }
                else if (hasRemovedFetchedParts && removedFetchedParts!.ContainsKey(fetchedPartId))
                {
                    resurrectedPartKeys.Add((fetchedMessage.Id, fetchedPartId));
                }
            }

            for (var index = 0; index < liveIds.Count && index < live.Parts.Count; index++)
            {
                var partId = liveIds[index];
                var keyRemoved = _removedLivePartRevisionsByMessageId.TryGetValue(fetchedMessage.Id, out var removedParts)
                                 && removedParts.TryGetValue(partId, out var partRemovedRevision)
                                  && partRemovedRevision >= fetchedAttemptStartRevision;
                var fetchedIndex = mergedIds.FindIndex(id => string.Equals(id, partId, StringComparison.Ordinal));
                if (keyRemoved)
                {
                    if (fetchedIndex >= 0)
                    {
                        mergedIds.RemoveAt(fetchedIndex);
                        mergedParts.RemoveAt(fetchedIndex);
                    }
                    continue;
                }

                var touched = !optimisticPromptCoalesced
                              && optimisticPrompt is not null
                              && string.Equals(optimisticPrompt.Id, fetchedMessage.Id, StringComparison.Ordinal)
                              || _livePartUpdateRevisionsByMessageId.TryGetValue(fetchedMessage.Id, out var touchedParts)
                              && touchedParts.TryGetValue(partId, out var touchedRevision)
                              && touchedRevision > fetchedAttemptStartRevision;
                var accumulatorKey = (fetchedMessage.Id, partId);
                var clearAccumulator = false;
                if (fetchedIndex >= 0
                    && TryConvergeAccumulatedText(
                        mergedParts[fetchedIndex],
                        live.Parts[index],
                        accumulatorKey,
                        out var accumulatedPart,
                        out clearAccumulator))
                {
                    mergedParts[fetchedIndex] = accumulatedPart;
                    continue;
                }
                if (clearAccumulator)
                {
                    stagedClearedDeltaAccumulatorKeys.Add(accumulatorKey);
                }

                if (!touched)
                {
                    if (fetchedIndex < 0)
                    {
                        stagedRemovedPartKeys.Add(accumulatorKey);
                    }
                    continue;
                }

                if (fetchedIndex >= 0)
                {
                    mergedParts[fetchedIndex] = live.Parts[index];
                }
                else
                {
                    var insertion = GetPartInsertIndex(mergedIds, partId);
                    mergedIds.Insert(insertion, partId);
                    mergedParts.Insert(insertion, live.Parts[index]);
                }
            }

            MergeActiveAcquisitionOrphans(
                acquisition,
                fetchedMessage,
                mergedIds,
                mergedParts,
                fetchedAttemptStartRevision);

            foreach (var accumulatorKey in _liveTextDeltaAccumulators.Keys
                         .Where(key => string.Equals(key.MessageId, fetchedMessage.Id, StringComparison.Ordinal))
                         .ToArray())
            {
                var hasCurrentAttemptEvent = _livePartUpdateRevisionsByMessageId.TryGetValue(
                        fetchedMessage.Id,
                        out var partRevisions)
                    && partRevisions.TryGetValue(accumulatorKey.PartId, out var partRevision)
                    && partRevision > fetchedAttemptStartRevision;
                if (!hasCurrentAttemptEvent
                    && !mergedIds.Contains(accumulatorKey.PartId, StringComparer.Ordinal))
                {
                    stagedClearedDeltaAccumulatorKeys.Add(accumulatorKey);
                }
            }

            var metadataOwner = !optimisticPromptCoalesced
                                && optimisticPrompt is not null
                                && string.Equals(optimisticPrompt.Id, fetchedMessage.Id, StringComparison.Ordinal)
                                || _liveMessageUpdateRevisions.TryGetValue(fetchedMessage.Id, out var messageRevision)
                                && messageRevision > fetchedAttemptStartRevision
                ? live
                : fetchedMessage;
            result[fetchedMessage.Id] = metadataOwner with
            {
                Parts = new ReadOnlyCollection<OpenCodeMessagePart>(mergedParts),
            };
            partIds[fetchedMessage.Id] = mergedIds;
        }

        foreach (var live in residentMessages)
        {
            var inAuthoritativeScope = exactScopeMessageIds is null
                ? residentRegions.LastOrDefault() is not { } scopeNewestRegion
                  || IsAfterPhysicalPosition(live, scopeNewestRegion.MarkerCreatedAt, scopeNewestRegion.MarkerId)
                : exactScopeMessageIds.Contains(live.Id) || additionalExactScope?.Invoke(live) == true;
            var retainedByNewerEvent = acquisition?.RetainedParents.Contains(live.Id) == true
                || _liveMessageUpdateRevisions.TryGetValue(live.Id, out var retainedMessageRevision)
                   && retainedMessageRevision > attemptStartRevision
                || _livePartUpdateRevisionsByMessageId.TryGetValue(live.Id, out var retainedPartRevisions)
                   && retainedPartRevisions.Values.Any(revision => revision > attemptStartRevision)
                || optimisticPrompt is not null && string.Equals(live.Id, optimisticPrompt.Id, StringComparison.Ordinal);
            if (inAuthoritativeScope
                && !result.ContainsKey(live.Id)
                && !fetchedById.ContainsKey(live.Id)
                && !retainedByNewerEvent)
            {
                stagedRemovedMessageIds.Add(live.Id);
            }

            if (exactScopeMessageIds is not null
                && !exactScopeMessageIds.Contains(live.Id)
                && additionalExactScope?.Invoke(live) != true
                || result.ContainsKey(live.Id)
                || fetchedById.ContainsKey(live.Id)
                || optimisticPromptCoalesced && optimisticPrompt is not null && string.Equals(live.Id, optimisticPrompt.Id, StringComparison.Ordinal)
                || (acquisition?.RetainedParents.Contains(live.Id) != true
                    && !(_liveMessageUpdateRevisions.TryGetValue(live.Id, out var messageRevision)
                        && messageRevision > attemptStartRevision)
                    && !(_livePartUpdateRevisionsByMessageId.TryGetValue(live.Id, out var partRevisions)
                         && partRevisions.Values.Any(revision => revision > attemptStartRevision))
                    && !(optimisticPrompt is not null
                         && string.Equals(live.Id, optimisticPrompt.Id, StringComparison.Ordinal))))
            {
                continue;
            }

            if (!stagedRemovedMessageIds.Contains(live.Id)
                && (!_removedLiveMessageRevisions.TryGetValue(live.Id, out var removedRevision)
                    || removedRevision < attemptStartRevision))
            {
                result[live.Id] = live;
                partIds[live.Id] = GetLivePartIdsSnapshot(live, residentPartIds).ToList();
            }
        }

        var fetchedOrder = fetched.Messages.Select(static message => message.Id).ToHashSet(StringComparer.Ordinal);
        var retainedMessages = result.Values
            .Where(message => !fetchedOrder.Contains(message.Id))
            .ToList();
        retainedMessages.Sort(static (left, right) => ComparePhysicalPosition(
            left.CreatedAt,
            left.Id,
            right.CreatedAt,
            right.Id));
        var ordered = fetched.Messages
            .Where(message => result.ContainsKey(message.Id))
            .Select(message => result[message.Id])
            .Concat(retainedMessages)
            .ToArray();
        var visibilityRevertMessageId = _revertMessageId;
        var visibilityRevertPartId = _revertPartId;
        var visibilityRevertPosition = _revertMessagePosition;
        if (fetched.RevertCaptured
            && string.Equals(visibilityRevertMessageId, fetched.RevertMessageId, StringComparison.Ordinal)
            && string.Equals(visibilityRevertPartId, fetched.RevertPartId, StringComparison.Ordinal)
            && visibilityRevertPosition is null)
        {
            visibilityRevertPosition = fetched.RevertPosition;
            if (fetched.RevertPositionAttemptStartRevision is { } revertFrontier
                && visibilityRevertMessageId is { Length: > 0 })
            {
                var precedence = ResolveOptionalExactCurrentStatePrecedence(
                    visibilityRevertMessageId,
                    revertFrontier);
                if (precedence == OptionalExactCurrentState.Removed)
                {
                    visibilityRevertPosition = null;
                }
                else if (precedence == OptionalExactCurrentState.Present)
                {
                    visibilityRevertPosition = ResolveKnownPhysicalPosition(
                        visibilityRevertMessageId,
                        residentMessages.Concat(ordered).ToArray(),
                        residentRegions);
                }
            }
        }
        var visibleRegions = ApplyCatalogVisibility(
            residentRegions,
            visibilityRevertMessageId,
            visibilityRevertPosition);
        if (exactScopeMessageIds is null && visibleRegions.LastOrDefault() is { } newestRegion)
        {
            ordered = ordered
                .Where(message => IsAfterPhysicalPosition(message, newestRegion.MarkerCreatedAt, newestRegion.MarkerId))
                .ToArray();
            partIds = partIds
                .Where(pair => ordered.Any(message => string.Equals(message.Id, pair.Key, StringComparison.Ordinal)))
                .ToDictionary(static pair => pair.Key, static pair => pair.Value, StringComparer.Ordinal);
        }
        var existingReplaySourceIds = ApplyReplaySourceCurrentStatePrecedence(
            fetched.ExistingReplaySourceMessageIds,
            fetched.ReplaySourceAttemptStartRevisionsByMessageId);
        var baseline = baselineTemplate with { Regions = visibleRegions };
        if (exactScopeMessageIds is null)
        {
            baseline = baseline with
            {
                CurrentRows = OpenCodeTerminalBoundedTranscriptProjector.Project(
                    OpenCodeTranscriptSemanticClassifier.Classify(
                        ordered,
                        partIds,
                        ResolveCurrentSemanticOwnerMarkerId(ordered, visibleRegions),
                        visibleRegions.LastOrDefault()?.SummaryMessageId,
                        visibilityRevertMessageId,
                        visibilityRevertPartId,
                        existingReplaySourceIds,
                        requireTopLevelSummary: visibleRegions.Count > 0,
                        admitLiveCompaction: true)),
            };
        }
        foreach (var message in ordered)
        {
            stagedClearedMessageUpdateIds.Add(message.Id);
        }
        return fetched with
        {
            Messages = ordered,
            PartIdsByMessageId = partIds,
            Baseline = baseline,
            ResidentCompactionRegions = residentRegions,
            ExistingReplaySourceMessageIds = existingReplaySourceIds,
            RevertMessageId = visibilityRevertMessageId,
            RevertPartId = visibilityRevertPartId,
            RevertPosition = visibilityRevertPosition,
            ResurrectedMessageIds = resurrectedMessageIds,
            ConvergenceMutations = new TranscriptConvergenceMutations(
                stagedRemovedMessageIds,
                stagedRemovedPartKeys,
                stagedClearedMessageUpdateIds,
                stagedClearedDeltaAccumulatorKeys,
                resurrectedMessageIds,
                resurrectedPartKeys,
                promptStateChanged ? CapturePromptConvergenceState() : null),
        };
        }
        finally
        {
            InstallPromptConvergenceState(originalPromptState);
        }
    }

    private IReadOnlySet<string> ApplyReplaySourceCurrentStatePrecedence(
        IReadOnlySet<string>? sourceIds,
        IReadOnlyDictionary<string, long>? attemptStartRevisions)
    {
        var result = sourceIds is null
            ? new HashSet<string>(StringComparer.Ordinal)
            : new HashSet<string>(sourceIds, StringComparer.Ordinal);
        if (attemptStartRevisions is null)
        {
            return result;
        }

        foreach (var pair in attemptStartRevisions)
        {
            switch (ResolveOptionalExactCurrentStatePrecedence(pair.Key, pair.Value))
            {
                case OptionalExactCurrentState.Present:
                    result.Add(pair.Key);
                    break;
                case OptionalExactCurrentState.Removed:
                    result.Remove(pair.Key);
                    break;
            }
        }

        return result;
    }

    private OptionalExactCurrentState ResolveOptionalExactCurrentStatePrecedence(
        string messageId,
        long attemptStartRevision)
    {
        var hasRemoval = _removedLiveMessageRevisions.TryGetValue(messageId, out var removalRevision)
            && removalRevision > attemptStartRevision;
        var hasCompleteUpdate = _liveMessageUpdateRevisions.TryGetValue(messageId, out var updateRevision)
            && updateRevision > attemptStartRevision;
        if (hasRemoval && (!hasCompleteUpdate || removalRevision >= updateRevision))
        {
            return OptionalExactCurrentState.Removed;
        }

        return hasCompleteUpdate
            ? OptionalExactCurrentState.Present
            : OptionalExactCurrentState.Unchanged;
    }

    private void MergeActiveAcquisitionOrphans(
        TranscriptAcquisitionEventState? acquisition,
        OpenCodeMessage fetchedMessage,
        List<string> partIds,
        List<OpenCodeMessagePart> parts,
        long fetchedAttemptStartRevision)
    {
        if (acquisition is null)
        {
            return;
        }

        foreach (var orphan in acquisition.OrphanParts
                     .Where(pair => string.Equals(pair.Key.MessageId, fetchedMessage.Id, StringComparison.Ordinal)
                                    && pair.Value.Revision > fetchedAttemptStartRevision))
        {
            if (_removedLivePartRevisionsByMessageId.TryGetValue(fetchedMessage.Id, out var removedParts)
                && removedParts.ContainsKey(orphan.Key.PartId)
                || !TryParseMessagePart(
                    orphan.Value.Element,
                    GetDefaultTextFormat(fetchedMessage.Role),
                    fetchedMessage.Id,
                    out var orphanPart))
            {
                continue;
            }

            acquisition.OrphanDeltas.TryGetValue(orphan.Key, out var orphanDelta);
            orphanPart = AppendTextDelta(orphanPart, orphanDelta);
            var orphanIndex = partIds.FindIndex(id => string.Equals(id, orphan.Key.PartId, StringComparison.Ordinal));
            if (orphanIndex >= 0 && orphanIndex < parts.Count)
            {
                parts[orphanIndex] = orphanPart;
            }
            else
            {
                orphanIndex = GetPartInsertIndex(partIds, orphan.Key.PartId);
                partIds.Insert(orphanIndex, orphan.Key.PartId);
                parts.Insert(orphanIndex, orphanPart);
            }
        }
    }

    private bool TryConvergeAccumulatedText(
        OpenCodeMessagePart fetched,
        OpenCodeMessagePart live,
        (string MessageId, string PartId) key,
        out OpenCodeMessagePart merged,
        out bool clearAccumulator)
    {
        merged = fetched;
        clearAccumulator = false;
        if (!_liveTextDeltaAccumulators.TryGetValue(key, out var accumulator))
        {
            return false;
        }

        var fetchedText = fetched switch
        {
            OpenCodeTextMessagePart text => text.Text,
            OpenCodeReasoningMessagePart reasoning => reasoning.Text,
            _ => null,
        };
        var liveText = live switch
        {
            OpenCodeTextMessagePart text => text.Text,
            OpenCodeReasoningMessagePart reasoning => reasoning.Text,
            _ => null,
        };
        if (fetchedText is null || liveText is null || !string.Equals(liveText, accumulator.Value, StringComparison.Ordinal))
        {
            clearAccumulator = true;
            return false;
        }

        if (string.Equals(fetchedText, accumulator.Value, StringComparison.Ordinal))
        {
            clearAccumulator = true;
            return false;
        }

        if (fetchedText.StartsWith(accumulator.Base, StringComparison.Ordinal)
            && accumulator.Value.StartsWith(fetchedText, StringComparison.Ordinal))
        {
            merged = (fetched, live) switch
            {
                (OpenCodeTextMessagePart fetchedTextPart, OpenCodeTextMessagePart liveTextPart) =>
                    fetchedTextPart with { Text = liveTextPart.Text },
                (OpenCodeReasoningMessagePart fetchedReasoningPart, OpenCodeReasoningMessagePart liveReasoningPart) =>
                    fetchedReasoningPart with { Text = liveReasoningPart.Text },
                _ => live,
            };
            return true;
        }

        clearAccumulator = true;
        return false;
    }

    private void ApplyStagedTranscriptConvergenceMutations(TranscriptConvergenceMutations? mutations)
    {
        if (mutations is null)
        {
            return;
        }

        if (mutations.PromptState is { } promptState)
        {
            InstallPromptConvergenceState(promptState);
        }

        foreach (var messageId in mutations.RemovedMessageIds)
        {
            var transition = new TranscriptLifecycleTransition(
                TranscriptLifecycleTransitionKind.MessageRemoved,
                messageId,
                null,
                default);
            _ = ApplyTranscriptLifecycleTransition(ref _liveMessages, _livePartIdsByMessageId, transition);
            _ = ApplySelectedRegionLifecycleTransition(transition);
            MarkLiveMessageRemoved(messageId, publishRetirementSnapshot: false);
        }

        foreach (var key in mutations.RemovedPartKeys)
        {
            var transition = new TranscriptLifecycleTransition(
                TranscriptLifecycleTransitionKind.PartRemoved,
                key.MessageId,
                key.PartId,
                default);
            _ = ApplyTranscriptLifecycleTransition(ref _liveMessages, _livePartIdsByMessageId, transition);
            _ = ApplySelectedRegionLifecycleTransition(transition);
            ClearLivePartUpdateState(key.MessageId, key.PartId);
            MarkLivePartRemoved(key.MessageId, key.PartId);
        }

        foreach (var messageId in mutations.ClearedMessageUpdateIds)
        {
            ClearLiveMessageUpdateState(messageId);
        }

        foreach (var key in mutations.ClearedDeltaAccumulatorKeys)
        {
            _liveTextDeltaAccumulators.Remove(key);
        }

        ClearLiveMessageRemovalTombstones(
            mutations.ResurrectedMessageIds,
            publishRetirementSnapshot: false);
        foreach (var key in mutations.ResurrectedPartKeys)
        {
            ClearLivePartRemovalTombstone(key.MessageId, key.PartId);
        }
    }

    private PromptConvergenceState CapturePromptConvergenceState() => new(
        _activeSubmittedPromptTurn,
        _liveMessageUpdateRevisions,
        _livePartUpdateRevisionsByMessageId,
        _liveTextDeltaAccumulators,
        _optimisticRollbackMessageIds,
        _activePendingSubmittedPromptPreexistingMessageIds,
        _retiredSubmittedPromptSourceMessageIds,
        _activePendingSubmittedPromptProvisionalMessageId,
        _activePendingSubmittedPromptProvisionalPartIdsByIndex,
        _latestSubmittedPromptMessageId,
        _cancelledPromptMessageId);

    private void InstallPromptConvergenceState(PromptConvergenceState state)
    {
        _activeSubmittedPromptTurn = state.ActiveSubmittedPromptTurn;
        _liveMessageUpdateRevisions = state.LiveMessageUpdateRevisions;
        _livePartUpdateRevisionsByMessageId = state.LivePartUpdateRevisionsByMessageId;
        _liveTextDeltaAccumulators = state.LiveTextDeltaAccumulators;
        _optimisticRollbackMessageIds = state.OptimisticRollbackMessageIds;
        _activePendingSubmittedPromptPreexistingMessageIds = state.ActivePendingSubmittedPromptPreexistingMessageIds;
        _retiredSubmittedPromptSourceMessageIds = state.RetiredSubmittedPromptSourceMessageIds;
        _activePendingSubmittedPromptProvisionalMessageId = state.ActivePendingSubmittedPromptProvisionalMessageId;
        _activePendingSubmittedPromptProvisionalPartIdsByIndex = state.ActivePendingSubmittedPromptProvisionalPartIdsByIndex;
        _latestSubmittedPromptMessageId = state.LatestSubmittedPromptMessageId;
        _cancelledPromptMessageId = state.CancelledPromptMessageId;
    }

    private void PublishLiveTranscriptBaseline()
    {
        var currentMessages = GetCurrentSeamMessages(_liveMessages);
        var visibleRegions = ApplyCatalogVisibility(_residentCompactionRegions);
        TranscriptBaseline = TranscriptBaseline with
        {
            Regions = visibleRegions,
            CurrentRows = OpenCodeTerminalBoundedTranscriptProjector.Project(
                OpenCodeTranscriptSemanticClassifier.Classify(
                    currentMessages,
                    _livePartIdsByMessageId,
                    ResolveCurrentSemanticOwnerMarkerId(currentMessages, visibleRegions),
                    visibleRegions.LastOrDefault()?.SummaryMessageId,
                    _revertMessageId,
                    _revertPartId,
                    _knownExistingReplaySourceMessageIds
                        .Where(id => !_removedLiveMessageRevisions.ContainsKey(id))
                        .ToHashSet(StringComparer.Ordinal),
                    admitLiveCompaction: true)),
        };
    }

    private IReadOnlyList<OpenCodeMessage> GetCurrentSeamMessages(IReadOnlyList<OpenCodeMessage> messages)
    {
        var newestRegion = ApplyCatalogVisibility(_residentCompactionRegions).LastOrDefault();
        return newestRegion is null
            ? messages
            : messages
                .Where(message => IsAfterPhysicalPosition(message, newestRegion.MarkerCreatedAt, newestRegion.MarkerId))
                .ToArray();
    }

    private bool IsCurrentSeamMessage(OpenCodeMessage message) =>
        ApplyCatalogVisibility(_residentCompactionRegions).LastOrDefault() is not { } newestRegion
        || IsAfterPhysicalPosition(message, newestRegion.MarkerCreatedAt, newestRegion.MarkerId);

    private static bool IsAfterPhysicalPosition(
        OpenCodeMessage message,
        DateTimeOffset boundaryCreatedAt,
        string boundaryMessageId) =>
        ComparePhysicalPosition(message.CreatedAt, message.Id, boundaryCreatedAt, boundaryMessageId) > 0;

    private static int ComparePhysicalPosition(
        DateTimeOffset leftCreatedAt,
        string leftMessageId,
        DateTimeOffset rightCreatedAt,
        string rightMessageId)
    {
        var time = leftCreatedAt.CompareTo(rightCreatedAt);
        return time != 0 ? time : CompareUtf8Binary(leftMessageId, rightMessageId);
    }

    private static int CompareUtf8Binary(string left, string right)
    {
        var leftBytes = Encoding.UTF8.GetBytes(left);
        var rightBytes = Encoding.UTF8.GetBytes(right);
        var length = Math.Min(leftBytes.Length, rightBytes.Length);
        for (var index = 0; index < length; index++)
        {
            var order = leftBytes[index].CompareTo(rightBytes[index]);
            if (order != 0)
            {
                return order;
            }
        }

        return leftBytes.Length.CompareTo(rightBytes.Length);
    }

    private IReadOnlyList<OpenCodeCompactionRegionDescriptor> ApplyCatalogVisibility(
        IReadOnlyList<OpenCodeCompactionRegionDescriptor> regions) =>
        ApplyCatalogVisibility(regions, _revertMessageId, _revertMessagePosition);

    private static IReadOnlyList<OpenCodeCompactionRegionDescriptor> ApplyCatalogVisibility(
        IReadOnlyList<OpenCodeCompactionRegionDescriptor> regions,
        string? revertMessageId,
        TranscriptPhysicalPosition? revertMessagePosition) =>
        string.IsNullOrWhiteSpace(revertMessageId)
            ? regions
            : revertMessagePosition is null
                ? Array.Empty<OpenCodeCompactionRegionDescriptor>()
            : regions
                .Where(descriptor => ComparePhysicalPosition(
                    descriptor.MarkerCreatedAt,
                    descriptor.MarkerId,
                    revertMessagePosition.Value.CreatedAt,
                    revertMessagePosition.Value.MessageId) < 0)
                .ToArray();

    private void ApplyTranscriptVisibility()
    {
        TranscriptBaseline = TranscriptBaseline with { Regions = ApplyCatalogVisibility(_residentCompactionRegions) };
        PublishLiveTranscriptBaseline();
        long? hiddenDemandGeneration;
        lock (_transcriptAcquisitionSync)
        {
            hiddenDemandGeneration = _latestSelectedRegionDemand is { } demand
                && !TranscriptBaseline.Regions.Any(
                    descriptor => string.Equals(descriptor.MarkerId, demand.Descriptor.MarkerId, StringComparison.Ordinal))
                    ? demand.Generation
                    : null;
        }
        if (hiddenDemandGeneration is { } generation)
        {
            _ = RetireSelectedRegionDemand(generation);
        }
    }

    private void RebindOrRetireSelectedRegionDemandAfterCatalogChange()
    {
        LatestSelectedRegionDemand? retiredDemand = null;
        lock (_transcriptAcquisitionSync)
        {
            if (_latestSelectedRegionDemand is not { } demand)
            {
                return;
            }

            var canonical = TranscriptBaseline.Regions.FirstOrDefault(
                candidate => string.Equals(candidate.MarkerId, demand.Descriptor.MarkerId, StringComparison.Ordinal));
            if (canonical is null)
            {
                retiredDemand = demand;
                _latestSelectedRegionDemand = null;
                Interlocked.Increment(ref _selectedRegionGeneration);
                _selectedRegionCancellation?.Cancel();
                ClearSelectedRegionResidency();
                SelectedCompactionRegion = OpenCodeCompactionRegionBody.Empty;
            }
            else
            {
                var descriptorChanged = !Equals(demand.Descriptor, canonical);
                if (descriptorChanged && demand.Completion.Task.IsCompleted)
                {
                    demand = CreateLatestSelectedRegionDemand(canonical);
                }
                else
                {
                    demand = demand with { Descriptor = canonical };
                }
                _latestSelectedRegionDemand = demand;

                if (descriptorChanged)
                {
                    Interlocked.Increment(ref _selectedRegionGeneration);
                    _selectedRegionCancellation?.Cancel();
                    ClearSelectedRegionResidency();
                    SelectedCompactionRegion = new OpenCodeCompactionRegionBody(
                        canonical,
                        OpenCodeCompactionRegionBodyStatus.Loading,
                        Array.Empty<OpenCodeMessage>());
                }
                else if (SelectedCompactionRegion.Descriptor is not null)
                {
                    SelectedCompactionRegion = SelectedCompactionRegion with { Descriptor = canonical };
                }
            }
        }

        retiredDemand?.Completion.TrySetCanceled();
    }

    private Task<TranscriptBaselineAcquisitionResult> LoadTranscriptBaselineSnapshotAsync(CancellationToken cancellationToken) =>
        GetOrStartTranscriptBaselineAcquisitionAsync(SessionId, cancellationToken);

    private async Task<LiveMessageSnapshot> LoadTranscriptBaselineSnapshotCoreAsync(
        string expectedSessionId,
        CancellationToken cancellationToken)
    {
        var revertMessageId = _revertMessageId;
        var revertPartId = _revertPartId;
        var catalog = await LoadCompactionCatalogAsync(expectedSessionId, cancellationToken).ConfigureAwait(false);
        var revertPosition = _revertMessagePosition
            ?? ResolveKnownPhysicalPosition(revertMessageId, Array.Empty<OpenCodeMessage>(), catalog.Regions);
        long? revertPositionAttemptStartRevision = null;
        if (revertMessageId is { Length: > 0 } && revertPosition is null)
        {
            await AddActiveTranscriptExactIdentityAsync(revertMessageId, cancellationToken).ConfigureAwait(false);
            var exactResult = await TryLoadExactMessageAsync(
                expectedSessionId,
                revertMessageId,
                cancellationToken).ConfigureAwait(false);
            revertPositionAttemptStartRevision = exactResult.AttemptStartRevision;
            using var exact = exactResult.Document;
            if (exact is not null)
            {
                var parsed = ParseMessageWithPartIds(exact.RootElement, expectedSessionId);
                if (!string.Equals(parsed.Message.Id, revertMessageId, StringComparison.Ordinal))
                {
                    throw new InvalidDataException("OpenCode revert-boundary lookup returned a contradictory message identity.");
                }

                revertPosition = new TranscriptPhysicalPosition(parsed.Message.CreatedAt, parsed.Message.Id);
            }
        }

        var visibleRegions = ApplyCatalogVisibility(catalog.Regions, revertMessageId, revertPosition);
        var newestMarker = visibleRegions.LastOrDefault()?.MarkerId;
        var seam = await LoadCurrentSeamAsync(expectedSessionId, newestMarker, cancellationToken).ConfigureAwait(false);
        var currentMessages = seam.Select(static value => value.Message).ToArray();
        var duplicateMessageId = currentMessages
            .GroupBy(static message => message.Id, StringComparer.Ordinal)
            .FirstOrDefault(static group => group.Count() > 1)?.Key;
        if (duplicateMessageId is not null)
        {
            if (string.Equals(duplicateMessageId, visibleRegions.LastOrDefault()?.SummaryMessageId, StringComparison.Ordinal))
            {
                throw new InvalidDataException($"Transcript summary row {duplicateMessageId} did not occur exactly once in its completed compaction current seam.");
            }

            throw new InvalidDataException($"Transcript current seam returned duplicate message identity {duplicateMessageId}.");
        }
        var partIds = seam.ToDictionary(
            static item => item.Message.Id,
            static item => item.PartIds.ToList(),
            StringComparer.Ordinal);
        var replaySourceExistence = await VerifyReplaySourceExistenceAsync(
            expectedSessionId,
            currentMessages,
            cancellationToken).ConfigureAwait(false);
        var baseline = new OpenCodeTranscriptBaseline(visibleRegions)
        {
            CurrentRows = OpenCodeTerminalBoundedTranscriptProjector.Project(
                OpenCodeTranscriptSemanticClassifier.Classify(
                    currentMessages,
                    partIds,
                    ResolveCurrentSemanticOwnerMarkerId(currentMessages, visibleRegions),
                    visibleRegions.LastOrDefault()?.SummaryMessageId,
                    revertMessageId,
                    revertPartId,
                    replaySourceExistence.ExistingIds,
                    requireTopLevelSummary: visibleRegions.Count > 0,
                    admitLiveCompaction: true)),
        };
        return new LiveMessageSnapshot(
            currentMessages,
            partIds,
            Baseline: baseline,
            ExistingReplaySourceMessageIds: replaySourceExistence.ExistingIds,
            ReplaySourceAttemptStartRevisionsByMessageId: replaySourceExistence.AttemptStartRevisionsByMessageId,
            ResidentCompactionRegions: catalog.Regions,
            CompactionRegionEndCursorsByMarkerId: catalog.EndCursorsByMarkerId,
            RevertMessageId: revertMessageId,
            RevertPartId: revertPartId,
            RevertPosition: revertPosition,
            RevertPositionAttemptStartRevision: revertPositionAttemptStartRevision,
            RevertCaptured: true,
            AttemptStartRevisionsByMessageId: seam.ToDictionary(
                static item => item.Message.Id,
                static item => item.AttemptStartRevision,
                StringComparer.Ordinal));
    }

    private static TranscriptPhysicalPosition? ResolveKnownPhysicalPosition(
        string? messageId,
        IReadOnlyList<OpenCodeMessage> messages,
        IReadOnlyList<OpenCodeCompactionRegionDescriptor> regions)
    {
        if (messageId is not { Length: > 0 }) return null;
        var message = messages.FirstOrDefault(candidate => string.Equals(candidate.Id, messageId, StringComparison.Ordinal));
        if (message is not null) return new TranscriptPhysicalPosition(message.CreatedAt, message.Id);
        foreach (var region in regions)
        {
            if (string.Equals(region.StartMessageId, messageId, StringComparison.Ordinal))
            {
                return new TranscriptPhysicalPosition(region.StartCreatedAt, region.StartMessageId);
            }
            if (string.Equals(region.MarkerId, messageId, StringComparison.Ordinal))
            {
                return new TranscriptPhysicalPosition(region.MarkerCreatedAt, region.MarkerId);
            }
        }
        return null;
    }

    private static string? ResolveCurrentSemanticOwnerMarkerId(
        IReadOnlyList<OpenCodeMessage> messages,
        IReadOnlyList<OpenCodeCompactionRegionDescriptor> regions) =>
        regions.LastOrDefault()?.MarkerId
        ?? messages
            .SelectMany(static message => message.Parts.OfType<OpenCodeCompactionMessagePart>())
            .Select(static part => part.MarkerId)
            .LastOrDefault(static markerId => !string.IsNullOrWhiteSpace(markerId));

    private async Task<TranscriptBaselineAcquisitionResult> GetOrStartTranscriptBaselineAcquisitionAsync(
        string expectedSessionId,
        CancellationToken cancellationToken)
    {
        var requestedConnection = CaptureCurrentEventConnectionOwnership();
        while (true)
        {
            Task<TranscriptBaselineAcquisitionResult>? retiringBaseline = null;
            Task<TranscriptBaselineAcquisitionResult>? admittedBaseline = null;
            lock (_transcriptAcquisitionSync)
            {
                if (_baselineAcquisitionTask is not null)
                {
                    if (string.Equals(_baselineAcquisitionSessionId, expectedSessionId, StringComparison.Ordinal)
                        && _baselineConnectionOwnership == requestedConnection)
                    {
                        admittedBaseline = _baselineAcquisitionTask;
                    }
                    else
                    {
                        _baselineAcquisitionCancellation?.Cancel();
                        retiringBaseline = _baselineAcquisitionTask;
                    }
                }
                else
                {
                    if (_selectedRegionAcquisitionTask is not null)
                    {
                        Interlocked.Increment(ref _selectedRegionGeneration);
                        _selectedRegionCancellation?.Cancel();
                    }
                    var priorSelected = _selectedRegionAcquisitionTask ?? Task.CompletedTask;
                    var ownerCancellation = CancellationTokenSource.CreateLinkedTokenSource(_disposeCts.Token);
                    var completion = new TaskCompletionSource<TranscriptBaselineAcquisitionResult>(TaskCreationOptions.RunContinuationsAsynchronously);
                    var generation = ++_baselineAcquisitionGeneration;
                    _baselineAcquisitionTask = completion.Task;
                    _baselineAcquisitionSessionId = expectedSessionId;
                    _baselineAcquisitionCancellation = ownerCancellation;
                    _baselineConnectionOwnership = requestedConnection;
                    _ = RunTranscriptBaselineAcquisitionAsync(
                        completion,
                        priorSelected,
                        expectedSessionId,
                        generation,
                        requestedConnection,
                        ownerCancellation);
                    admittedBaseline = completion.Task;
                }
            }

            if (admittedBaseline is not null)
            {
                return await admittedBaseline.WaitAsync(cancellationToken).ConfigureAwait(false);
            }

            try
            {
                await retiringBaseline!.WaitAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
            }
            catch when (!cancellationToken.IsCancellationRequested)
            {
            }
            cancellationToken.ThrowIfCancellationRequested();
            requestedConnection = CaptureCurrentEventConnectionOwnership();
        }
    }

    private async Task RunTranscriptBaselineAcquisitionAsync(
        TaskCompletionSource<TranscriptBaselineAcquisitionResult> completion,
        Task priorSelected,
        string expectedSessionId,
        long generation,
        RuntimeEventConnectionOwnership connection,
        CancellationTokenSource ownerCancellation)
    {
        var cancellationToken = ownerCancellation.Token;
        var eventStateGeneration = 0L;
        var published = false;
        var demandPrepared = false;
        var demandRevision = 0L;
        var attemptStartRevision = 0L;
        var refreshGeneration = 0L;
        var scope = default(TranscriptAcquisitionScope);
        TranscriptBaselineAcquisitionResult? successfulResult = null;
        OperationCanceledException? cancellation = null;
        Exception? failure = null;
        var diagnosticMessagesBefore = Messages.Count;
        RecordDiagnosticRefresh(
            "start",
            OpenCodeSessionChangeKind.Transcript,
            diagnosticMessagesBefore,
            diagnosticMessagesBefore,
            null);
        try
        {
            await priorSelected.ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            while (true)
            {
                if (!demandPrepared)
                {
                    await _stateLock.WaitAsync(cancellationToken).ConfigureAwait(false);
                    try
                    {
                        EnsureCurrentEventConnectionOwnership(expectedSessionId, connection);
                        lock (_transcriptAcquisitionSync)
                        {
                            demandRevision = _transcriptBaselineDemandRevision;
                            scope = _transcriptCatalogDirty
                                ? TranscriptAcquisitionScope.CatalogRefresh(expectedSessionId)
                                : TranscriptAcquisitionScope.Baseline(expectedSessionId);
                            refreshGeneration = _refreshGeneration;
                            attemptStartRevision = _liveTranscriptRevision;
                            eventStateGeneration = BeginTranscriptAcquisitionEventState(
                                refreshGeneration,
                                scope,
                                attemptStartRevision);
                        }
                    }
                    finally
                    {
                        _stateLock.Release();
                    }
                }
                demandPrepared = false;

                var snapshot = await LoadTranscriptBaselineSnapshotCoreAsync(expectedSessionId, cancellationToken).ConfigureAwait(false);
                var superseded = false;
                var publicationChangeKind = OpenCodeSessionChangeKind.None;
                await _eventApplicationLock.WaitAsync(cancellationToken).ConfigureAwait(false);
                try
                {
                    await _stateLock.WaitAsync(cancellationToken).ConfigureAwait(false);
                    try
                    {
                        EnsureCurrentEventConnectionOwnership(expectedSessionId, connection);
                        lock (_transcriptAcquisitionSync)
                        {
                            if (generation != _baselineAcquisitionGeneration
                                || !ReferenceEquals(_baselineAcquisitionTask, completion.Task))
                            {
                                throw new OperationCanceledException("The transcript baseline acquisition owner retired before publication.");
                            }
                            if (demandRevision != _transcriptBaselineDemandRevision)
                            {
                                demandRevision = _transcriptBaselineDemandRevision;
                                scope = _transcriptCatalogDirty
                                    ? TranscriptAcquisitionScope.CatalogRefresh(expectedSessionId)
                                    : TranscriptAcquisitionScope.Baseline(expectedSessionId);
                                refreshGeneration = _refreshGeneration;
                                attemptStartRevision = _liveTranscriptRevision;
                                eventStateGeneration = ReplaceTranscriptAcquisitionEventState(
                                    eventStateGeneration,
                                    refreshGeneration,
                                    scope,
                                    attemptStartRevision);
                                demandPrepared = true;
                                superseded = true;
                            }
                            else
                            {
                                if (_refreshGeneration != refreshGeneration
                                    || !string.Equals(SessionId, expectedSessionId, StringComparison.Ordinal)
                                    || _activeTranscriptAcquisition?.Generation != eventStateGeneration)
                                {
                                    throw new OperationCanceledException("The transcript baseline belongs to a retired Runtime lifecycle.");
                                }

                                var authoritativeMessages = snapshot.Messages;
                                var before = BeginPublicStateCommitUnderLock();
                                var converged = ConvergeBaselineWithLiveState(snapshot, attemptStartRevision);
                                EndTranscriptAcquisitionEventState(eventStateGeneration);
                                eventStateGeneration = 0;
                                _liveMessages = converged.Messages;
                                _livePartIdsByMessageId = converged.PartIdsByMessageId;
                                _residentCompactionRegions = converged.ResidentCompactionRegions
                                    ?? converged.Baseline?.Regions
                                    ?? Array.Empty<OpenCodeCompactionRegionDescriptor>();
                                _compactionRegionEndCursorsByMarkerId = converged.CompactionRegionEndCursorsByMarkerId is null
                                    ? new Dictionary<string, string>(StringComparer.Ordinal)
                                    : new Dictionary<string, string>(converged.CompactionRegionEndCursorsByMarkerId, StringComparer.Ordinal);
                                _knownExistingReplaySourceMessageIds.Clear();
                                if (converged.ExistingReplaySourceMessageIds is { } replaySourceMessageIds)
                                {
                                    _knownExistingReplaySourceMessageIds.UnionWith(replaySourceMessageIds);
                                }
                                if (string.Equals(_revertMessageId, converged.RevertMessageId, StringComparison.Ordinal)
                                    && string.Equals(_revertPartId, converged.RevertPartId, StringComparison.Ordinal))
                                {
                                    _revertMessagePosition = converged.RevertPosition;
                                }
                                TranscriptBaseline = converged.Baseline ?? OpenCodeTranscriptBaseline.Empty;
                                _transcriptCatalogDirty = false;
                                RebindOrRetireSelectedRegionDemandAfterCatalogChange();
                                ApplyStagedTranscriptConvergenceMutations(converged.ConvergenceMutations);
                                _ = ObserveAuthoritativeStagedPromptBaselineLocked(
                                    authoritativeMessages,
                                    connection);
                                PublishPhysicalRetirementSnapshot();
                                RebuildCombinedState();
                                SetRouteState(RuntimeRoute.CompactionRecall, OpenCodeRuntimeRouteSupport.Supported);
                                publicationChangeKind |= CompletePublicStateCommitUnderLock(before);
                                snapshot = converged;
                                published = true;
                            }
                        }
                    }
                    finally
                    {
                        _stateLock.Release();
                    }

                    if (!superseded)
                    {
                        PublishCommittedProjectionChange(
                            publicationChangeKind,
                            connection,
                            expectedSessionId,
                            marksInitialBaselineCommitted: true);
                        EnsureCurrentEventConnectionOwnership(expectedSessionId, connection);
                        lock (_transcriptAcquisitionSync)
                        {
                            if (generation != _baselineAcquisitionGeneration
                                || !ReferenceEquals(_baselineAcquisitionTask, completion.Task))
                            {
                                throw new OperationCanceledException("The transcript baseline acquisition owner retired before notification.");
                            }
                        }
                        successfulResult = new TranscriptBaselineAcquisitionResult(
                            snapshot);
                    }
                }
                finally
                {
                    _eventApplicationLock.Release();
                }

                if (superseded)
                {
                    continue;
                }

                break;
            }
        }
        catch (OperationCanceledException exception)
        {
            cancellation = exception;
        }
        catch (Exception exception)
        {
            failure = exception;
        }
        finally
        {
            if (eventStateGeneration != 0)
            {
                await _stateLock.WaitAsync(CancellationToken.None).ConfigureAwait(false);
                try
                {
                    EndTranscriptAcquisitionEventState(eventStateGeneration);
                }
                finally
                {
                    _stateLock.Release();
                }
            }
            lock (_transcriptAcquisitionSync)
            {
                if (ReferenceEquals(_baselineAcquisitionTask, completion.Task))
                {
                    _baselineAcquisitionTask = null;
                    _baselineAcquisitionSessionId = null;
                    if (ReferenceEquals(_baselineAcquisitionCancellation, ownerCancellation))
                    {
                        _baselineAcquisitionCancellation = null;
                        _baselineConnectionOwnership = default;
                    }
                }
            }
            ownerCancellation.Dispose();
            if (published && successfulResult is not null)
            {
                if (IsCurrentEventConnectionOwnership(expectedSessionId, connection))
                {
                    CompleteMandatoryTranscriptBaseline();
                }
                try
                {
                    await ReevaluateLatestSelectedRegionDemandAsync(
                        CancellationToken.None,
                        connection,
                        expectedSessionId).ConfigureAwait(false);
                }
                catch (OperationCanceledException exception)
                {
                    successfulResult = null;
                    cancellation = exception;
                }
                catch (Exception exception)
                {
                    successfulResult = null;
                    failure = exception;
                }
            }
        }

        if (successfulResult is not null)
        {
            RecordDiagnosticRefresh(
                "complete",
                OpenCodeSessionChangeKind.Transcript,
                diagnosticMessagesBefore,
                Messages.Count,
                null);
            completion.TrySetResult(successfulResult);
        }
        else if (cancellation is not null)
        {
            RecordDiagnosticRefresh(
                "cancelled",
                OpenCodeSessionChangeKind.Transcript,
                diagnosticMessagesBefore,
                Messages.Count,
                null);
            completion.TrySetCanceled(cancellation.CancellationToken);
        }
        else if (failure is not null)
        {
            RecordDiagnosticRefresh(
                "failed",
                OpenCodeSessionChangeKind.Transcript,
                diagnosticMessagesBefore,
                Messages.Count,
                failure.Message);
            completion.TrySetException(failure);
        }
    }

    private void RetireTranscriptAcquisitionsForSessionChange()
    {
        Interlocked.Increment(ref _refreshGeneration);
        LatestSelectedRegionDemand? retiredDemand;
        lock (_transcriptAcquisitionSync)
        {
            _baselineAcquisitionGeneration++;
            _transcriptBaselineDemandRevision++;
            _transcriptCatalogDirty = false;
            _baselineAcquisitionCancellation?.Cancel();
            retiredDemand = _latestSelectedRegionDemand;
            _latestSelectedRegionDemand = null;
            Interlocked.Increment(ref _selectedRegionGeneration);
            _selectedRegionCancellation?.Cancel();
        }

        retiredDemand?.Completion.TrySetCanceled();

    }

    private void RetireTranscriptAcquisitionsForConnection(RuntimeEventConnectionOwnership connection)
    {
        lock (_transcriptAcquisitionSync)
        {
            if (_baselineConnectionOwnership == connection)
            {
                _baselineAcquisitionCancellation?.Cancel();
            }
            if (_selectedConnectionOwnership == connection)
            {
                Interlocked.Increment(ref _selectedRegionGeneration);
                _selectedRegionCancellation?.Cancel();
            }
        }
    }

    private bool MarkTranscriptBaselineRequired(bool retireSelectedRegion, bool mandatory = false)
    {
        lock (_transcriptAcquisitionSync)
        {
            _transcriptBaselineDemandRevision++;
            _transcriptCatalogDirty |= retireSelectedRegion;
            _mandatoryTranscriptBaselinePending |= mandatory;
            if (retireSelectedRegion)
            {
                Interlocked.Increment(ref _selectedRegionGeneration);
                ClearSelectedRegionResidency();
                if (_latestSelectedRegionDemand is { } demand)
                {
                    if (demand.Completion.Task.IsCompleted)
                    {
                        demand = CreateLatestSelectedRegionDemand(demand.Descriptor);
                        _latestSelectedRegionDemand = demand;
                    }
                    SelectedCompactionRegion = new OpenCodeCompactionRegionBody(
                        demand.Descriptor,
                        OpenCodeCompactionRegionBodyStatus.Loading,
                        Array.Empty<OpenCodeMessage>());
                }
                else
                {
                    SelectedCompactionRegion = OpenCodeCompactionRegionBody.Empty;
                }
            }
            else if (_selectedRegionAcquisitionTask is not null)
            {
                Interlocked.Increment(ref _selectedRegionGeneration);
            }
            _selectedRegionCancellation?.Cancel();
            return _baselineAcquisitionTask is null;
        }
    }

    private void SupersedeActiveTranscriptBaselineDemand()
    {
        lock (_transcriptAcquisitionSync)
        {
            if (_baselineAcquisitionTask is not null)
            {
                _transcriptBaselineDemandRevision++;
            }
        }
    }

    private void MarkMandatoryTranscriptBaselinePending()
    {
        lock (_transcriptAcquisitionSync)
        {
            _mandatoryTranscriptBaselinePending = true;
        }
    }

    private void CompleteMandatoryTranscriptBaseline()
    {
        lock (_transcriptAcquisitionSync)
        {
            _mandatoryTranscriptBaselinePending = false;
        }
    }

    private async Task<CompactionCatalogLoadResult> LoadCompactionCatalogAsync(
        string sessionId,
        CancellationToken cancellationToken)
    {
        var result = new List<OpenCodeCompactionRegionDescriptor>();
        var endCursors = new Dictionary<string, string>(StringComparer.Ordinal);
        var markerIds = new HashSet<string>(StringComparer.Ordinal);
        var startIds = new HashSet<string>(StringComparer.Ordinal);
        var summaryIds = new HashSet<string>(StringComparer.Ordinal);
        var endCursorValues = new HashSet<string>(StringComparer.Ordinal);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        OpenCodeCompactionRegionDescriptor? previousDescriptor = null;
        string? previousSummaryId = null;
        string? cursor = null;
        do
        {
            var path = $"/session/{Uri.EscapeDataString(sessionId)}/compaction";
            if (cursor is not null)
            {
                path += $"?cursor={Uri.EscapeDataString(cursor)}";
            }

            using var page = await SendIdempotentGetAsync(path, cancellationToken).ConfigureAwait(false);
            var root = page.RootElement;
            if (root.ValueKind != JsonValueKind.Object
                || !root.TryGetProperty("items", out var items)
                || items.ValueKind != JsonValueKind.Array
                || items.GetArrayLength() > 50)
            {
                throw new InvalidDataException("OpenCode compaction catalog returned an invalid fixed page.");
            }

            foreach (var item in items.EnumerateArray())
            {
                if (item.ValueKind != JsonValueKind.Object)
                {
                    throw new InvalidDataException("OpenCode compaction catalog returned a non-object descriptor.");
                }

                var parsed = ParseCompactionRegionDescriptor(item);
                if (!markerIds.Add(parsed.Descriptor.MarkerId)
                    || !startIds.Add(parsed.Descriptor.StartMessageId)
                    || !summaryIds.Add(parsed.Descriptor.SummaryMessageId)
                    || !endCursorValues.Add(parsed.EndExclusiveCursor)
                    || string.Equals(parsed.Descriptor.StartMessageId, parsed.Descriptor.MarkerId, StringComparison.Ordinal)
                    || string.Equals(parsed.Descriptor.StartMessageId, parsed.Descriptor.SummaryMessageId, StringComparison.Ordinal)
                    || string.Equals(parsed.Descriptor.MarkerId, parsed.Descriptor.SummaryMessageId, StringComparison.Ordinal)
                    || ComparePhysicalPosition(
                        parsed.Descriptor.StartCreatedAt,
                        parsed.Descriptor.StartMessageId,
                        parsed.Descriptor.MarkerCreatedAt,
                        parsed.Descriptor.MarkerId) >= 0
                    || previousDescriptor is not null
                    && ComparePhysicalPosition(
                        parsed.Descriptor.MarkerCreatedAt,
                        parsed.Descriptor.MarkerId,
                        previousDescriptor.MarkerCreatedAt,
                        previousDescriptor.MarkerId) <= 0
                    || !string.Equals(parsed.Descriptor.PrecedingSummaryMessageId, previousSummaryId, StringComparison.Ordinal))
                {
                    throw new InvalidDataException("OpenCode compaction catalog returned inconsistent or non-canonical descriptor boundaries.");
                }

                result.Add(parsed.Descriptor);
                endCursors.Add(parsed.Descriptor.MarkerId, parsed.EndExclusiveCursor);
                previousDescriptor = parsed.Descriptor;
                previousSummaryId = parsed.Descriptor.SummaryMessageId;
            }

            cursor = GetStrictOptionalString(root, "nextCursor");
            if (cursor is not null && items.GetArrayLength() != 50)
            {
                throw new InvalidDataException("OpenCode compaction catalog returned a short non-terminal page.");
            }
            if (cursor is not null && !seen.Add(cursor))
            {
                throw new InvalidDataException("OpenCode compaction catalog repeated an opaque cursor.");
            }
        }
        while (cursor is not null);

        return new CompactionCatalogLoadResult(
            new ReadOnlyCollection<OpenCodeCompactionRegionDescriptor>(result),
            endCursors);
    }

    private static ParsedCompactionRegionDescriptor ParseCompactionRegionDescriptor(JsonElement item)
    {
        static string Required(JsonElement value, string name) =>
            GetOptionalString(value, name) is { Length: > 0 } text
                ? text
                : throw new InvalidDataException($"OpenCode compaction descriptor omitted {name}.");
        static int Count(JsonElement value, string name) =>
            value.TryGetProperty(name, out var count) && count.TryGetInt32(out var parsed) && parsed >= 0
                ? parsed
                : throw new InvalidDataException($"OpenCode compaction descriptor returned invalid {name}.");
        static DateTimeOffset Time(JsonElement value, string name) =>
            value.TryGetProperty(name, out var time) && time.TryGetInt64(out var milliseconds)
                ? DateTimeOffset.FromUnixTimeMilliseconds(milliseconds)
                : throw new InvalidDataException($"OpenCode compaction descriptor returned invalid {name}.");

        var preview = Required(item, "summaryPreview");
        if (preview.Length > 80)
        {
            throw new InvalidDataException("OpenCode compaction descriptor preview exceeds 80 UTF-16 code units.");
        }

        var physicalMessageCount = Count(item, "physicalMessageCount");
        var semanticMessageCount = Count(item, "semanticMessageCount");
        if (physicalMessageCount == 0 || semanticMessageCount > physicalMessageCount)
        {
            throw new InvalidDataException("OpenCode compaction descriptor returned inconsistent message counts.");
        }

        return new ParsedCompactionRegionDescriptor(
            new OpenCodeCompactionRegionDescriptor(
                Required(item, "startMessageID"),
                Time(item, "startTimeCreated"),
                Required(item, "markerID"),
                Time(item, "markerTimeCreated"),
                physicalMessageCount,
                semanticMessageCount,
                Required(item, "summaryMessageID"),
                preview)
            {
                PrecedingSummaryMessageId = GetStrictOptionalString(item, "precedingSummaryMessageID"),
            },
            Required(item, "endExclusiveCursor"));
    }

    private static string? GetStrictOptionalString(JsonElement element, string propertyName)
    {
        if (!element.TryGetProperty(propertyName, out var value))
        {
            return null;
        }

        if (value.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(value.GetString()))
        {
            throw new InvalidDataException($"OpenCode compaction catalog returned an invalid {propertyName}.");
        }

        return value.GetString();
    }

    private async Task<IReadOnlyList<ParsedMessage>> LoadCurrentSeamAsync(
        string sessionId,
        string? markerId,
        CancellationToken cancellationToken)
    {
        var pages = new List<IReadOnlyList<ParsedMessage>>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        string? cursor = null;
        var foundMarker = markerId is null;
        while (true)
        {
            var page = await LoadMessagePageAsync(sessionId, cursor, cancellationToken).ConfigureAwait(false);
            pages.Add(page.Messages);
            if (markerId is not null && page.Messages.Any(item => string.Equals(item.Message.Id, markerId, StringComparison.Ordinal)))
            {
                foundMarker = true;
                break;
            }

            if (page.NextCursor is null)
            {
                break;
            }

            if (!seen.Add(page.NextCursor))
            {
                throw new InvalidDataException("OpenCode ordinary message pagination repeated an opaque cursor.");
            }

            cursor = page.NextCursor;
        }

        if (!foundMarker)
        {
            throw new InvalidDataException("OpenCode current-seam boundary marker is missing from ordinary messages.");
        }

        var ordered = pages.AsEnumerable().Reverse().SelectMany(static page => page).ToList();
        if (markerId is not null)
        {
            var markerIndex = ordered.FindIndex(item => string.Equals(item.Message.Id, markerId, StringComparison.Ordinal));
            ordered = ordered.Skip(markerIndex + 1).ToList();
        }

        return ordered;
    }

    private async Task<MessagePage> LoadMessagePageAsync(
        string sessionId,
        string? before,
        CancellationToken cancellationToken)
    {
        var path = $"/session/{Uri.EscapeDataString(sessionId)}/message?limit=50";
        if (before is not null)
        {
            path += $"&before={Uri.EscapeDataString(before)}";
        }

        var (document, nextCursor, attemptStartRevision) = await SendIdempotentGetWithCursorAsync(path, cancellationToken).ConfigureAwait(false);
        using (document)
        {
            if (document.RootElement.ValueKind != JsonValueKind.Array || document.RootElement.GetArrayLength() > 50)
            {
                throw new InvalidDataException("OpenCode ordinary message route returned an invalid fixed page.");
            }

            return new MessagePage(
                document.RootElement.EnumerateArray()
                    .Select(element => ParseMessageWithPartIds(element, sessionId))
                    .Select(message => message with { AttemptStartRevision = attemptStartRevision })
                    .ToArray(),
                nextCursor);
        }
    }

    private async Task<JsonDocument> SendIdempotentGetAsync(string path, CancellationToken cancellationToken)
    {
        var result = await SendIdempotentGetCoreAsync(
            path,
            TranscriptGetOperation.CompactionCatalog,
            allowNotFound: false,
            cancellationToken).ConfigureAwait(false);
        return result.Document!;
    }

    private async Task<OptionalExactMessageResult> TryLoadExactMessageAsync(
        string sessionId,
        string messageId,
        CancellationToken cancellationToken)
    {
        var path = $"/session/{Uri.EscapeDataString(sessionId)}/message/{Uri.EscapeDataString(messageId)}";
        var result = await SendIdempotentGetCoreAsync(
            path,
            TranscriptGetOperation.ExactMessage,
            allowNotFound: true,
            cancellationToken).ConfigureAwait(false);
        return new OptionalExactMessageResult(messageId, result.Document, result.AttemptStartRevision);
    }

    private async Task<(JsonDocument Document, long AttemptStartRevision)> SendIdempotentGetWithAttemptAsync(
        string path,
        CancellationToken cancellationToken)
    {
        var result = await SendIdempotentGetCoreAsync(
            path,
            TranscriptGetOperation.ExactMessage,
            allowNotFound: false,
            cancellationToken).ConfigureAwait(false);
        return (result.Document!, result.AttemptStartRevision);
    }

    private async Task<(JsonDocument Document, string? NextCursor, long AttemptStartRevision)> SendIdempotentGetWithCursorAsync(
        string path,
        CancellationToken cancellationToken)
    {
        var result = await SendIdempotentGetCoreAsync(
            path,
            TranscriptGetOperation.OrdinaryMessagePage,
            allowNotFound: false,
            cancellationToken).ConfigureAwait(false);
        return (result.Document!, result.NextCursor, result.AttemptStartRevision);
    }

    private async Task<(JsonDocument? Document, string? NextCursor, long AttemptStartRevision)> SendIdempotentGetCoreAsync(
        string path,
        TranscriptGetOperation operation,
        bool allowNotFound,
        CancellationToken cancellationToken)
    {
        using var deadline = new CancellationTokenSource(TranscriptGetRetryPolicy.AggregateDeadline);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(
            cancellationToken,
            _disposeCts.Token,
            deadline.Token);
        for (var attempt = 1; ; attempt++)
        {
            var attemptStartRevision = Interlocked.Read(ref _liveTranscriptRevision);
            try
            {
                EnsureServerLeaseRunning();
                using var request = new HttpRequestMessage(HttpMethod.Get, path);
                using var response = await _httpClient!
                    .SendAsync(request, HttpCompletionOption.ResponseHeadersRead, linked.Token)
                    .ConfigureAwait(false);
                EnsureNoRedirect(_httpClient, request, response);
                if (allowNotFound && response.StatusCode == HttpStatusCode.NotFound)
                {
                    return (null, null, attemptStartRevision);
                }

                await EnsureSuccessAsync(response, linked.Token).ConfigureAwait(false);
                var document = _acquisitionKind == OpenCodeRuntimeAcquisitionKind.BuiltInCurrentRid
                    && operation is TranscriptGetOperation.OrdinaryMessagePage or TranscriptGetOperation.ExactMessage
                        ? await ReadCompleteSelectedSidecarTranscriptDocumentAsync(response, linked.Token).ConfigureAwait(false)
                        : await ReadBoundedDocumentAsync(response, Facts8M, linked.Token).ConfigureAwait(false);
                try
                {
                    string? nextCursor = null;
                    if (operation == TranscriptGetOperation.OrdinaryMessagePage)
                    {
                        nextCursor = response.Headers.TryGetValues("X-Next-Cursor", out var values)
                            ? values.SingleOrDefault()
                            : null;
                        if (nextCursor is not null && string.IsNullOrWhiteSpace(nextCursor))
                        {
                            throw new InvalidDataException("OpenCode transcript page returned an invalid continuation cursor.");
                        }
                    }

                    return (document, nextCursor, attemptStartRevision);
                }
                catch
                {
                    document.Dispose();
                    throw;
                }
            }
            catch (Exception exception) when (
                !linked.IsCancellationRequested
                && TranscriptGetRetryPolicy.ShouldRetry(exception, attempt))
            {
                await Task.Delay(TranscriptGetRetryPolicy.Delays[attempt - 1], _timeProvider, linked.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException exception) when (
                deadline.IsCancellationRequested
                && !cancellationToken.IsCancellationRequested
                && !_disposeCts.IsCancellationRequested)
            {
                throw new TimeoutException("OpenCode transcript GET exceeded the aggregate 30 second deadline.", exception);
            }
        }
    }

    public void AttachTranscriptPresentation(object owner)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(owner);
        lock (_transcriptPresentationSync)
        {
            if (_transcriptPresentationOwner is not null && !ReferenceEquals(_transcriptPresentationOwner, owner))
            {
                throw new InvalidOperationException("One OpenCode Runtime session supports only one attached transcript presentation owner.");
            }

            _transcriptPresentationOwner = owner;
        }
    }

    public void DetachTranscriptPresentation(object owner)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(owner);
        _stateLock.Wait();
        OpenCodeSessionChangeKind changeKind;
        try
        {
            var commit = MutatePublicStateUnderLock(() =>
            {
                lock (_transcriptPresentationSync)
                {
                    if (ReferenceEquals(_transcriptPresentationOwner, owner))
                    {
                        _transcriptPresentationOwner = null;
                        _ = RetireSelectedRegionDemand();
                    }
                }
                return true;
            });
            changeKind = commit.ChangeKind;
        }
        finally
        {
            _stateLock.Release();
        }
        PublishCommittedProjectionChange(changeKind);
    }

    private Task RetireSelectedRegionDemand(long? expectedDemandGeneration = null)
    {
        LatestSelectedRegionDemand? retiredDemand;
        Task ownerDrain;
        lock (_transcriptAcquisitionSync)
        {
            if (expectedDemandGeneration is { } expected
                && _latestSelectedRegionDemand?.Generation != expected)
            {
                return Task.CompletedTask;
            }

            ownerDrain = _selectedRegionAcquisitionTask ?? Task.CompletedTask;
            Interlocked.Increment(ref _selectedRegionGeneration);
            retiredDemand = _latestSelectedRegionDemand;
            _latestSelectedRegionDemand = null;
            _selectedRegionCancellation?.Cancel();
            ClearSelectedRegionResidency();
            SelectedCompactionRegion = OpenCodeCompactionRegionBody.Empty;
        }

        retiredDemand?.Completion.TrySetCanceled();
        return ownerDrain;
    }

    private void RetireTranscriptPresentationForSessionChange()
    {
        lock (_transcriptPresentationSync)
        {
            _transcriptPresentationOwner = null;
        }

        _ = RetireSelectedRegionDemand();
    }

    private void RetireTranscriptPresentationForDisposal()
    {
        RetireTranscriptAcquisitionsForSessionChange();
        lock (_transcriptPresentationSync)
        {
            _transcriptPresentationOwner = null;
        }
    }

    private void ClearSelectedRegionResidency()
    {
        _selectedRegionResidentMessages = Array.Empty<OpenCodeMessage>();
        _selectedRegionPartIdsByMessageId = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        _selectedRegionResidentOwnerMessageIds = new HashSet<string>(StringComparer.Ordinal);
        _selectedRegionPredecessorMessages = Array.Empty<OpenCodeMessage>();
        _selectedRegionPredecessorPartIdsByMessageId = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        _selectedRegionPredecessorOwnerMessageIds = new HashSet<string>(StringComparer.Ordinal);
        _selectedRegionExistingReplaySourceIds = new HashSet<string>(StringComparer.Ordinal);
    }

    private bool ApplyTranscriptLifecycleTransition(
        ref IReadOnlyList<OpenCodeMessage> messages,
        Dictionary<string, List<string>> partIdsByMessageId,
        TranscriptLifecycleTransition transition)
    {
        var messageIndex = messages.ToList().FindIndex(message => string.Equals(message.Id, transition.MessageId, StringComparison.Ordinal));
        if (transition.Kind == TranscriptLifecycleTransitionKind.MessageRemoved)
        {
            if (messageIndex < 0) return false;
            var next = messages.ToList();
            next.RemoveAt(messageIndex);
            messages = next.ToArray();
            partIdsByMessageId.Remove(transition.MessageId);
            return true;
        }

        if (transition.Kind == TranscriptLifecycleTransitionKind.MessageUpdated)
        {
            if (messageIndex < 0)
            {
                var added = messages.ToList();
                added.Add(ParseMessageInfo(transition.Value, Array.Empty<OpenCodeMessagePart>()));
                added.Sort(static (left, right) => ComparePhysicalPosition(
                    left.CreatedAt,
                    left.Id,
                    right.CreatedAt,
                    right.Id));
                messages = added.ToArray();
                partIdsByMessageId[transition.MessageId] = [];
                return true;
            }

            var updatedMessages = messages.ToArray();
            var existingMessage = updatedMessages[messageIndex];
            var updatedMessage = ParseMessageInfo(transition.Value, existingMessage.Parts);
            var diagnostics = existingMessage.Diagnostics
                .Where(static diagnostic => !string.Equals(diagnostic.Key, "finish", StringComparison.Ordinal))
                .Concat(updatedMessage.Diagnostics)
                .ToList();
            updatedMessages[messageIndex] = updatedMessage with
            {
                Diagnostics = new ReadOnlyCollection<OpenCodeDiagnosticItem>(diagnostics),
            };
            messages = updatedMessages;
            return true;
        }

        if (messageIndex < 0) return false;
        var resident = messages.ToArray();
        var message = resident[messageIndex];
        if (transition.PartId is not { Length: > 0 } partId) return false;
        var partIds = partIdsByMessageId.TryGetValue(transition.MessageId, out var knownPartIds)
            ? knownPartIds.ToList()
            : Enumerable.Range(0, message.Parts.Count).Select(index => index.ToString(System.Globalization.CultureInfo.InvariantCulture)).ToList();
        var parts = message.Parts.ToList();
        var partIndex = partIds.FindIndex(id => string.Equals(id, partId, StringComparison.Ordinal));
        switch (transition.Kind)
        {
            case TranscriptLifecycleTransitionKind.PartUpdated:
                if (!TryParseMessagePart(transition.Value, GetDefaultTextFormat(message.Role), transition.MessageId, out var part)) return false;
                if (partIndex >= 0 && partIndex < parts.Count) parts[partIndex] = part;
                else
                {
                    partIndex = GetPartInsertIndex(partIds, partId);
                    partIds.Insert(partIndex, partId);
                    parts.Insert(partIndex, part);
                }
                break;
            case TranscriptLifecycleTransitionKind.PartRemoved:
                if (partIndex < 0 || partIndex >= parts.Count) return false;
                partIds.RemoveAt(partIndex);
                parts.RemoveAt(partIndex);
                break;
            case TranscriptLifecycleTransitionKind.TextDelta:
                if (partIndex < 0 || partIndex >= parts.Count || transition.Delta is null) return false;
                parts[partIndex] = parts[partIndex] switch
                {
                    OpenCodeTextMessagePart text => text with { Text = text.Text + transition.Delta },
                    OpenCodeReasoningMessagePart reasoning => reasoning with { Text = reasoning.Text + transition.Delta },
                    _ => parts[partIndex],
                };
                if (ReferenceEquals(parts[partIndex], message.Parts[partIndex])) return false;
                break;
            default:
                return false;
        }

        resident[messageIndex] = message with { Parts = new ReadOnlyCollection<OpenCodeMessagePart>(parts) };
        messages = resident;
        partIdsByMessageId[transition.MessageId] = partIds;
        return true;
    }

    private bool IsSelectedRegionOwnerMessageId(string messageId)
    {
        return _selectedRegionResidentOwnerMessageIds.Contains(messageId)
            || _selectedRegionPredecessorOwnerMessageIds.Contains(messageId);
    }

    private bool ApplySelectedRegionLifecycleTransition(TranscriptLifecycleTransition transition)
    {
        if (_selectedRegionResidentOwnerMessageIds.Contains(transition.MessageId))
        {
            return ApplyTranscriptLifecycleTransition(
                ref _selectedRegionResidentMessages,
                _selectedRegionPartIdsByMessageId,
                transition);
        }

        return _selectedRegionPredecessorOwnerMessageIds.Contains(transition.MessageId)
            && ApplyTranscriptLifecycleTransition(
                ref _selectedRegionPredecessorMessages,
                _selectedRegionPredecessorPartIdsByMessageId,
                transition);
    }

    private string? GetSelectedRegionResidentPartText(string messageId, string partId)
    {
        if (_selectedRegionResidentOwnerMessageIds.Contains(messageId))
        {
            return GetResidentPartText(
                _selectedRegionResidentMessages,
                _selectedRegionPartIdsByMessageId,
                messageId,
                partId);
        }

        return GetResidentPartText(
            _selectedRegionPredecessorMessages,
            _selectedRegionPredecessorPartIdsByMessageId,
            messageId,
            partId);
    }

    private static string? GetResidentPartText(
        IReadOnlyList<OpenCodeMessage> messages,
        IReadOnlyDictionary<string, List<string>> partIdsByMessageId,
        string messageId,
        string partId)
    {
        var message = messages.FirstOrDefault(candidate => string.Equals(candidate.Id, messageId, StringComparison.Ordinal));
        if (message is null || !partIdsByMessageId.TryGetValue(messageId, out var partIds)) return null;
        var index = partIds.FindIndex(id => string.Equals(id, partId, StringComparison.Ordinal));
        return index < 0 || index >= message.Parts.Count
            ? null
            : message.Parts[index] switch
            {
                OpenCodeTextMessagePart text => text.Text,
                OpenCodeReasoningMessagePart reasoning => reasoning.Text,
                _ => null,
            };
    }

    private void PublishSelectedRegionResidency()
    {
        if (SelectedCompactionRegion.Descriptor is not { } descriptor)
        {
            return;
        }

        var descriptorIndex = TranscriptBaseline.Regions.ToList().IndexOf(descriptor);
        if (descriptorIndex < 0
            || _selectedRegionResidentMessages.Count != descriptor.PhysicalMessageCount)
        {
            SelectedCompactionRegion = new OpenCodeCompactionRegionBody(
                descriptor,
                OpenCodeCompactionRegionBodyStatus.Loading,
                Array.Empty<OpenCodeMessage>());
            return;
        }
        var ownerMarkerId = descriptorIndex > 0 ? TranscriptBaseline.Regions[descriptorIndex - 1].MarkerId : null;
        var rows = OpenCodeTranscriptSemanticClassifier.Classify(
            _selectedRegionResidentMessages,
            _selectedRegionPartIdsByMessageId,
            ownerMarkerId,
            null,
            _revertMessageId,
            _revertPartId,
            _selectedRegionExistingReplaySourceIds,
            missingRevertBoundaryHidesAll: false);
        if (rows.Count != descriptor.SemanticMessageCount)
        {
            SelectedCompactionRegion = new OpenCodeCompactionRegionBody(
                descriptor,
                OpenCodeCompactionRegionBodyStatus.Loading,
                Array.Empty<OpenCodeMessage>());
            return;
        }
        var precedingMessage = _selectedRegionPredecessorMessages.SingleOrDefault();
        var precedingRow = precedingMessage is not null
            && OpenCodeTranscriptSemanticClassifier.ApplyVisibility(
                [precedingMessage],
                _selectedRegionPredecessorPartIdsByMessageId,
                _revertMessageId,
                _revertPartId,
                missingRevertBoundaryHidesAll: false).Count == 1
                ? OpenCodeTranscriptSemanticClassifier.PrecedingSummary(precedingMessage)
                : null;
        SelectedCompactionRegion = SelectedCompactionRegion with
        {
            Status = OpenCodeCompactionRegionBodyStatus.Complete,
            Messages = OpenCodeTranscriptSemanticClassifier.ApplyVisibility(
                _selectedRegionResidentMessages,
                _selectedRegionPartIdsByMessageId,
                _revertMessageId,
                _revertPartId,
                missingRevertBoundaryHidesAll: false),
            Rows = rows,
            PrecedingSummaryRow = precedingRow,
        };
    }

    public async Task SelectCompactionRegionAsync(
        OpenCodeCompactionRegionDescriptor? descriptor,
        CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();
        if (descriptor is null)
        {
            var retirement = await MutatePublicStateAsync(
                () => RetireSelectedRegionDemand(),
                cancellationToken).ConfigureAwait(false);
            PublishCommittedProjectionChange(retirement.ChangeKind);
            return;
        }

        lock (_transcriptPresentationSync)
        {
            if (_transcriptPresentationOwner is null)
            {
                throw new InvalidOperationException("Compaction-region demand requires a live transcript presentation attachment.");
            }
        }

        var selectionCommit = await MutatePublicStateAsync(
            () =>
            {
            LatestSelectedRegionDemand? supersededDemand = null;
            Task demandCompletion;
            lock (_transcriptAcquisitionSync)
            {
            var canonical = TranscriptBaseline.Regions.FirstOrDefault(
                candidate => string.Equals(candidate.MarkerId, descriptor.MarkerId, StringComparison.Ordinal));
            if (canonical is null)
            {
                throw new InvalidOperationException("The selected compaction region is not present in the current catalog.");
            }

            LatestSelectedRegionDemand demand;
            if (_latestSelectedRegionDemand is { } existing
                && string.Equals(existing.Descriptor.MarkerId, canonical.MarkerId, StringComparison.Ordinal))
            {
                demand = existing with { Descriptor = canonical };
                _latestSelectedRegionDemand = demand;
            }
            else
            {
                supersededDemand = _latestSelectedRegionDemand;
                demand = CreateLatestSelectedRegionDemand(canonical);
                _latestSelectedRegionDemand = demand;
                Interlocked.Increment(ref _selectedRegionGeneration);
                _selectedRegionCancellation?.Cancel();
                ClearSelectedRegionResidency();
                SelectedCompactionRegion = new OpenCodeCompactionRegionBody(
                    canonical,
                    OpenCodeCompactionRegionBodyStatus.Loading,
                    Array.Empty<OpenCodeMessage>());
            }

            demandCompletion = demand.Completion.Task;
            if (_baselineAcquisitionTask is null
                && !_mandatoryTranscriptBaselinePending
                && !_transcriptCatalogDirty
                && _selectedRegionAcquisitionTask is null
                && !demandCompletion.IsCompleted)
            {
                StartSelectedRegionAcquisitionLocked(demand);
            }
            }
            supersededDemand?.Completion.TrySetCanceled();
            return demandCompletion;
            },
            cancellationToken).ConfigureAwait(false);
        var demandCompletion = selectionCommit.Result;
        PublishCommittedProjectionChange(selectionCommit.ChangeKind);
        await demandCompletion.WaitAsync(cancellationToken).ConfigureAwait(false);
    }

    private LatestSelectedRegionDemand CreateLatestSelectedRegionDemand(
        OpenCodeCompactionRegionDescriptor descriptor) =>
        new(
            descriptor,
            ++_selectedRegionDemandGeneration,
            new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously));

    private bool StartSelectedRegionAcquisitionLocked(LatestSelectedRegionDemand demand)
    {
        if (_selectedRegionAcquisitionTask is not null
            || demand.Completion.Task.IsCompleted
            || !ReferenceEquals(_latestSelectedRegionDemand, demand))
        {
            return false;
        }

        RuntimeEventConnectionOwnership connection;
        try
        {
            connection = CaptureCurrentEventConnectionOwnership();
        }
        catch (OperationCanceledException)
        {
            return false;
        }

        var generation = Interlocked.Increment(ref _selectedRegionGeneration);
        _selectedRegionCancellation?.Dispose();
        var selectionCancellation = CancellationTokenSource.CreateLinkedTokenSource(_disposeCts.Token);
        _selectedConnectionOwnership = connection;
        _selectedRegionCancellation = selectionCancellation;
        ClearSelectedRegionResidency();
        SelectedCompactionRegion = new OpenCodeCompactionRegionBody(
            demand.Descriptor,
            OpenCodeCompactionRegionBodyStatus.Loading,
            Array.Empty<OpenCodeMessage>());
        var ownerCompletion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _selectedRegionAcquisitionTask = ownerCompletion.Task;
        _presentationDrainTask = ownerCompletion.Task;
        _ = RunSelectedRegionAcquisitionAsync(
            ownerCompletion,
            demand.Descriptor,
            demand.Generation,
            generation,
            connection,
            selectionCancellation);
        return true;
    }

    private async Task RunSelectedRegionAcquisitionAsync(
        TaskCompletionSource ownerCompletion,
        OpenCodeCompactionRegionDescriptor descriptor,
        long demandGeneration,
        long ownerGeneration,
        RuntimeEventConnectionOwnership connection,
        CancellationTokenSource selectionCancellation)
    {
        var eventStateGeneration = 0L;
        LatestSelectedRegionDemand? demandToSettle = null;
        try
        {
            long attemptStartRevision;
            await _stateLock.WaitAsync(selectionCancellation.Token).ConfigureAwait(false);
            try
            {
                EnsureCurrentEventConnectionOwnership(SessionId, connection);
                attemptStartRevision = _liveTranscriptRevision;
                eventStateGeneration = BeginTranscriptAcquisitionEventState(
                    _refreshGeneration,
                    TranscriptAcquisitionScope.Region(SessionId, descriptor.MarkerId),
                    attemptStartRevision);
            }
            finally
            {
                _stateLock.Release();
            }

            var loaded = await LoadCompactionRegionBodyAsync(descriptor, selectionCancellation.Token).ConfigureAwait(false);
            await _eventApplicationLock.WaitAsync(selectionCancellation.Token).ConfigureAwait(false);
            try
            {
                var publicationChangeKind = OpenCodeSessionChangeKind.None;
                await _stateLock.WaitAsync(selectionCancellation.Token).ConfigureAwait(false);
                try
                {
                    EnsureCurrentEventConnectionOwnership(SessionId, connection);
                    var before = BeginPublicStateCommitUnderLock();
                    LatestSelectedRegionDemand demand;
                    lock (_transcriptAcquisitionSync)
                    {
                        if (ownerGeneration != Interlocked.Read(ref _selectedRegionGeneration)
                            || !ReferenceEquals(_selectedRegionAcquisitionTask, ownerCompletion.Task)
                            || _latestSelectedRegionDemand is not { } currentDemand
                            || currentDemand.Generation != demandGeneration
                            || !string.Equals(currentDemand.Descriptor.MarkerId, descriptor.MarkerId, StringComparison.Ordinal)
                            || currentDemand.Completion.Task.IsCompleted)
                        {
                            throw new OperationCanceledException("The selected-region acquisition owner no longer matches the latest retained demand.");
                        }
                        demand = currentDemand;
                    }

                    if (_activeTranscriptAcquisition is not { Generation: var activeGeneration, OwnerGeneration: var acquisitionOwnerGeneration }
                        || activeGeneration != eventStateGeneration
                        || acquisitionOwnerGeneration != _refreshGeneration
                        || !TranscriptBaseline.Regions.Any(
                            candidate => string.Equals(candidate.MarkerId, demand.Descriptor.MarkerId, StringComparison.Ordinal)))
                    {
                        throw new OperationCanceledException("The selected-region acquisition owner retired before publication.");
                    }

                    var existingReplaySourceIds = ApplyReplaySourceCurrentStatePrecedence(
                        loaded.ExistingReplaySourceIds,
                        loaded.ReplaySourceAttemptStartRevisionsByMessageId);
                    var selectedIds = loaded.Body.Messages
                        .Select(static message => message.Id)
                        .ToHashSet(StringComparer.Ordinal);
                    var selected = ConvergeBaselineWithLiveState(
                        new LiveMessageSnapshot(
                            loaded.Body.Messages,
                            loaded.PartIdsByMessageId,
                            AttemptStartRevisionsByMessageId: loaded.AttemptStartRevisionsByMessageId),
                        attemptStartRevision,
                        selectedIds,
                        message => ComparePhysicalPosition(
                                message.CreatedAt,
                                message.Id,
                                descriptor.StartCreatedAt,
                                descriptor.StartMessageId) >= 0
                            && ComparePhysicalPosition(
                                message.CreatedAt,
                                message.Id,
                                descriptor.MarkerCreatedAt,
                                descriptor.MarkerId) < 0);
                    if (selected.Messages.Count != descriptor.PhysicalMessageCount)
                    {
                        throw new InvalidDataException("Compaction region physical count changed before publication.");
                    }

                    var preceding = loaded.PrecedingSummary;
                    LiveMessageSnapshot? convergedPreceding = null;
                    if (preceding is not null)
                    {
                        convergedPreceding = ConvergeBaselineWithLiveState(
                            new LiveMessageSnapshot(
                                [preceding.Message],
                                new Dictionary<string, List<string>>(StringComparer.Ordinal)
                                {
                                    [preceding.Message.Id] = preceding.PartIds.ToList(),
                                },
                                AttemptStartRevisionsByMessageId: new Dictionary<string, long>(StringComparer.Ordinal)
                                {
                                    [preceding.Message.Id] = preceding.AttemptStartRevision,
                                }),
                            attemptStartRevision,
                            new HashSet<string>(StringComparer.Ordinal) { preceding.Message.Id });
                        preceding = convergedPreceding.Messages.SingleOrDefault() is { } message
                            ? preceding with { Message = message }
                            : null;
                    }

                    var descriptorIndex = TranscriptBaseline.Regions.ToList().IndexOf(demand.Descriptor);
                    if (descriptorIndex < 0)
                    {
                        throw new InvalidDataException("Compaction region is no longer present in the current catalog.");
                    }

                    var ownerMarkerId = descriptorIndex > 0
                        ? TranscriptBaseline.Regions[descriptorIndex - 1].MarkerId
                        : null;
                    ValidatePrecedingSummary(
                        demand.Descriptor,
                        descriptorIndex > 0 ? TranscriptBaseline.Regions[descriptorIndex - 1] : null,
                        preceding?.Message);
                    var rows = OpenCodeTranscriptSemanticClassifier.Classify(
                        selected.Messages,
                        selected.PartIdsByMessageId,
                        ownerMarkerId,
                        null,
                        _revertMessageId,
                        _revertPartId,
                        existingReplaySourceIds,
                        missingRevertBoundaryHidesAll: false);
                    if (rows.Count != demand.Descriptor.SemanticMessageCount)
                    {
                        throw new InvalidDataException("Compaction region semantic count does not match its classified body.");
                    }

                    var precedingRow = preceding is not null
                        && OpenCodeTranscriptSemanticClassifier.ApplyVisibility(
                            [preceding.Message],
                            new Dictionary<string, List<string>>(StringComparer.Ordinal)
                            {
                                [preceding.Message.Id] = preceding.PartIds.ToList(),
                            },
                            _revertMessageId,
                            _revertPartId,
                            missingRevertBoundaryHidesAll: false).Count == 1
                            ? OpenCodeTranscriptSemanticClassifier.PrecedingSummary(preceding.Message)
                            : null;

                    _selectedRegionResidentMessages = selected.Messages;
                    _selectedRegionPartIdsByMessageId = selected.PartIdsByMessageId.ToDictionary(
                        static pair => pair.Key,
                        static pair => pair.Value.ToList(),
                        StringComparer.Ordinal);
                    _selectedRegionResidentOwnerMessageIds = selected.Messages
                        .Select(static message => message.Id)
                        .ToHashSet(StringComparer.Ordinal);
                    _selectedRegionPredecessorMessages = preceding is null
                        ? Array.Empty<OpenCodeMessage>()
                        : [preceding.Message];
                    _selectedRegionPredecessorPartIdsByMessageId = preceding is null
                        ? new Dictionary<string, List<string>>(StringComparer.Ordinal)
                        : new Dictionary<string, List<string>>(StringComparer.Ordinal)
                        {
                            [preceding.Message.Id] = preceding.PartIds.ToList(),
                        };
                    _selectedRegionPredecessorOwnerMessageIds = preceding is null
                        ? new HashSet<string>(StringComparer.Ordinal)
                        : new HashSet<string>(StringComparer.Ordinal) { preceding.Message.Id };
                    _selectedRegionExistingReplaySourceIds = existingReplaySourceIds;
                    SelectedCompactionRegion = loaded.Body with
                    {
                        Descriptor = demand.Descriptor,
                        Messages = OpenCodeTranscriptSemanticClassifier.ApplyVisibility(
                            selected.Messages,
                            selected.PartIdsByMessageId,
                            _revertMessageId,
                            _revertPartId,
                            missingRevertBoundaryHidesAll: false),
                        Rows = rows,
                        PrecedingSummaryRow = precedingRow,
                    };

                    ApplyStagedTranscriptConvergenceMutations(
                        TranscriptConvergenceMutations.Combine(
                            selected.ConvergenceMutations,
                            convergedPreceding?.ConvergenceMutations));
                    PublishPhysicalRetirementSnapshot();

                    EndTranscriptAcquisitionEventState(eventStateGeneration);
                    eventStateGeneration = 0;
                    publicationChangeKind = CompletePublicStateCommitUnderLock(before);
                }
                finally
                {
                    _stateLock.Release();
                }

                PublishCommittedProjectionChange(publicationChangeKind, connection, SessionId);
                EnsureCurrentEventConnectionOwnership(SessionId, connection);
                lock (_transcriptAcquisitionSync)
                {
                    if (_latestSelectedRegionDemand is { } currentDemand
                        && currentDemand.Generation == demandGeneration
                        && string.Equals(currentDemand.Descriptor.MarkerId, descriptor.MarkerId, StringComparison.Ordinal)
                        && ReferenceEquals(_selectedRegionAcquisitionTask, ownerCompletion.Task)
                        && ownerGeneration == Interlocked.Read(ref _selectedRegionGeneration))
                    {
                        demandToSettle = currentDemand;
                    }
                }
            }
            finally
            {
                _eventApplicationLock.Release();
            }

        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception exception)
        {
            await _eventApplicationLock.WaitAsync(CancellationToken.None).ConfigureAwait(false);
            try
            {
                if (IsCurrentEventConnectionOwnership(SessionId, connection))
                {
                    LatestSelectedRegionDemand? failedDemand = null;
                    var publicationChangeKind = OpenCodeSessionChangeKind.None;
                    await _stateLock.WaitAsync(CancellationToken.None).ConfigureAwait(false);
                    try
                    {
                        var before = BeginPublicStateCommitUnderLock();
                        lock (_transcriptAcquisitionSync)
                        {
                            if (ownerGeneration == Interlocked.Read(ref _selectedRegionGeneration)
                                && ReferenceEquals(_selectedRegionAcquisitionTask, ownerCompletion.Task)
                                && _latestSelectedRegionDemand is { } currentDemand
                                && currentDemand.Generation == demandGeneration
                                && string.Equals(currentDemand.Descriptor.MarkerId, descriptor.MarkerId, StringComparison.Ordinal)
                                && !currentDemand.Completion.Task.IsCompleted)
                            {
                                failedDemand = currentDemand;
                                ClearSelectedRegionResidency();
                                SelectedCompactionRegion = new OpenCodeCompactionRegionBody(
                                    currentDemand.Descriptor,
                                    OpenCodeCompactionRegionBodyStatus.Error,
                                    Array.Empty<OpenCodeMessage>(),
                                    NormalizeRuntimeOwnedErrorText(exception.Message));
                                publicationChangeKind = CompletePublicStateCommitUnderLock(before);
                            }
                        }
                    }
                    finally
                    {
                        _stateLock.Release();
                    }

                    if (failedDemand is not null)
                    {
                        PublishCommittedProjectionChange(publicationChangeKind, connection, SessionId);
                        demandToSettle = failedDemand;
                    }
                }
            }
            finally
            {
                _eventApplicationLock.Release();
            }
        }
        finally
        {
            if (eventStateGeneration != 0)
            {
                await _stateLock.WaitAsync(CancellationToken.None).ConfigureAwait(false);
                try
                {
                    EndTranscriptAcquisitionEventState(eventStateGeneration);
                }
                finally
                {
                    _stateLock.Release();
                }
            }

            lock (_transcriptAcquisitionSync)
            {
                if (ReferenceEquals(_selectedRegionCancellation, selectionCancellation))
                {
                    _selectedRegionCancellation = null;
                    _selectedConnectionOwnership = default;
                }

                if (ReferenceEquals(_selectedRegionAcquisitionTask, ownerCompletion.Task))
                {
                    _selectedRegionAcquisitionTask = null;
                }
            }

            selectionCancellation.Dispose();
        }

        demandToSettle?.Completion.TrySetResult();
        try
        {
            await ReevaluateLatestSelectedRegionDemandAsync(
                CancellationToken.None,
                connection,
                SessionId).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
        }
        ownerCompletion.TrySetResult();
    }

    private async Task ReevaluateLatestSelectedRegionDemandAsync(
        CancellationToken cancellationToken,
        RuntimeEventConnectionOwnership? publicationOwnership = null,
        string? expectedSessionId = null)
    {
        var commit = await MutatePublicStateAsync(
            () =>
            {
        LatestSelectedRegionDemand? retiredDemand = null;
        lock (_transcriptAcquisitionSync)
        {
            if (_baselineAcquisitionTask is not null
                || _mandatoryTranscriptBaselinePending
                || _transcriptCatalogDirty
                || _selectedRegionAcquisitionTask is not null
                || _latestSelectedRegionDemand is not { } demand
                || demand.Completion.Task.IsCompleted)
            {
                return false;
            }

            var canonical = TranscriptBaseline.Regions.FirstOrDefault(
                descriptor => string.Equals(descriptor.MarkerId, demand.Descriptor.MarkerId, StringComparison.Ordinal));
            if (canonical is null)
            {
                retiredDemand = demand;
                _latestSelectedRegionDemand = null;
                Interlocked.Increment(ref _selectedRegionGeneration);
                _selectedRegionCancellation?.Cancel();
                ClearSelectedRegionResidency();
                SelectedCompactionRegion = OpenCodeCompactionRegionBody.Empty;
            }
            else
            {
                demand = demand with { Descriptor = canonical };
                _latestSelectedRegionDemand = demand;
                StartSelectedRegionAcquisitionLocked(demand);
            }
        }

        retiredDemand?.Completion.TrySetCanceled();
        return true;
            },
            cancellationToken).ConfigureAwait(false);
        PublishCommittedProjectionChange(
            commit.ChangeKind,
            publicationOwnership,
            expectedSessionId);
    }

    private async Task<SelectedRegionLoadResult> LoadCompactionRegionBodyAsync(
        OpenCodeCompactionRegionDescriptor descriptor,
        CancellationToken cancellationToken)
    {
        var pages = new List<IReadOnlyList<ParsedMessage>>();
        if (!_compactionRegionEndCursorsByMarkerId.TryGetValue(descriptor.MarkerId, out var cursor))
        {
            throw new InvalidDataException("Compaction region is missing its Runtime-owned ordinary-message cursor.");
        }
        var seen = new HashSet<string>(StringComparer.Ordinal) { cursor };
        var foundStart = false;
        while (!foundStart)
        {
            var page = await LoadMessagePageAsync(SessionId, cursor, cancellationToken).ConfigureAwait(false);
            pages.Add(page.Messages);
            foundStart = page.Messages.Any(item => string.Equals(item.Message.Id, descriptor.StartMessageId, StringComparison.Ordinal));
            if (foundStart)
            {
                break;
            }

            cursor = page.NextCursor ?? throw new InvalidDataException("Compaction region ended before its start identity was found.");
            if (!seen.Add(cursor))
            {
                throw new InvalidDataException("Compaction region pagination repeated an opaque cursor.");
            }
        }

        var ordered = pages.AsEnumerable().Reverse().SelectMany(static page => page).ToList();
        var start = ordered.FindIndex(item => string.Equals(item.Message.Id, descriptor.StartMessageId, StringComparison.Ordinal));
        if (start < 0 || ordered.Count - start != descriptor.PhysicalMessageCount)
        {
            throw new InvalidDataException("Compaction region physical count does not match ordinary message bodies.");
        }
        ordered = ordered.Skip(start).ToList();
        ValidateSelectedRegionMessages(descriptor, ordered);

        ParsedMessage? preceding = null;
        if (descriptor.PrecedingSummaryMessageId is { Length: > 0 } precedingId)
        {
            await AddActiveTranscriptExactIdentityAsync(precedingId, cancellationToken).ConfigureAwait(false);
            var (exact, exactAttemptStartRevision) = await SendIdempotentGetWithAttemptAsync(
                $"/session/{Uri.EscapeDataString(SessionId)}/message/{Uri.EscapeDataString(precedingId)}",
                cancellationToken).ConfigureAwait(false);
            using (exact)
            {
                preceding = ParseMessageWithPartIds(exact.RootElement, SessionId) with
                {
                    AttemptStartRevision = exactAttemptStartRevision,
                };
            }
        }

        var messages = ordered.Select(static item => item.Message).ToArray();
        var replaySourceExistence = await VerifyReplaySourceExistenceAsync(
            SessionId,
            messages,
            cancellationToken).ConfigureAwait(false);
        return new SelectedRegionLoadResult(
            new OpenCodeCompactionRegionBody(
                descriptor,
                OpenCodeCompactionRegionBodyStatus.Complete,
                messages)
            {
                PrecedingSummaryRow = preceding is null
                    ? null
                    : OpenCodeTranscriptSemanticClassifier.PrecedingSummary(preceding.Message),
            },
            ordered.ToDictionary(
                static item => item.Message.Id,
                static item => item.PartIds.ToList(),
                StringComparer.Ordinal),
            preceding,
            replaySourceExistence.ExistingIds,
            replaySourceExistence.AttemptStartRevisionsByMessageId,
            ordered.ToDictionary(
                static item => item.Message.Id,
                static item => item.AttemptStartRevision,
                StringComparer.Ordinal));
    }

    private static void ValidateSelectedRegionMessages(
        OpenCodeCompactionRegionDescriptor descriptor,
        IReadOnlyList<ParsedMessage> messages)
    {
        if (messages.Count != descriptor.PhysicalMessageCount
            || messages.Count == 0
            || !string.Equals(messages[0].Message.Id, descriptor.StartMessageId, StringComparison.Ordinal)
            || messages[0].Message.CreatedAt != descriptor.StartCreatedAt)
        {
            throw new InvalidDataException("Compaction region does not match its declared physical boundary.");
        }

        var ids = new HashSet<string>(StringComparer.Ordinal);
        OpenCodeMessage? previous = null;
        foreach (var message in messages)
        {
            if (string.IsNullOrWhiteSpace(message.Message.Id)
                || !ids.Add(message.Message.Id)
                || string.Equals(message.Message.Id, descriptor.MarkerId, StringComparison.Ordinal)
                || string.Equals(message.Message.Id, descriptor.SummaryMessageId, StringComparison.Ordinal))
            {
                throw new InvalidDataException("Compaction region returned inconsistent message identities.");
            }
            if (previous is not null
                && ComparePhysicalPosition(
                    message.Message.CreatedAt,
                    message.Message.Id,
                    previous.CreatedAt,
                    previous.Id) <= 0
                || ComparePhysicalPosition(
                    message.Message.CreatedAt,
                    message.Message.Id,
                    descriptor.MarkerCreatedAt,
                    descriptor.MarkerId) >= 0)
            {
                throw new InvalidDataException("Compaction region contradicted canonical physical order.");
            }
            previous = message.Message;
        }
    }

    private static void ValidatePrecedingSummary(
        OpenCodeCompactionRegionDescriptor descriptor,
        OpenCodeCompactionRegionDescriptor? precedingDescriptor,
        OpenCodeMessage? message)
    {
        if (descriptor.PrecedingSummaryMessageId is not { Length: > 0 } precedingSummaryId)
        {
            if (precedingDescriptor is not null || message is not null)
            {
                throw new InvalidDataException("Compaction region returned unexpected predecessor summary state.");
            }

            return;
        }

        if (precedingDescriptor is null
            || !string.Equals(precedingDescriptor.SummaryMessageId, precedingSummaryId, StringComparison.Ordinal)
            || message is null
            || !string.Equals(message.Id, precedingSummaryId, StringComparison.Ordinal)
            || !OpenCodeTranscriptSemanticClassifier.IsValidTerminalSummary(message, precedingDescriptor.MarkerId))
        {
            throw new InvalidDataException("Compaction region predecessor summary does not match the preceding descriptor.");
        }
    }

    private async Task<ReplaySourceExistenceResult> VerifyReplaySourceExistenceAsync(
        string sessionId,
        IReadOnlyList<OpenCodeMessage> messages,
        CancellationToken cancellationToken)
    {
        var sources = messages
            .SelectMany(static message => message.Parts.OfType<OpenCodeTextMessagePart>())
            .Where(static part => part.IsCompactionReplay)
            .Select(static part => part.CompactionReplaySourceMessageId)
            .Where(static id => !string.IsNullOrWhiteSpace(id))
            .Select(static id => id!)
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        var existing = new HashSet<string>(StringComparer.Ordinal);
        var attemptStartRevisions = new Dictionary<string, long>(StringComparer.Ordinal);
        foreach (var sourceId in sources)
        {
            await AddActiveTranscriptExactIdentityAsync(sourceId, cancellationToken).ConfigureAwait(false);
            var exactResult = await TryLoadExactMessageAsync(
                sessionId,
                sourceId,
                cancellationToken).ConfigureAwait(false);
            attemptStartRevisions[sourceId] = exactResult.AttemptStartRevision;
            var exact = exactResult.Document;
            if (exact is null)
            {
                continue;
            }

            using (exact)
            {
                var parsed = ParseMessageWithPartIds(exact.RootElement, sessionId);
                if (!string.Equals(parsed.Message.Id, sourceId, StringComparison.Ordinal))
                {
                    throw new InvalidDataException("OpenCode replay source lookup returned a contradictory message identity.");
                }
            }
            existing.Add(sourceId);
        }

        return new ReplaySourceExistenceResult(existing, attemptStartRevisions);
    }

    private async Task AddActiveTranscriptExactIdentityAsync(string messageId, CancellationToken cancellationToken)
    {
        await _stateLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            _activeTranscriptAcquisition?.ExactMessageIds.Add(messageId);
        }
        finally
        {
            _stateLock.Release();
        }
    }

    public async Task DrainPresentationAsync(CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();
        Task drain;
        lock (_transcriptAcquisitionSync)
        {
            drain = _presentationDrainTask;
        }

        await drain.WaitAsync(cancellationToken).ConfigureAwait(false);
    }

    private Task CaptureTranscriptAcquisitionDrain()
    {
        lock (_transcriptAcquisitionSync)
        {
            return Task.WhenAll(
                _baselineAcquisitionTask ?? Task.CompletedTask,
                _selectedRegionAcquisitionTask ?? Task.CompletedTask);
        }
    }

    private sealed record MessagePage(IReadOnlyList<ParsedMessage> Messages, string? NextCursor);

    private sealed record SelectedRegionLoadResult(
        OpenCodeCompactionRegionBody Body,
        Dictionary<string, List<string>> PartIdsByMessageId,
        ParsedMessage? PrecedingSummary,
        IReadOnlySet<string> ExistingReplaySourceIds,
        IReadOnlyDictionary<string, long> ReplaySourceAttemptStartRevisionsByMessageId,
        IReadOnlyDictionary<string, long> AttemptStartRevisionsByMessageId);

    private sealed record ReplaySourceExistenceResult(
        IReadOnlySet<string> ExistingIds,
        IReadOnlyDictionary<string, long> AttemptStartRevisionsByMessageId);

    private sealed record OptionalExactMessageResult(
        string MessageId,
        JsonDocument? Document,
        long AttemptStartRevision);

    private sealed record CompactionCatalogLoadResult(
        IReadOnlyList<OpenCodeCompactionRegionDescriptor> Regions,
        Dictionary<string, string> EndCursorsByMarkerId);

    private sealed class TranscriptBaselineAcquisitionResult(
        LiveMessageSnapshot snapshot)
    {
        public LiveMessageSnapshot Snapshot { get; } = snapshot;
    }

    private sealed record LatestSelectedRegionDemand(
        OpenCodeCompactionRegionDescriptor Descriptor,
        long Generation,
        TaskCompletionSource Completion);

    private sealed record ParsedCompactionRegionDescriptor(
        OpenCodeCompactionRegionDescriptor Descriptor,
        string EndExclusiveCursor);

    private enum TranscriptGetOperation
    {
        CompactionCatalog,
        OrdinaryMessagePage,
        ExactMessage,
    }

    private enum TranscriptLifecycleTransitionKind
    {
        MessageUpdated,
        MessageRemoved,
        PartUpdated,
        PartRemoved,
        TextDelta,
    }

    private enum OptionalExactCurrentState
    {
        Unchanged,
        Present,
        Removed,
    }

    private readonly record struct TranscriptLifecycleTransition(
        TranscriptLifecycleTransitionKind Kind,
        string MessageId,
        string? PartId,
        JsonElement Value,
        string? Delta = null);
}
