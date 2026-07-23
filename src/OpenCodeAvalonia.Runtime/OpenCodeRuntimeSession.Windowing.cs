using System.Collections.ObjectModel;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using OpenCodeAvalonia.Core;

namespace OpenCodeAvalonia.Runtime;

public sealed partial class OpenCodeRuntimeSession
{
    private readonly object _transcriptPresentationSync = new();
    private readonly object _transcriptAcquisitionSync = new();
    private object? _transcriptPresentationOwner;
    private Task _presentationDrainTask = Task.CompletedTask;
    private Task<LiveMessageSnapshot>? _baselineAcquisitionTask;
    private string? _baselineAcquisitionSessionId;
    private CancellationTokenSource? _baselineAcquisitionCancellation;
    private Task? _selectedRegionAcquisitionTask;
    private OpenCodeCompactionRegionDescriptor? _requestedCompactionRegion;
    private CancellationTokenSource? _selectedRegionCancellation;
    private long _selectedRegionGeneration;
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
        Func<string, bool>? additionalExactScope = null)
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
        var provisionalPromptSuppressed = false;
        if (optimisticPrompt is not null && !optimisticPromptCoalesced)
        {
            provisionalPromptSuppressed = TrySuppressRefreshedProvisionalActivePendingSubmittedPrompt(
                fetched.Messages,
                partIds,
                optimisticPrompt);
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

            if (_removedLiveMessageRevisions.TryGetValue(fetchedMessage.Id, out var removedRevision)
                && removedRevision >= fetchedAttemptStartRevision)
            {
                partIds.Remove(fetchedMessage.Id);
                continue;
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
                if (_removedLivePartRevisionsByMessageId.TryGetValue(fetchedMessage.Id, out var removedFetchedParts)
                    && removedFetchedParts.TryGetValue(fetchedPartId, out var fetchedPartRemovedRevision)
                    && fetchedPartRemovedRevision >= fetchedAttemptStartRevision)
                {
                    mergedIds.RemoveAt(index);
                    mergedParts.RemoveAt(index);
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
                if (fetchedIndex >= 0
                    && TryConvergeAccumulatedText(
                        mergedParts[fetchedIndex],
                        live.Parts[index],
                        accumulatorKey,
                        out var accumulatedPart))
                {
                    mergedParts[fetchedIndex] = accumulatedPart;
                    continue;
                }

                if (!touched)
                {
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
                    _liveTextDeltaAccumulators.Remove(accumulatorKey);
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
            if (exactScopeMessageIds is not null
                && !exactScopeMessageIds.Contains(live.Id)
                && additionalExactScope?.Invoke(live.Id) != true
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

            if (!_removedLiveMessageRevisions.TryGetValue(live.Id, out var removedRevision)
                || removedRevision < attemptStartRevision)
            {
                result[live.Id] = live;
                partIds[live.Id] = GetLivePartIdsSnapshot(live, residentPartIds).ToList();
            }
        }

        var fetchedOrder = fetched.Messages.Select(static message => message.Id).ToHashSet(StringComparer.Ordinal);
        var ordered = fetched.Messages
            .Where(message => result.ContainsKey(message.Id))
            .Select(message => result[message.Id])
            .Concat(result.Values
                .Where(message => !fetchedOrder.Contains(message.Id))
                .OrderBy(static message => message.CreatedAt)
                .ThenBy(static message => message.Id, StringComparer.Ordinal))
            .ToArray();
        var baselineTemplate = fetched.Baseline ?? OpenCodeTranscriptBaseline.Empty;
        var residentRegions = fetched.ResidentCompactionRegions ?? baselineTemplate.Regions;
        if (exactScopeMessageIds is null && residentRegions.LastOrDefault()?.MarkerId is { } newestMarkerId)
        {
            ordered = ordered
                .Where(message => string.CompareOrdinal(message.Id, newestMarkerId) > 0)
                .ToArray();
            partIds = partIds
                .Where(pair => ordered.Any(message => string.Equals(message.Id, pair.Key, StringComparison.Ordinal)))
                .ToDictionary(static pair => pair.Key, static pair => pair.Value, StringComparer.Ordinal);
        }
        foreach (var message in ordered)
        {
            ClearLiveMessageUpdateState(message.Id);
        }

        var visibleRegions = ApplyCatalogVisibility(residentRegions);
        var baseline = baselineTemplate with
        {
            Regions = visibleRegions,
            CurrentRows = OpenCodeTranscriptSemanticClassifier.Classify(
                ordered,
                partIds,
                ResolveCurrentSemanticOwnerMarkerId(ordered, residentRegions),
                _revertMessageId,
                _revertPartId,
                fetched.ExistingReplaySourceMessageIds),
        };
        return fetched with
        {
            Messages = ordered,
            PartIdsByMessageId = partIds,
            Baseline = baseline,
            ResidentCompactionRegions = residentRegions,
        };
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
        out OpenCodeMessagePart merged)
    {
        merged = fetched;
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
            _liveTextDeltaAccumulators.Remove(key);
            return false;
        }

        if (string.Equals(fetchedText, accumulator.Value, StringComparison.Ordinal))
        {
            _liveTextDeltaAccumulators.Remove(key);
            return false;
        }

        if (fetchedText.StartsWith(accumulator.Base, StringComparison.Ordinal)
            && accumulator.Value.StartsWith(fetchedText, StringComparison.Ordinal))
        {
            merged = live;
            return true;
        }

        _liveTextDeltaAccumulators.Remove(key);
        return false;
    }

    private void PublishLiveTranscriptBaseline()
    {
        var currentMessages = GetCurrentSeamMessages(_liveMessages);
        TranscriptBaseline = TranscriptBaseline with
        {
            Regions = ApplyCatalogVisibility(_residentCompactionRegions),
            CurrentRows = OpenCodeTranscriptSemanticClassifier.Classify(
                currentMessages,
                _livePartIdsByMessageId,
                ResolveCurrentSemanticOwnerMarkerId(_liveMessages, _residentCompactionRegions),
                _revertMessageId,
                _revertPartId,
                _knownExistingReplaySourceMessageIds
                    .Where(id => !_removedLiveMessageRevisions.ContainsKey(id))
                    .ToHashSet(StringComparer.Ordinal)),
        };
    }

    private IReadOnlyList<OpenCodeMessage> GetCurrentSeamMessages(IReadOnlyList<OpenCodeMessage> messages)
    {
        var newestMarkerId = _residentCompactionRegions.LastOrDefault()?.MarkerId;
        return newestMarkerId is null
            ? messages
            : messages
                .Where(message => string.CompareOrdinal(message.Id, newestMarkerId) > 0)
                .ToArray();
    }

    private bool IsCurrentSeamMessageId(string messageId) =>
        _residentCompactionRegions.LastOrDefault()?.MarkerId is not { } newestMarkerId
        || string.CompareOrdinal(messageId, newestMarkerId) > 0;

    private IReadOnlyList<OpenCodeCompactionRegionDescriptor> ApplyCatalogVisibility(
        IReadOnlyList<OpenCodeCompactionRegionDescriptor> regions) =>
        string.IsNullOrWhiteSpace(_revertMessageId)
            ? regions
            : regions
                .Where(descriptor => string.CompareOrdinal(descriptor.MarkerId, _revertMessageId) < 0)
                .ToArray();

    private void ApplyTranscriptVisibility()
    {
        TranscriptBaseline = TranscriptBaseline with { Regions = ApplyCatalogVisibility(_residentCompactionRegions) };
        PublishLiveTranscriptBaseline();
        if (SelectedCompactionRegion.Descriptor is { } descriptor
            && !TranscriptBaseline.Regions.Contains(descriptor))
        {
            RetireSelectedRegionDemand();
        }
    }

    private void RetireSelectedRegionIfCatalogChanged()
    {
        var descriptor = SelectedCompactionRegion.Descriptor;
        if (descriptor is null || TranscriptBaseline.Regions.Contains(descriptor))
        {
            return;
        }

        Interlocked.Increment(ref _selectedRegionGeneration);
        lock (_transcriptAcquisitionSync)
        {
            _requestedCompactionRegion = TranscriptBaseline.Regions.FirstOrDefault(
                candidate => string.Equals(candidate.MarkerId, descriptor.MarkerId, StringComparison.Ordinal));
            _selectedRegionCancellation?.Cancel();
        }

        ClearSelectedRegionResidency();
        SelectedCompactionRegion = OpenCodeCompactionRegionBody.Empty;
    }

    private Task<LiveMessageSnapshot> LoadTranscriptBaselineSnapshotAsync(CancellationToken cancellationToken) =>
        GetOrStartTranscriptBaselineAcquisitionAsync(SessionId, cancellationToken);

    private async Task<LiveMessageSnapshot> LoadTranscriptBaselineSnapshotCoreAsync(
        string expectedSessionId,
        CancellationToken cancellationToken)
    {
        var catalog = await LoadCompactionCatalogAsync(expectedSessionId, cancellationToken).ConfigureAwait(false);
        var newestMarker = catalog.Regions.LastOrDefault()?.MarkerId;
        var seam = await LoadCurrentSeamAsync(expectedSessionId, newestMarker, cancellationToken).ConfigureAwait(false);
        var currentMessages = seam.Select(static value => value.Message).ToArray();
        var partIds = seam.ToDictionary(
            static item => item.Message.Id,
            static item => item.PartIds.ToList(),
            StringComparer.Ordinal);
        var existingReplaySources = await VerifyReplaySourceExistenceAsync(
            expectedSessionId,
            currentMessages,
            cancellationToken).ConfigureAwait(false);
        var baseline = new OpenCodeTranscriptBaseline(ApplyCatalogVisibility(catalog.Regions))
        {
            CurrentRows = OpenCodeTranscriptSemanticClassifier.Classify(
                currentMessages,
                partIds,
                ResolveCurrentSemanticOwnerMarkerId(currentMessages, catalog.Regions),
                _revertMessageId,
                _revertPartId,
                existingReplaySources),
        };
        return new LiveMessageSnapshot(
            currentMessages,
            partIds,
            Baseline: baseline,
            ExistingReplaySourceMessageIds: existingReplaySources,
            ResidentCompactionRegions: catalog.Regions,
            CompactionRegionEndCursorsByMarkerId: catalog.EndCursorsByMarkerId,
            AttemptStartRevisionsByMessageId: seam.ToDictionary(
                static item => item.Message.Id,
                static item => item.AttemptStartRevision,
                StringComparer.Ordinal));
    }

    private static string? ResolveCurrentSemanticOwnerMarkerId(
        IReadOnlyList<OpenCodeMessage> messages,
        IReadOnlyList<OpenCodeCompactionRegionDescriptor> regions) =>
        regions.LastOrDefault()?.MarkerId
        ?? messages
            .SelectMany(static message => message.Parts.OfType<OpenCodeCompactionMessagePart>())
            .Select(static part => part.MarkerId)
            .LastOrDefault(static markerId => !string.IsNullOrWhiteSpace(markerId));

    private Task<LiveMessageSnapshot> GetOrStartTranscriptBaselineAcquisitionAsync(
        string expectedSessionId,
        CancellationToken cancellationToken)
    {
        lock (_transcriptAcquisitionSync)
        {
            if (_baselineAcquisitionTask is not null)
            {
                if (!string.Equals(_baselineAcquisitionSessionId, expectedSessionId, StringComparison.Ordinal))
                {
                    throw new InvalidOperationException("A different transcript baseline scope already owns the Runtime acquisition.");
                }

                return _baselineAcquisitionTask.WaitAsync(cancellationToken);
            }

            _selectedRegionCancellation?.Cancel();
            var priorSelected = _selectedRegionAcquisitionTask ?? Task.CompletedTask;
            var ownerCancellation = CancellationTokenSource.CreateLinkedTokenSource(_disposeCts.Token);
            var completion = new TaskCompletionSource<LiveMessageSnapshot>(TaskCreationOptions.RunContinuationsAsynchronously);
            var generation = ++_baselineAcquisitionGeneration;
            _baselineAcquisitionTask = completion.Task;
            _baselineAcquisitionSessionId = expectedSessionId;
            _baselineAcquisitionCancellation = ownerCancellation;
            _ = RunTranscriptBaselineAcquisitionAsync(
                completion,
                priorSelected,
                expectedSessionId,
                generation,
                ownerCancellation);
            return completion.Task.WaitAsync(cancellationToken);
        }
    }

    private async Task RunTranscriptBaselineAcquisitionAsync(
        TaskCompletionSource<LiveMessageSnapshot> completion,
        Task priorSelected,
        string expectedSessionId,
        long generation,
        CancellationTokenSource ownerCancellation)
    {
        var cancellationToken = ownerCancellation.Token;
        var handedOff = false;
        try
        {
            await priorSelected.ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            long demandRevision;
            lock (_transcriptAcquisitionSync)
            {
                demandRevision = _transcriptBaselineDemandRevision;
            }
            var snapshot = (await LoadTranscriptBaselineSnapshotCoreAsync(expectedSessionId, cancellationToken).ConfigureAwait(false)) with
            {
                BaselineAcquisitionGeneration = generation,
                BaselineDemandRevision = demandRevision,
            };
            completion.TrySetResult(snapshot);
            handedOff = true;
        }
        catch (OperationCanceledException exception)
        {
            completion.TrySetCanceled(exception.CancellationToken);
        }
        catch (Exception exception)
        {
            completion.TrySetException(exception);
        }
        finally
        {
            if (!handedOff)
            {
                AbandonTranscriptBaselineAcquisition(generation, ownerCancellation);
            }
        }
    }

    private TranscriptBaselineCompletion CompleteTranscriptBaselineAcquisition(
        LiveMessageSnapshot snapshot,
        Action install)
    {
        CancellationTokenSource? ownerCancellation = null;
        var installed = false;
        var replacementRequired = false;
        lock (_transcriptAcquisitionSync)
        {
            if (snapshot.BaselineAcquisitionGeneration != _baselineAcquisitionGeneration
                || _baselineAcquisitionTask is null)
            {
                return default;
            }

            try
            {
                if (snapshot.BaselineDemandRevision == _transcriptBaselineDemandRevision)
                {
                    install();
                    _transcriptCatalogDirty = false;
                    installed = true;
                }
                else
                {
                    replacementRequired = true;
                }
            }
            finally
            {
                _baselineAcquisitionTask = null;
                _baselineAcquisitionSessionId = null;
                ownerCancellation = _baselineAcquisitionCancellation;
                _baselineAcquisitionCancellation = null;
            }
        }

        ownerCancellation?.Dispose();
        return new TranscriptBaselineCompletion(installed, replacementRequired);
    }

    private void AbandonTranscriptBaselineAcquisition(long generation, CancellationTokenSource ownerCancellation)
    {
        var dispose = false;
        lock (_transcriptAcquisitionSync)
        {
            if (generation == _baselineAcquisitionGeneration)
            {
                _baselineAcquisitionTask = null;
                _baselineAcquisitionSessionId = null;
                if (ReferenceEquals(_baselineAcquisitionCancellation, ownerCancellation))
                {
                    _baselineAcquisitionCancellation = null;
                }
                dispose = true;
            }
        }

        if (dispose)
        {
            ownerCancellation.Dispose();
        }
    }

    private void AbandonCompletedTranscriptBaselineAcquisition()
    {
        CancellationTokenSource? ownerCancellation = null;
        lock (_transcriptAcquisitionSync)
        {
            if (_baselineAcquisitionTask is not { IsCompletedSuccessfully: true })
            {
                return;
            }

            _baselineAcquisitionTask = null;
            _baselineAcquisitionSessionId = null;
            ownerCancellation = _baselineAcquisitionCancellation;
            _baselineAcquisitionCancellation = null;
        }

        ownerCancellation?.Dispose();
    }

    private void RetireTranscriptAcquisitionsForSessionChange()
    {
        Interlocked.Increment(ref _refreshGeneration);
        CancellationTokenSource? baselineCancellation;
        lock (_transcriptAcquisitionSync)
        {
            _baselineAcquisitionGeneration++;
            _transcriptBaselineDemandRevision++;
            _transcriptCatalogDirty = false;
            baselineCancellation = _baselineAcquisitionCancellation;
            _baselineAcquisitionCancellation = null;
            _baselineAcquisitionTask = null;
            _baselineAcquisitionSessionId = null;
            _requestedCompactionRegion = null;
            _selectedRegionCancellation?.Cancel();
        }

        if (baselineCancellation is not null)
        {
            baselineCancellation.Cancel();
            baselineCancellation.Dispose();
        }
    }

    private bool MarkTranscriptBaselineRequired(bool retireSelectedRegion)
    {
        lock (_transcriptAcquisitionSync)
        {
            _transcriptBaselineDemandRevision++;
            _transcriptCatalogDirty |= retireSelectedRegion;
            if (retireSelectedRegion)
            {
                Interlocked.Increment(ref _selectedRegionGeneration);
                ClearSelectedRegionResidency();
                SelectedCompactionRegion = OpenCodeCompactionRegionBody.Empty;
            }
            _selectedRegionCancellation?.Cancel();
            return _baselineAcquisitionTask is null;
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
        string? previousMarkerId = null;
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
                    || !string.Equals(parsed.Descriptor.PrecedingSummaryMessageId, previousSummaryId, StringComparison.Ordinal))
                {
                    throw new InvalidDataException("OpenCode compaction catalog returned inconsistent or non-canonical descriptor boundaries.");
                }

                result.Add(parsed.Descriptor);
                endCursors.Add(parsed.Descriptor.MarkerId, parsed.EndExclusiveCursor);
                previousMarkerId = parsed.Descriptor.MarkerId;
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
                Required(item, "markerID"),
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
        var result = await SendIdempotentGetCoreAsync(path, allowNotFound: false, cancellationToken).ConfigureAwait(false);
        return result.Document!;
    }

    private async Task<JsonDocument?> TrySendIdempotentGetAsync(string path, CancellationToken cancellationToken)
    {
        var result = await SendIdempotentGetCoreAsync(path, allowNotFound: true, cancellationToken).ConfigureAwait(false);
        return result.Document;
    }

    private async Task<(JsonDocument Document, long AttemptStartRevision)> SendIdempotentGetWithAttemptAsync(
        string path,
        CancellationToken cancellationToken)
    {
        var result = await SendIdempotentGetCoreAsync(path, allowNotFound: false, cancellationToken).ConfigureAwait(false);
        return (result.Document!, result.AttemptStartRevision);
    }

    private async Task<(JsonDocument Document, string? NextCursor, long AttemptStartRevision)> SendIdempotentGetWithCursorAsync(
        string path,
        CancellationToken cancellationToken)
    {
        var result = await SendIdempotentGetCoreAsync(path, allowNotFound: false, cancellationToken).ConfigureAwait(false);
        return (result.Document!, result.NextCursor, result.AttemptStartRevision);
    }

    private async Task<(JsonDocument? Document, string? NextCursor, long AttemptStartRevision)> SendIdempotentGetCoreAsync(
        string path,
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
                var document = await ReadBoundedDocumentAsync(response, Facts8M, linked.Token).ConfigureAwait(false);
                var nextCursor = response.Headers.TryGetValues("X-Next-Cursor", out var values)
                    ? values.SingleOrDefault()
                    : null;
                if (nextCursor is not null && string.IsNullOrWhiteSpace(nextCursor))
                {
                    throw new InvalidDataException("OpenCode transcript page returned an invalid continuation cursor.");
                }

                return (document, nextCursor, attemptStartRevision);
            }
            catch (Exception exception) when (
                !linked.IsCancellationRequested
                && TranscriptGetRetryPolicy.ShouldRetry(HttpMethod.Get, exception, attempt))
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
        ArgumentNullException.ThrowIfNull(owner);
        lock (_transcriptPresentationSync)
        {
            if (ReferenceEquals(_transcriptPresentationOwner, owner))
            {
                _transcriptPresentationOwner = null;
                RetireSelectedRegionDemand();
            }
        }
    }

    private void RetireSelectedRegionDemand()
    {
        Interlocked.Increment(ref _selectedRegionGeneration);
        lock (_transcriptAcquisitionSync)
        {
            _requestedCompactionRegion = null;
            _selectedRegionCancellation?.Cancel();
        }

        ClearSelectedRegionResidency();
        SelectedCompactionRegion = OpenCodeCompactionRegionBody.Empty;
    }

    private void RetireTranscriptPresentationForSessionChange()
    {
        lock (_transcriptPresentationSync)
        {
            _transcriptPresentationOwner = null;
        }

        RetireSelectedRegionDemand();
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
                messages = added
                    .OrderBy(static message => message.CreatedAt)
                    .ThenBy(static message => message.Id, StringComparer.Ordinal)
                    .ToArray();
                partIdsByMessageId[transition.MessageId] = [];
                return true;
            }

            var resident = messages.ToArray();
            var message = resident[messageIndex];
            resident[messageIndex] = ParseMessageInfo(transition.Value, message.Parts);
            messages = resident;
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
        if (descriptor is null)
        {
            RetireSelectedRegionDemand();
            NotifyChanged(OpenCodeSessionChangeKind.Transcript);
            return;
        }

        lock (_transcriptPresentationSync)
        {
            if (_transcriptPresentationOwner is null)
            {
                throw new InvalidOperationException("Compaction-region demand requires a live transcript presentation attachment.");
            }
        }

        if (!TranscriptBaseline.Regions.Contains(descriptor))
        {
            throw new InvalidOperationException("The selected compaction region is not present in the current catalog.");
        }

        Task? acquisition;
        lock (_transcriptAcquisitionSync)
        {
            _requestedCompactionRegion = descriptor;
            if (_baselineAcquisitionTask is not null || _mandatoryTranscriptBaselinePending || _transcriptCatalogDirty)
            {
                SelectedCompactionRegion = new OpenCodeCompactionRegionBody(
                    descriptor,
                    OpenCodeCompactionRegionBodyStatus.Loading,
                    Array.Empty<OpenCodeMessage>());
                acquisition = null;
            }
            else if (_selectedRegionAcquisitionTask is not null)
            {
                if (Equals(SelectedCompactionRegion.Descriptor, descriptor))
                {
                    acquisition = _selectedRegionAcquisitionTask;
                }
                else
                {
                    _selectedRegionCancellation?.Cancel();
                    SelectedCompactionRegion = new OpenCodeCompactionRegionBody(
                        descriptor,
                        OpenCodeCompactionRegionBodyStatus.Loading,
                        Array.Empty<OpenCodeMessage>());
                    acquisition = null;
                }
            }
            else
            {
                acquisition = StartSelectedRegionAcquisitionLocked(descriptor, cancellationToken);
            }
        }

        NotifyChanged(OpenCodeSessionChangeKind.Transcript);
        if (acquisition is not null)
        {
            await acquisition.ConfigureAwait(false);
        }
    }

    private Task StartSelectedRegionAcquisitionLocked(
        OpenCodeCompactionRegionDescriptor descriptor,
        CancellationToken cancellationToken)
    {
        var generation = Interlocked.Increment(ref _selectedRegionGeneration);
        _selectedRegionCancellation?.Dispose();
        var selectionCancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _disposeCts.Token);
        _selectedRegionCancellation = selectionCancellation;
        ClearSelectedRegionResidency();
        SelectedCompactionRegion = new OpenCodeCompactionRegionBody(
            descriptor,
            OpenCodeCompactionRegionBodyStatus.Loading,
            Array.Empty<OpenCodeMessage>());
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _selectedRegionAcquisitionTask = completion.Task;
        _presentationDrainTask = completion.Task;
        _ = RunSelectedRegionAcquisitionAsync(completion, descriptor, generation, selectionCancellation);
        return completion.Task;
    }

    private async Task RunSelectedRegionAcquisitionAsync(
        TaskCompletionSource completion,
        OpenCodeCompactionRegionDescriptor descriptor,
        long generation,
        CancellationTokenSource selectionCancellation)
    {
        var reevaluateDifferentSelection = false;
        var eventStateGeneration = 0L;
        try
        {
            long attemptStartRevision;
            await _stateLock.WaitAsync(selectionCancellation.Token).ConfigureAwait(false);
            try
            {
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
            await _stateLock.WaitAsync(selectionCancellation.Token).ConfigureAwait(false);
            try
            {
                if (generation == Interlocked.Read(ref _selectedRegionGeneration)
                    && _activeTranscriptAcquisition is { Generation: var activeGeneration, OwnerGeneration: var ownerGeneration }
                    && activeGeneration == eventStateGeneration
                    && ownerGeneration == _refreshGeneration
                    && TranscriptBaseline.Regions.Contains(descriptor))
                {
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
                        messageId => string.Equals(messageId, descriptor.StartMessageId, StringComparison.Ordinal)
                            || string.CompareOrdinal(messageId, descriptor.StartMessageId) > 0
                            && string.CompareOrdinal(messageId, descriptor.MarkerId) < 0);
                    if (selected.Messages.Count != descriptor.PhysicalMessageCount)
                    {
                        throw new InvalidDataException("Compaction region physical count changed before publication.");
                    }

                    var preceding = loaded.PrecedingSummary;
                    if (preceding is not null)
                    {
                        var exact = ConvergeBaselineWithLiveState(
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
                        preceding = exact.Messages.SingleOrDefault() is { } message
                            ? preceding with { Message = message }
                            : null;
                    }

                    var descriptorIndex = TranscriptBaseline.Regions.ToList().IndexOf(descriptor);
                    if (descriptorIndex < 0)
                    {
                        throw new InvalidDataException("Compaction region is no longer present in the current catalog.");
                    }

                    var ownerMarkerId = descriptorIndex > 0
                        ? TranscriptBaseline.Regions[descriptorIndex - 1].MarkerId
                        : null;
                    ValidatePrecedingSummary(
                        descriptor,
                        descriptorIndex > 0 ? TranscriptBaseline.Regions[descriptorIndex - 1] : null,
                        preceding?.Message);
                    var rows = OpenCodeTranscriptSemanticClassifier.Classify(
                        selected.Messages,
                        selected.PartIdsByMessageId,
                        ownerMarkerId,
                        _revertMessageId,
                        _revertPartId,
                        loaded.ExistingReplaySourceIds,
                        missingRevertBoundaryHidesAll: false);
                    if (rows.Count != descriptor.SemanticMessageCount)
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
                    _selectedRegionExistingReplaySourceIds = loaded.ExistingReplaySourceIds;
                    SelectedCompactionRegion = loaded.Body with
                    {
                        Messages = OpenCodeTranscriptSemanticClassifier.ApplyVisibility(
                            selected.Messages,
                            selected.PartIdsByMessageId,
                            _revertMessageId,
                            _revertPartId,
                            missingRevertBoundaryHidesAll: false),
                        Rows = rows,
                        PrecedingSummaryRow = precedingRow,
                    };
                }

                EndTranscriptAcquisitionEventState(eventStateGeneration);
            }
            finally
            {
                _stateLock.Release();
            }

            completion.TrySetResult();
        }
        catch (OperationCanceledException) when (selectionCancellation.IsCancellationRequested)
        {
            if (generation == Interlocked.Read(ref _selectedRegionGeneration))
            {
                ClearSelectedRegionResidency();
                SelectedCompactionRegion = OpenCodeCompactionRegionBody.Empty;
            }
            completion.TrySetResult();
        }
        catch (Exception exception)
        {
            if (generation == Interlocked.Read(ref _selectedRegionGeneration))
            {
                ClearSelectedRegionResidency();
                SelectedCompactionRegion = new OpenCodeCompactionRegionBody(
                    descriptor,
                    OpenCodeCompactionRegionBodyStatus.Error,
                    Array.Empty<OpenCodeMessage>(),
                    NormalizeRuntimeOwnedErrorText(exception.Message));
            }

            completion.TrySetResult();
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
                }

                if (ReferenceEquals(_selectedRegionAcquisitionTask, completion.Task))
                {
                    _selectedRegionAcquisitionTask = null;
                }

                reevaluateDifferentSelection = _baselineAcquisitionTask is null
                                               && !_mandatoryTranscriptBaselinePending
                                               && _requestedCompactionRegion is { } requested
                                               && (!Equals(requested, descriptor)
                                                   || SelectedCompactionRegion.Status != OpenCodeCompactionRegionBodyStatus.Complete);
            }

            selectionCancellation.Dispose();
        }

        NotifyChanged(OpenCodeSessionChangeKind.Transcript);
        if (reevaluateDifferentSelection)
        {
            ReevaluateRequestedCompactionRegion();
        }
    }

    private void ReevaluateRequestedCompactionRegion()
    {
        lock (_transcriptAcquisitionSync)
        {
            if (_requestedCompactionRegion is { } requested)
            {
                _requestedCompactionRegion = TranscriptBaseline.Regions.FirstOrDefault(
                    descriptor => string.Equals(descriptor.MarkerId, requested.MarkerId, StringComparison.Ordinal));
                if (_requestedCompactionRegion is null)
                {
                    return;
                }
            }

            if (_baselineAcquisitionTask is not null
                || _mandatoryTranscriptBaselinePending
                || _transcriptCatalogDirty
                || _selectedRegionAcquisitionTask is not null
                || _requestedCompactionRegion is not { } descriptor
                || !TranscriptBaseline.Regions.Contains(descriptor)
                || SelectedCompactionRegion.Status == OpenCodeCompactionRegionBodyStatus.Complete
                    && Equals(SelectedCompactionRegion.Descriptor, descriptor))
            {
                return;
            }

            StartSelectedRegionAcquisitionLocked(descriptor, CancellationToken.None);
        }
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
        var existingReplaySources = await VerifyReplaySourceExistenceAsync(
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
            existingReplaySources,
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
            || !string.Equals(messages[0].Message.Id, descriptor.StartMessageId, StringComparison.Ordinal))
        {
            throw new InvalidDataException("Compaction region does not match its declared physical boundary.");
        }

        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var message in messages)
        {
            if (string.IsNullOrWhiteSpace(message.Message.Id)
                || !ids.Add(message.Message.Id)
                || string.Equals(message.Message.Id, descriptor.MarkerId, StringComparison.Ordinal)
                || string.Equals(message.Message.Id, descriptor.SummaryMessageId, StringComparison.Ordinal))
            {
                throw new InvalidDataException("Compaction region returned inconsistent message identities.");
            }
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

        var finish = message is null ? null : NormalizeToken(message.Metadata.FinishReason);
        if (precedingDescriptor is null
            || !string.Equals(precedingDescriptor.SummaryMessageId, precedingSummaryId, StringComparison.Ordinal)
            || message is null
            || !string.Equals(message.Id, precedingSummaryId, StringComparison.Ordinal)
            || message.Role != OpenCodeMessageRole.Assistant
            || !message.Metadata.IsSummaryMessage
            || !string.Equals(message.Metadata.ParentMessageId, precedingDescriptor.MarkerId, StringComparison.Ordinal)
            || string.IsNullOrWhiteSpace(finish)
            || finish is "error" or "failed" or "interrupted" or "cancelled" or "canceled"
            || !message.Parts.OfType<OpenCodeTextMessagePart>().Any(static part => !string.IsNullOrWhiteSpace(part.Text)))
        {
            throw new InvalidDataException("Compaction region predecessor summary does not match the preceding descriptor.");
        }
    }

    private async Task<IReadOnlySet<string>> VerifyReplaySourceExistenceAsync(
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
        foreach (var sourceId in sources)
        {
            if (_removedLiveMessageRevisions.ContainsKey(sourceId))
            {
                continue;
            }

            await AddActiveTranscriptExactIdentityAsync(sourceId, cancellationToken).ConfigureAwait(false);
            var exact = await TrySendIdempotentGetAsync(
                $"/session/{Uri.EscapeDataString(sessionId)}/message/{Uri.EscapeDataString(sourceId)}",
                cancellationToken).ConfigureAwait(false);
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

        return existing;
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
        IReadOnlyDictionary<string, long> AttemptStartRevisionsByMessageId);

    private sealed record CompactionCatalogLoadResult(
        IReadOnlyList<OpenCodeCompactionRegionDescriptor> Regions,
        Dictionary<string, string> EndCursorsByMarkerId);

    private sealed record ParsedCompactionRegionDescriptor(
        OpenCodeCompactionRegionDescriptor Descriptor,
        string EndExclusiveCursor);

    private readonly record struct TranscriptBaselineCompletion(bool Installed, bool ReplacementRequired);

    private enum TranscriptLifecycleTransitionKind
    {
        MessageUpdated,
        MessageRemoved,
        PartUpdated,
        PartRemoved,
        TextDelta,
    }

    private readonly record struct TranscriptLifecycleTransition(
        TranscriptLifecycleTransitionKind Kind,
        string MessageId,
        string? PartId,
        JsonElement Value,
        string? Delta = null);
}
