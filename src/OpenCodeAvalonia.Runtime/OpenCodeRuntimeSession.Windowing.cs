using System.Collections.ObjectModel;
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
    private Task? _selectedRegionAcquisitionTask;
    private OpenCodeCompactionRegionDescriptor? _requestedCompactionRegion;
    private CancellationTokenSource? _selectedRegionCancellation;
    private long _selectedRegionGeneration;
    private long _transcriptBaselineDemandRevision;


    private LiveMessageSnapshot ConvergeBaselineWithLiveState(
        LiveMessageSnapshot fetched,
        long attemptStartRevision)
    {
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
                && removedRevision >= attemptStartRevision)
            {
                partIds.Remove(fetchedMessage.Id);
                continue;
            }

            var live = _liveMessages.FirstOrDefault(message => string.Equals(message.Id, fetchedMessage.Id, StringComparison.Ordinal));
            if (live is null)
            {
                result[fetchedMessage.Id] = fetchedMessage;
                continue;
            }

            var fetchedIds = GetLivePartIdsSnapshot(fetchedMessage, partIds);
            var liveIds = GetLivePartIdsSnapshot(live, _livePartIdsByMessageId);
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

            var mergedParts = fetchedMessage.Parts.ToList();
            var mergedIds = fetchedIds.ToList();
            for (var index = mergedIds.Count - 1; index >= 0; index--)
            {
                var fetchedPartId = mergedIds[index];
                if (_removedLivePartRevisionsByMessageId.TryGetValue(fetchedMessage.Id, out var removedFetchedParts)
                    && removedFetchedParts.TryGetValue(fetchedPartId, out var fetchedPartRemovedRevision)
                    && fetchedPartRemovedRevision >= attemptStartRevision)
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
                                 && partRemovedRevision >= attemptStartRevision;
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
                              && touchedRevision > attemptStartRevision;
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

            var metadataOwner = !optimisticPromptCoalesced
                                && optimisticPrompt is not null
                                && string.Equals(optimisticPrompt.Id, fetchedMessage.Id, StringComparison.Ordinal)
                                || _liveMessageUpdateRevisions.TryGetValue(fetchedMessage.Id, out var messageRevision)
                                && messageRevision > attemptStartRevision
                ? live
                : fetchedMessage;
            result[fetchedMessage.Id] = metadataOwner with
            {
                Parts = new ReadOnlyCollection<OpenCodeMessagePart>(mergedParts),
            };
            partIds[fetchedMessage.Id] = mergedIds;
        }

        foreach (var live in _liveMessages)
        {
            if (result.ContainsKey(live.Id)
                || fetchedById.ContainsKey(live.Id)
                || optimisticPromptCoalesced && optimisticPrompt is not null && string.Equals(live.Id, optimisticPrompt.Id, StringComparison.Ordinal)
                || (!(_liveMessageUpdateRevisions.TryGetValue(live.Id, out var messageRevision)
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
                partIds[live.Id] = GetLivePartIdsSnapshot(live, _livePartIdsByMessageId).ToList();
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
        foreach (var message in ordered)
        {
            ClearPendingLiveMessage(message.Id);
        }

        var baseline = (fetched.Baseline ?? OpenCodeTranscriptBaseline.Empty) with
        {
            CurrentMessages = ordered,
        };
        return fetched with
        {
            Messages = ordered,
            PartIdsByMessageId = partIds,
            Baseline = baseline,
        };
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
        TranscriptBaseline = TranscriptBaseline with { CurrentMessages = _liveMessages };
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
            _requestedCompactionRegion = null;
            _selectedRegionCancellation?.Cancel();
        }

        SelectedCompactionRegion = OpenCodeCompactionRegionBody.Empty;
    }

    private Task<LiveMessageSnapshot> LoadTranscriptBaselineSnapshotAsync(CancellationToken cancellationToken) =>
        GetOrStartTranscriptBaselineAcquisitionAsync(SessionId, cancellationToken);

    private async Task<LiveMessageSnapshot> LoadTranscriptBaselineSnapshotCoreAsync(
        string expectedSessionId,
        CancellationToken cancellationToken)
    {
        var catalog = await LoadCompactionCatalogAsync(expectedSessionId, cancellationToken).ConfigureAwait(false);
        var newestMarker = catalog.LastOrDefault()?.MarkerId;
        var seam = await LoadCurrentSeamAsync(expectedSessionId, newestMarker, cancellationToken).ConfigureAwait(false);
        var currentMessages = seam.Select(static value => value.Message).ToArray();
        var baseline = new OpenCodeTranscriptBaseline(catalog, currentMessages);
        return new LiveMessageSnapshot(
            baseline.CurrentMessages,
            seam.ToDictionary(
                static item => item.Message.Id,
                static item => item.PartIds.ToList(),
                StringComparer.Ordinal),
            WorkBoundaries: BuildCanonicalWorkBoundaries(currentMessages),
            WorkBoundaryFactsValid: true,
            Baseline: baseline);
    }

    private Task<LiveMessageSnapshot> GetOrStartTranscriptBaselineAcquisitionAsync(
        string expectedSessionId,
        CancellationToken cancellationToken)
    {
        lock (_transcriptAcquisitionSync)
        {
            if (_baselineAcquisitionTask is not null)
            {
                return _baselineAcquisitionTask;
            }

            _selectedRegionCancellation?.Cancel();
            var priorSelected = _selectedRegionAcquisitionTask ?? Task.CompletedTask;
            var completion = new TaskCompletionSource<LiveMessageSnapshot>(TaskCreationOptions.RunContinuationsAsynchronously);
            _baselineAcquisitionTask = completion.Task;
            _ = RunTranscriptBaselineAcquisitionAsync(
                completion,
                priorSelected,
                expectedSessionId,
                cancellationToken);
            return completion.Task;
        }
    }

    private async Task RunTranscriptBaselineAcquisitionAsync(
        TaskCompletionSource<LiveMessageSnapshot> completion,
        Task priorSelected,
        string expectedSessionId,
        CancellationToken cancellationToken)
    {
        try
        {
            await priorSelected.ConfigureAwait(false);
            while (true)
            {
                cancellationToken.ThrowIfCancellationRequested();
                long demandRevision;
                lock (_transcriptAcquisitionSync)
                {
                    demandRevision = _transcriptBaselineDemandRevision;
                }

                var snapshot = await LoadTranscriptBaselineSnapshotCoreAsync(expectedSessionId, cancellationToken).ConfigureAwait(false);
                lock (_transcriptAcquisitionSync)
                {
                    if (demandRevision == _transcriptBaselineDemandRevision)
                    {
                        completion.TrySetResult(snapshot);
                        return;
                    }
                }
            }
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
            lock (_transcriptAcquisitionSync)
            {
                if (ReferenceEquals(_baselineAcquisitionTask, completion.Task))
                {
                    _baselineAcquisitionTask = null;
                }
            }

            ReevaluateRequestedCompactionRegion();
        }
    }

    private void MarkTranscriptBaselineRequired()
    {
        lock (_transcriptAcquisitionSync)
        {
            _transcriptBaselineDemandRevision++;
            _selectedRegionCancellation?.Cancel();
        }
    }

    private static IReadOnlyList<OpenCodeTranscriptWorkBoundary> BuildCanonicalWorkBoundaries(
        IReadOnlyList<OpenCodeMessage> messages)
    {
        var promptIndexes = messages
            .Select((message, index) => (Message: message, Index: index))
            .Where(static item => IsAssistantReplyExpectedUserMessage(item.Message))
            .ToArray();
        if (promptIndexes.Length == 0)
        {
            return Array.Empty<OpenCodeTranscriptWorkBoundary>();
        }

        var boundaries = new List<OpenCodeTranscriptWorkBoundary>(promptIndexes.Length);
        for (var promptIndex = 0; promptIndex < promptIndexes.Length; promptIndex++)
        {
            var prompt = promptIndexes[promptIndex];
            var end = promptIndex + 1 < promptIndexes.Length
                ? promptIndexes[promptIndex + 1].Index
                : messages.Count;
            var assistants = messages
                .Skip(prompt.Index + 1)
                .Take(end - prompt.Index - 1)
                .Where(static message => message.Role == OpenCodeMessageRole.Assistant)
                .ToArray();
            var final = assistants.LastOrDefault(message =>
                !message.Metadata.IsSummaryMessage
                && IsTerminalAssistantTurnMessageForPrompt(message, prompt.Message.Id));
            var compactionIds = assistants
                .Where(static message => message.Parts.OfType<OpenCodeCompactionMessagePart>().Any())
                .Select(static message => message.Id)
                .ToArray();
            var intermediateIds = assistants
                .Where(message => !ReferenceEquals(message, final)
                                  && !message.Metadata.IsSummaryMessage
                                  && !compactionIds.Contains(message.Id, StringComparer.Ordinal))
                .Select(static message => message.Id)
                .ToArray();

            boundaries.Add(new OpenCodeTranscriptWorkBoundary(
                $"turn:{prompt.Message.Id}",
                prompt.Message.Id,
                intermediateIds,
                compactionIds,
                final?.Id,
                final is null
                    ? OpenCodeTranscriptWorkBoundaryStatus.Incomplete
                    : OpenCodeTranscriptWorkBoundaryStatus.Complete));
        }

        return new ReadOnlyCollection<OpenCodeTranscriptWorkBoundary>(boundaries);
    }

    private async Task<IReadOnlyList<OpenCodeCompactionRegionDescriptor>> LoadCompactionCatalogAsync(
        string sessionId,
        CancellationToken cancellationToken)
    {
        var result = new List<OpenCodeCompactionRegionDescriptor>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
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
                result.Add(ParseCompactionRegionDescriptor(item));
            }

            cursor = GetOptionalString(root, "nextCursor");
            if (cursor is not null && !seen.Add(cursor))
            {
                throw new InvalidDataException("OpenCode compaction catalog repeated an opaque cursor.");
            }
        }
        while (cursor is not null);

        return new ReadOnlyCollection<OpenCodeCompactionRegionDescriptor>(result);
    }

    private static OpenCodeCompactionRegionDescriptor ParseCompactionRegionDescriptor(JsonElement item)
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

        return new OpenCodeCompactionRegionDescriptor(
            Required(item, "startMessageID"),
            Required(item, "markerID"),
            Required(item, "endExclusiveCursor"),
            Count(item, "physicalMessageCount"),
            Count(item, "semanticMessageCount"),
            Count(item, "partCount"),
            Required(item, "summaryMessageID"),
            preview)
        {
            PrecedingSummaryMessageId = GetOptionalString(item, "precedingSummaryMessageID"),
        };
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

        var (document, nextCursor) = await SendIdempotentGetWithCursorAsync(path, cancellationToken).ConfigureAwait(false);
        using (document)
        {
            if (document.RootElement.ValueKind != JsonValueKind.Array || document.RootElement.GetArrayLength() > 50)
            {
                throw new InvalidDataException("OpenCode ordinary message route returned an invalid fixed page.");
            }

            return new MessagePage(
                document.RootElement.EnumerateArray().Select(ParseMessageWithPartIds).ToArray(),
                nextCursor);
        }
    }

    private async Task<JsonDocument> SendIdempotentGetAsync(string path, CancellationToken cancellationToken)
    {
        var result = await SendIdempotentGetWithCursorAsync(path, cancellationToken).ConfigureAwait(false);
        return result.Document;
    }

    private async Task<(JsonDocument Document, string? NextCursor)> SendIdempotentGetWithCursorAsync(
        string path,
        CancellationToken cancellationToken)
    {
        using var deadline = new CancellationTokenSource(TranscriptGetRetryPolicy.AggregateDeadline);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(
            cancellationToken,
            _disposeCts.Token,
            deadline.Token);
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                EnsureServerLeaseRunning();
                using var request = new HttpRequestMessage(HttpMethod.Get, path);
                using var response = await _httpClient!
                    .SendAsync(request, HttpCompletionOption.ResponseHeadersRead, linked.Token)
                    .ConfigureAwait(false);
                EnsureNoRedirect(_httpClient, request, response);
                await EnsureSuccessAsync(response, linked.Token).ConfigureAwait(false);
                var document = await ReadBoundedDocumentAsync(response, Facts8M, linked.Token).ConfigureAwait(false);
                var nextCursor = response.Headers.TryGetValues("X-Next-Cursor", out var values)
                    ? values.SingleOrDefault()
                    : null;
                return (document, string.IsNullOrWhiteSpace(nextCursor) ? null : nextCursor);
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
                Interlocked.Increment(ref _selectedRegionGeneration);
                lock (_transcriptAcquisitionSync)
                {
                    _requestedCompactionRegion = null;
                }
                _selectedRegionCancellation?.Cancel();
                SelectedCompactionRegion = OpenCodeCompactionRegionBody.Empty;
            }
        }
    }

    public async Task SelectCompactionRegionAsync(
        OpenCodeCompactionRegionDescriptor? descriptor,
        CancellationToken cancellationToken = default)
    {
        if (descriptor is null)
        {
            Interlocked.Increment(ref _selectedRegionGeneration);
            lock (_transcriptAcquisitionSync)
            {
                _requestedCompactionRegion = null;
                _selectedRegionCancellation?.Cancel();
                _selectedRegionCancellation?.Dispose();
                _selectedRegionCancellation = null;
            }
            SelectedCompactionRegion = OpenCodeCompactionRegionBody.Empty;
            NotifyChanged(OpenCodeSessionChangeKind.Transcript);
            return;
        }

        if (!TranscriptBaseline.Regions.Contains(descriptor))
        {
            throw new InvalidOperationException("The selected compaction region is not present in the current catalog.");
        }

        Task? acquisition;
        lock (_transcriptAcquisitionSync)
        {
            _requestedCompactionRegion = descriptor;
            if (_baselineAcquisitionTask is not null)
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
        try
        {
            var loaded = await LoadCompactionRegionBodyAsync(descriptor, selectionCancellation.Token).ConfigureAwait(false);
            if (generation == Interlocked.Read(ref _selectedRegionGeneration)
                && TranscriptBaseline.Regions.Contains(descriptor))
            {
                SelectedCompactionRegion = loaded;
            }

            completion.TrySetResult();
        }
        catch (OperationCanceledException) when (selectionCancellation.IsCancellationRequested)
        {
            completion.TrySetResult();
        }
        catch (Exception exception)
        {
            if (generation == Interlocked.Read(ref _selectedRegionGeneration))
            {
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
                                               && _requestedCompactionRegion is { } requested
                                               && !Equals(requested, descriptor);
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
            if (_baselineAcquisitionTask is not null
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

    private async Task<OpenCodeCompactionRegionBody> LoadCompactionRegionBodyAsync(
        OpenCodeCompactionRegionDescriptor descriptor,
        CancellationToken cancellationToken)
    {
        var pages = new List<IReadOnlyList<ParsedMessage>>();
        var cursor = descriptor.EndExclusiveCursor;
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
        ordered = ordered.Skip(start).Take(descriptor.PhysicalMessageCount).ToList();
        if (ordered.Count != descriptor.PhysicalMessageCount)
        {
            throw new InvalidDataException("Compaction region physical count does not match ordinary message bodies.");
        }

        OpenCodeMessage? preceding = null;
        if (descriptor.PrecedingSummaryMessageId is { Length: > 0 } precedingId)
        {
            using var exact = await SendIdempotentGetAsync(
                $"/session/{Uri.EscapeDataString(SessionId)}/message/{Uri.EscapeDataString(precedingId)}",
                cancellationToken).ConfigureAwait(false);
            preceding = ParseMessage(exact.RootElement);
        }

        return new OpenCodeCompactionRegionBody(
            descriptor,
            OpenCodeCompactionRegionBodyStatus.Complete,
            ordered.Select(static item => item.Message).ToArray())
        {
            PrecedingSummaryMessage = preceding,
            WorkBoundaries = BuildCanonicalWorkBoundaries(ordered.Select(static item => item.Message).ToArray()),
        };
    }

    public async Task DrainPresentationAsync(CancellationToken cancellationToken = default)
    {
        Task drain;
        lock (_transcriptPresentationSync)
        {
            drain = _presentationDrainTask;
        }

        await drain.WaitAsync(cancellationToken).ConfigureAwait(false);
    }

    private sealed record MessagePage(IReadOnlyList<ParsedMessage> Messages, string? NextCursor);
}
