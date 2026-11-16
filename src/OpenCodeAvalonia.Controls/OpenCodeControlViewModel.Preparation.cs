using System.Collections.ObjectModel;
using System.Diagnostics;
using Avalonia.Threading;
using OpenCodeAvalonia.Core;

namespace OpenCodeAvalonia.Controls;

internal sealed partial class OpenCodeControlViewModel
{
    private sealed record PreparationRequest(IOpenCodeSession Session, OpenCodeTranscriptInput Input,
        OpenCodeControlPresentationLifetime Lifetime, OpenCodeTranscriptDemand Demand,
        OpenCodeFeatureToggles Toggles, bool Diagnostics, long Generation, long DataEpoch);

    private readonly object _preparationGate = new();
    private readonly HashSet<Task> _preparationOperations = [];
    private PreparationRequest? _pendingPreparation;
    private PreparationRequest? _latestPreparationRequest;
    private OpenCodeTranscriptInput? _latestTranscriptInput;
    private IReadOnlyDictionary<string, OpenCodeMessage> _latestSourceInventory = new Dictionary<string, OpenCodeMessage>();
    private CancellationTokenSource? _preparationCancellation;
    private Task? _currentPreparation;
    private PreparationRequest? _pendingLivePreparation;
    private Task? _currentLivePreparation;
    private long _preparationGeneration;
    private bool _isTranscriptPreparing;
    private readonly Dictionary<string, OpenCodeTranscriptNode> _mountedNodes = new(StringComparer.Ordinal);
    private readonly Dictionary<(string MessageId, int Ordinal), string> _acceptedMarkdownDemand = [];
    private readonly Dictionary<(string MessageId, int Ordinal), string> _markdownDemandOwners = [];
    private readonly Dictionary<string, OpenCodeMessage> _acceptedMarkdownSources = new(StringComparer.Ordinal);

    public bool IsTranscriptPreparing => _isTranscriptPreparing;
    internal string? FocusedTranscriptMessageId { get; set; }
    internal Action<bool>? TranscriptPreparationStateChanged { get; set; }
    internal Func<OpenCodeControlPresentationLifetime, Action, CancellationToken, Task>? CommitTranscriptPresentationAsync { get; set; }
    internal Action<Exception>? TranscriptPreparationFailed { get; set; }

    private void SetTranscriptPreparing(bool value)
    {
        if (!SetField(ref _isTranscriptPreparing, value, nameof(IsTranscriptPreparing))) return;
        TranscriptPreparationStateChanged?.Invoke(value);
    }

    // UI thread required. Capture facts and local intent; no projection, parse or
    // bindable-child construction is allowed on this entry path.
    private void RequestTranscriptPreparation(IOpenCodeSession session, OpenCodeFeatureToggles toggles, bool diagnostics)
    {
        if (_streamingMarkdownPresentationLifetime is not { } lifetime || !ReferenceEquals(lifetime.Session, session)) return;
        var input = session.CaptureTranscriptInput();
        if (_latestPreparationRequest is { } old && (old.Input.SessionId != input.SessionId
            || old.Toggles != toggles || old.Diagnostics != diagnostics || !ReferenceEquals(old.Lifetime, lifetime)))
        {
            CancelTranscriptPreparation(clearPending: true);
            _acceptedMarkdownDemand.Clear();
            _markdownDemandOwners.Clear();
            _acceptedMarkdownSources.Clear();
            _ = _streamingMarkdownRenderCoordinator.ClearAsync();
            if (old.Input.SessionId != input.SessionId)
            {
                _ = ClearRenderCaches();
                Messages.Clear(); _messagesById.Clear(); _mountedNodes.Clear();
            }
        }
        _latestTranscriptInput = input;
        RevokeRemovedTranscriptSources(input);
        var expansion = _detailExpansionOverrides.ToDictionary(pair => pair.Key, pair => pair.Value.IsExpanded, StringComparer.Ordinal);
        foreach (var detail in Messages.SelectMany(EnumerateExpandableTranscriptDetails))
            if (detail is not OpenCodeCompactionSummaryViewItem) expansion[detail.ExpansionKey] = detail.IsExpanded;
        var selectedMarker = Messages.SelectMany(message => message.Blocks).Select(block => block.CompactionSummary)
            .FirstOrDefault(summary => summary?.IsExpanded == true && summary.CanRecall)?.Descriptor?.MarkerId;
        var mounted = Messages.SelectMany(message => EnumeratePresentedMessages([message]))
            .Where(message => message.HasRenderState).GroupBy(message => message.Id, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.First().RenderFingerprint, StringComparer.Ordinal);
        var demand = new OpenCodeTranscriptDemand(expansion, selectedMarker, FocusedTranscriptMessageId, mounted);
        long dataEpoch;
        lock (_renderDataGate) dataEpoch = _renderDataEpoch;
        var request = new PreparationRequest(session, input, lifetime, demand, toggles, diagnostics, _preparationGeneration, dataEpoch);
        _latestPreparationRequest = _pendingPreparation = request;
        _pendingLivePreparation = request;
        if (Messages.Count == 0) SetTranscriptPreparing(true);
        StartPreparationIfNeeded();
        StartLivePreparationIfNeeded();
    }

    private void RevokeRemovedTranscriptSources(OpenCodeTranscriptInput input)
    {
        var inventory = OpenCodeTranscriptPreparation.SourceInventory(input);
        _latestSourceInventory = inventory;
        foreach (var id in _acceptedMarkdownSources.Keys.ToArray())
        {
            if (inventory.TryGetValue(id, out var current) && HaveSameTextDependencies(current, _acceptedMarkdownSources[id]))
            {
                _acceptedMarkdownSources[id] = current;
                continue;
            }
            foreach (var key in _acceptedMarkdownDemand.Keys.Where(key => _markdownDemandOwners.GetValueOrDefault(key) == id).ToArray())
            { _acceptedMarkdownDemand.Remove(key); _markdownDemandOwners.Remove(key); }
            _acceptedMarkdownSources.Remove(id);
        }
        var revoked = _mountedNodes.Values.Where(node => !SourceIsAvailable(node.Description.Source, input, inventory))
            .Select(node => node.Description.Source.Id).ToHashSet(StringComparer.Ordinal);
        if (revoked.Count > 0)
        {
            foreach (var root in Messages.ToArray())
                if (revoked.Contains(root.Id)) { Messages.Remove(root); _messagesById.Remove(root.Id); }
            foreach (var node in _mountedNodes.Values.ToArray())
                if (node.Children.Any(child => revoked.Contains(child.Description.Source.Id)))
                {
                    var host = GetMessage(node.Description.Source.Id);
                    foreach (var block in host?.Blocks ?? [])
                    {
                        block.Working?.SetPreparedMessages([]);
                        block.CompactionSummary?.ResetVolatileState();
                    }
                }
            foreach (var id in revoked) _mountedNodes.Remove(id);
            _ = RetireMessageRenderStatesAsync(revoked);
        }
        PrunePhysicallyRetiredPresentationOwners(input.RetiredOwnerIds);
    }

    private static bool SourceIsAvailable(OpenCodeMessage source, OpenCodeTranscriptInput input, IReadOnlyDictionary<string, OpenCodeMessage> inventory, bool checkText = false)
    {
        if (input.RetiredOwnerIds.Contains(source.Id)) return false;
        if (source.Parts.FirstOrDefault() is OpenCodeWorkingSpanMessagePart working)
            return working.Messages.All(message => SourceIsAvailable(message, input, inventory, checkText));
        if (source.Parts.FirstOrDefault() is OpenCodeCompactionSummaryMessagePart summary)
            return summary.Descriptor is { } descriptor && !input.RetiredOwnerIds.Contains(descriptor.MarkerId)
                && input.Baseline?.Regions.Contains(descriptor) == true;
        if (source.Parts.FirstOrDefault() is OpenCodeRetrySegmentMessagePart retry) source = retry.Source;
        var candidate = inventory.GetValueOrDefault(source.Id)
            ?? input.Baseline?.CurrentRows.FirstOrDefault(row => row.StableId == source.Id)?.Message
            ?? input.SelectedRegion.Rows.FirstOrDefault(row => row.StableId == source.Id)?.Message;
        return candidate is not null && !input.RetiredOwnerIds.Contains(candidate.Id)
            && (!checkText || HaveSameTextDependencies(source, candidate));
    }

    // Dependency comparison, not a second demand/coalescing scanner. Native capture
    // may replace normalized wrappers for unchanged source text on every event.
    private static bool HaveSameTextDependencies(OpenCodeMessage left, OpenCodeMessage right)
    {
        if (left.Metadata.Notice != right.Metadata.Notice || left.Metadata.BackgroundResult != right.Metadata.BackgroundResult
            || left.Parts.Count != right.Parts.Count) return false;
        for (var index = 0; index < left.Parts.Count; index++)
        {
            var a = left.Parts[index]; var b = right.Parts[index];
            if (a.GetType() != b.GetType()) return false;
            if (a is OpenCodeTextMessagePart text && b is OpenCodeTextMessagePart old
                && (text.Text != old.Text || text.Format != old.Format
                    || text.Metadata.GetValueOrDefault("source") != old.Metadata.GetValueOrDefault("source"))) return false;
            if (a is OpenCodeReasoningMessagePart reasoning && b is OpenCodeReasoningMessagePart oldReasoning
                && (reasoning.Text != oldReasoning.Text || reasoning.CompletedAt != oldReasoning.CompletedAt)) return false;
            if (a is OpenCodeToolMessagePart tool && b is OpenCodeToolMessagePart oldTool
                && (tool.Status != oldTool.Status || tool.Summary != oldTool.Summary || tool.Input != oldTool.Input || tool.ErrorText != oldTool.ErrorText)) return false;
        }
        return true;
    }

    private void StartPreparationIfNeeded()
    {
        if (_currentPreparation is not null || _pendingPreparation is not { } request) return;
        _pendingPreparation = null;
        var cancellation = _preparationCancellation = new();
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _currentPreparation = completion.Task;
        lock (_preparationGate) _preparationOperations.Add(completion.Task);
        _ = RunPreparationAsync(request, cancellation, completion);
    }

    private async Task RunPreparationAsync(PreparationRequest request, CancellationTokenSource cancellation, TaskCompletionSource completion)
    {
        // This dictionary is temporary batch ownership, not another retention cache.
        // Eviction while a large cold scope is preparing cannot restart earlier work.
        var prepared = new Dictionary<OpenCodeMarkdownRenderRequest, OpenCodeMarkdownParseResult>();
        var token = cancellation.Token;
        try
        {
            var projection = await ProjectAsync(request).ConfigureAwait(false);
            await PrepareAsync(projection, request).ConfigureAwait(false);
            // Coalesce a busy producer's latest input without throwing away the stable
            // history already prepared. Live text never participates in settled waits.
            var pending = await request.Lifetime.Dispatcher.InvokeAsync(() =>
            {
                var next = _pendingPreparation;
                _pendingPreparation = null;
                return next;
            }, DispatcherPriority.Background);
            if (pending is not null)
            {
                request = pending;
                projection = await ProjectAsync(request).ConfigureAwait(false);
                await PrepareAsync(projection, request).ConfigureAwait(false);
            }
            token.ThrowIfCancellationRequested();
            await PublishPreparedTranscriptAsync(request, projection, prepared, token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) { }
        catch (Exception error)
        {
            await request.Lifetime.Dispatcher.InvokeAsync(() =>
            {
                if (IsCurrentPreparation(request))
                {
                    SetTranscriptPreparing(false);
                    TranscriptPreparationFailed?.Invoke(error);
                }
            }, DispatcherPriority.Background);
        }
        finally
        {
            prepared.Clear();
            await request.Lifetime.Dispatcher.InvokeAsync(() =>
            {
                if (ReferenceEquals(_preparationCancellation, cancellation))
                {
                    _preparationCancellation = null;
                    _currentPreparation = null;
                }
                cancellation.Dispose();
                lock (_preparationGate) _preparationOperations.Remove(completion.Task);
                completion.TrySetResult();
                StartPreparationIfNeeded();
            }, DispatcherPriority.Background);
        }

        Task<OpenCodeTranscriptProjectionData> ProjectAsync(PreparationRequest captured) => Task.Run(() =>
        {
            token.ThrowIfCancellationRequested();
            var projection = OpenCodeTranscriptPreparation.Project(captured.Input, captured.Demand, captured.Toggles, captured.Diagnostics,
                (message, options, suppress, streaming) => DescribeMessage(message, options, suppress, streaming, captured.DataEpoch));
            token.ThrowIfCancellationRequested();
            return projection;
        }, token);

        async Task PrepareAsync(OpenCodeTranscriptProjectionData projection, PreparationRequest captured)
        {
            await captured.Lifetime.Dispatcher.InvokeAsync(() =>
            {
                if (!IsCurrentPreparation(captured)) throw new OperationCanceledException();
                var sources = projection.Sources;
                var latestSources = _latestSourceInventory;
                foreach (var node in OpenCodeTranscriptPreparation.EnumerateNodes(projection.Nodes))
                {
                    var source = node.Description.Source;
                    var canonicalId = source.Parts.FirstOrDefault() is OpenCodeRetrySegmentMessagePart retry ? retry.Source.Id : source.Id;
                    if (sources.TryGetValue(canonicalId, out var canonical)
                        && latestSources.TryGetValue(canonicalId, out var latest) && HaveSameTextDependencies(canonical, latest))
                    {
                        _acceptedMarkdownSources[canonicalId] = canonical;
                        foreach (var markdown in node.Description.Markdown)
                        {
                            _acceptedMarkdownDemand[(markdown.MessageId, markdown.BlockOrdinal)] = markdown.Markdown;
                            _markdownDemandOwners[(markdown.MessageId, markdown.BlockOrdinal)] = canonicalId;
                        }
                    }
                    if (node.SelectedBody)
                    {
                        var summary = GetMessage(source.Id)?.Blocks.Select(block => block.CompactionSummary).FirstOrDefault(detail => detail is not null);
                        summary?.SetSourceMessageIds(node.Children.SelectMany(child => OpenCodeTranscriptProjection.EnumerateProjectedSourceIds(child.Description.Source))
                            .Distinct(StringComparer.Ordinal).ToArray());
                    }
                }
            }, DispatcherPriority.Background);
            foreach (var node in OpenCodeTranscriptPreparation.EnumerateNodes(projection.Nodes))
            {
                token.ThrowIfCancellationRequested();
                if (captured.Demand.MountedFingerprints.TryGetValue(node.Description.Source.Id, out var fingerprint)
                    && fingerprint == node.Description.Fingerprint) continue;
                foreach (var markdown in node.Description.Markdown)
                {
                    if (prepared.ContainsKey(markdown)) continue;
                    if (node.Streaming)
                    {
                        // The independently yielding progressive scope owns new live
                        // requests; a held settled batch cannot move its slot backwards.
                        prepared[markdown] = TryGetMarkdown(markdown, out var accepted) ? accepted : OpenCodeMarkdownRenderer.EmptyResult;
                        continue;
                    }
                    if (!TryGetMarkdown(markdown, out var result))
                    {
                        result = await _streamingMarkdownRenderCoordinator.PrepareAsync(markdown, captured.Lifetime, token).ConfigureAwait(false);
                        token.ThrowIfCancellationRequested();
                    }
                    prepared[markdown] = result;
                }
            }
        }
    }

    private bool IsCurrentPreparation(PreparationRequest request) => request.Generation == _preparationGeneration
        && ReferenceEquals(request.Lifetime, _streamingMarkdownPresentationLifetime)
        && _latestTranscriptInput?.SessionId == request.Input.SessionId;

    private static bool SameTranscriptTopology(OpenCodeTranscriptInput prepared, OpenCodeTranscriptInput latest)
    {
        if ((prepared.Baseline is null) != (latest.Baseline is null)) return false;
        if (prepared.Baseline is not { } baseline)
            return prepared.Messages.Select(message => message.Id).SequenceEqual(latest.Messages.Select(message => message.Id));
        var current = latest.Baseline!;
        return baseline.Regions.SequenceEqual(current.Regions)
            && baseline.CurrentRows.Select(row => (row.StableId, row.Kind, row.Message.Metadata.IsSummaryMessage, row.Message.Metadata.PendingInput?.Id, row.Message.Metadata.Failure is not null))
                .SequenceEqual(current.CurrentRows.Select(row => (row.StableId, row.Kind, row.Message.Metadata.IsSummaryMessage, row.Message.Metadata.PendingInput?.Id, row.Message.Metadata.Failure is not null)))
            && prepared.SelectedRegion.Descriptor == latest.SelectedRegion.Descriptor
            && prepared.SelectedRegion.Status == latest.SelectedRegion.Status;
    }

    private async Task PublishPreparedTranscriptAsync(PreparationRequest request, OpenCodeTranscriptProjectionData projection,
        IReadOnlyDictionary<OpenCodeMarkdownRenderRequest, OpenCodeMarkdownParseResult> prepared, CancellationToken token)
    {
        var dispatcher = request.Lifetime.Dispatcher;
        var watch = Stopwatch.StartNew();
        var changed = 0;
        var exposeDetails = new List<Action>();
        var existingRows = await dispatcher.InvokeAsync(() => EnumeratePresentedMessages(Messages)
            .GroupBy(message => message.Id, StringComparer.Ordinal).ToDictionary(group => group.Key, group => group.First(), StringComparer.Ordinal), DispatcherPriority.Background);
        string? beforeTailId = null;
        int? beforeTailFingerprint = null;
        var nextIds = projection.Nodes.Select(node => node.Description.Source.Id).ToHashSet(StringComparer.Ordinal);
        await OnUi(() =>
        {
            beforeTailId = Messages.LastOrDefault()?.Id;
            beforeTailFingerprint = Messages.LastOrDefault()?.RenderFingerprint;
            var inventory = _latestSourceInventory;
            if (projection.Nodes.Any(node => !SourceIsAvailable(node.Description.Source, _latestTranscriptInput!, inventory))) throw new OperationCanceledException();
            foreach (var (markdown, result) in prepared)
                if (_acceptedMarkdownDemand.GetValueOrDefault((markdown.MessageId, markdown.BlockOrdinal)) == markdown.Markdown
                    && !ReferenceEquals(result, OpenCodeMarkdownRenderer.EmptyResult))
                    CacheMarkdownParseResult(markdown.MessageId, markdown.Markdown, result);
            ReconcileMaterializedPresentationOwners(projection.Input, projection.Current);
            foreach (var stale in Messages.Where(message => !nextIds.Contains(message.Id)).ToArray())
            { Messages.Remove(stale); _messagesById.Remove(stale.Id); }
        }).ConfigureAwait(false);

        for (var index = 0; index < projection.Nodes.Count; index++)
            await StageNodeAsync(projection.Nodes[index], Messages, index, false).ConfigureAwait(false);

        await OnUi(() =>
        {
            var mountedIds = OpenCodeTranscriptPreparation.EnumerateNodes(projection.Nodes).Select(node => node.Description.Source.Id).ToHashSet(StringComparer.Ordinal);
            foreach (var id in _mountedNodes.Keys.Where(id => !mountedIds.Contains(id)).ToArray()) _mountedNodes.Remove(id);
            SyncToolChildSessionNavigationTargets(projection.Tasks, request.Toggles.ShowChildSessions);
            SyncInlineThinkingIndicator(transcriptSynced: true);
            _contextTokenCount = ExtractLatestContextTokenCount(projection.Input.Messages);
            RefreshContextSizeText();
            _lastProjectionDiagnostics = BuildProjectionDiagnostics(projection.Input.Messages, projection.Current,
                projection.Nodes.FirstOrDefault()?.Options ?? default, new());
            UpdateRenderApplyDiagnostics(projection.Nodes.Count, new(projection.Nodes.Count, changed, projection.Nodes.Count - changed),
                beforeTailId, beforeTailFingerprint, watch.Elapsed.TotalMilliseconds);
        }).ConfigureAwait(false);
        void ExposeDetails()
        {
            if (!IsCurrentPreparation(request) || !SameTranscriptTopology(projection.Input, _latestTranscriptInput!)) throw new OperationCanceledException();
            var inventory = _latestSourceInventory;
            if (OpenCodeTranscriptPreparation.EnumerateNodes(projection.Nodes).Where(node => !node.Streaming)
                .Any(node => !SourceIsAvailable(node.Description.Source, _latestTranscriptInput!, inventory, checkText: true)))
                throw new OperationCanceledException();
            foreach (var expose in exposeDetails) expose();
        }
        if (CommitTranscriptPresentationAsync is { } commit) await commit(request.Lifetime, ExposeDetails, token).ConfigureAwait(false);
        else await OnUi(ExposeDetails).ConfigureAwait(false);
        await OnUi(() =>
        {
            SetTranscriptPreparing(false);
            _pendingLivePreparation = _latestPreparationRequest;
            StartLivePreparationIfNeeded();
        }).ConfigureAwait(false);

        async Task OnUi(Action action)
        {
            await dispatcher.InvokeAsync(() =>
            {
                token.ThrowIfCancellationRequested();
                if (!IsCurrentPreparation(request) || !SameTranscriptTopology(projection.Input, _latestTranscriptInput!)) throw new OperationCanceledException();
                action();
            }, DispatcherPriority.Background);
        }

        async Task StageNodeAsync(OpenCodeTranscriptNode node, ObservableCollection<OpenCodeMessageViewItem> target, int index, bool tight)
        {
            OpenCodeMessageViewItem item = null!;
            ObservableCollection<OpenCodeMessageViewItem>? children = null;
            OpenCodeWorkingSpanViewItem? working = null;
            OpenCodeCompactionSummaryViewItem? summary = null;
            await OnUi(() =>
            {
                var source = node.Description.Source;
                if (!node.Streaming && !SourceIsAvailable(source, _latestTranscriptInput!, _latestSourceInventory, checkText: true))
                    throw new OperationCanceledException();
                item = existingRows.GetValueOrDefault(source.Id) ?? new(source.Id);
                if (node.Streaming && GetMessage(source.Id) is { } latestLive && _mountedNodes.TryGetValue(source.Id, out var latestNode)
                    && latestNode.Streaming && latestNode.Description.Fingerprint != node.Description.Fingerprint)
                {
                    // A progressive commit overtook this settled batch. Keep its newer
                    // accepted row; a stable-history commit must not roll live text back.
                    item = latestLive;
                    node = latestNode;
                    source = node.Description.Source;
                }
                var previousNode = _mountedNodes.GetValueOrDefault(source.Id);
                var previousWorking = item.Blocks.Select(block => block.Working).FirstOrDefault(detail => detail is not null);
                var previousSummary = item.Blocks.Select(block => block.CompactionSummary).FirstOrDefault(detail => detail is not null);
                if (!item.HasRenderState || item.RenderFingerprint != node.Description.Fingerprint)
                {
                    item.Apply(OpenCodeMessageRenderState.Create(source, node.Options, node.Description.Fingerprint, node.SuppressEmpty,
                        markdown => prepared.TryGetValue(markdown, out var parsed) ? parsed
                            : throw new InvalidOperationException("A settled transcript block was not prepared."),
                        RestoreToolExpansionOverride, RestoreTranscriptDetailExpansionOverride, node.Description));
                    if (ReferenceEquals(target, Messages)) changed++;
                }
                item.SetUsesTightTrailingSpacing(tight);
                foreach (var detail in GetExpandableTranscriptDetails(item))
                    if (request.Demand.Expansion.TryGetValue(detail.ExpansionKey, out var expanded)) detail.RestoreExpansionState(expanded, true);
                _mountedNodes[source.Id] = node;
                if (ReferenceEquals(target, Messages)) _messagesById[source.Id] = item;
                if (index >= target.Count || !ReferenceEquals(target[index], item))
                {
                    var oldIndex = target.IndexOf(item);
                    if (oldIndex >= 0) target.Move(oldIndex, index);
                    else target.Insert(index, item);
                }
                working = item.Blocks.Select(block => block.Working).FirstOrDefault(detail => detail is not null);
                summary = item.Blocks.Select(block => block.CompactionSummary).FirstOrDefault(detail => detail is not null);
                if (working is not null)
                {
                    working.RestoreExpansionState(node.Expanded, request.Demand.Expansion.ContainsKey(working.ExpansionKey));
                    if (node.Expanded)
                    {
                        children = ReferenceEquals(previousWorking, working) ? working.MaterializedMessages as ObservableCollection<OpenCodeMessageViewItem> : null;
                        var newDemand = children is null || previousNode?.Expanded != true;
                        working.SetPreparedMessages(children ??= new(), preparing: newDemand);
                    }
                    else working.SetPreparedMessages([]);
                }
                if (summary is not null)
                {
                    summary.RestoreExpansionState(node.Expanded, node.Expanded);
                    if (node.SelectedBody)
                    {
                        var newDemand = previousNode?.SelectedBody != true || !ReferenceEquals(previousSummary, summary);
                        summary.SetRecallState(projection.Input.SelectedRegion, preparing: newDemand && projection.Input.SelectedRegion.Status == OpenCodeCompactionRegionBodyStatus.Complete);
                        if (projection.Input.SelectedRegion.Status == OpenCodeCompactionRegionBodyStatus.Complete)
                        {
                            children = ReferenceEquals(previousSummary, summary) ? summary.Messages as ObservableCollection<OpenCodeMessageViewItem> : null;
                            summary.SetStagedMessages(children ??= new());
                        }
                    }
                    else summary.ResetVolatileState();
                }
                if (children is not null)
                {
                    var childIds = node.Children.Select(child => child.Description.Source.Id).ToHashSet(StringComparer.Ordinal);
                    foreach (var stale in children.Where(child => !childIds.Contains(child.Id)).ToArray()) children.Remove(stale);
                }
            }).ConfigureAwait(false);
            if (children is not null)
            {
                for (var child = 0; child < node.Children.Count; child++)
                    await StageNodeAsync(node.Children[child], children, child, working is not null && child == node.Children.Count - 1).ConfigureAwait(false);
                await OnUi(() =>
                {
                    exposeDetails.Add(() =>
                    {
                        working?.SetPreparedMessages(children);
                        if (summary is not null) summary.SetPreparedMessages(children,
                            node.Children.SelectMany(child => OpenCodeTranscriptProjection.EnumerateProjectedSourceIds(child.Description.Source)).Distinct(StringComparer.Ordinal).ToArray());
                    });
                }).ConfigureAwait(false);
            }
        }
    }

    private void RefreshTranscriptDemand()
    {
        if (_latestPreparationRequest is not { } request) return;
        CancelTranscriptPreparation(clearPending: true);
        RequestTranscriptPreparation(request.Session, request.Toggles, request.Diagnostics);
    }

    private void CancelTranscriptPreparation(bool clearPending)
    {
        ++_preparationGeneration;
        _preparationCancellation?.Cancel();
        if (clearPending) { _pendingPreparation = null; _pendingLivePreparation = null; }
    }

    private Task DrainPreparationAsync()
    {
        lock (_preparationGate) return Task.WhenAll(_preparationOperations);
    }

    private void StartLivePreparationIfNeeded()
    {
        if (_currentLivePreparation is not null || _pendingLivePreparation is not { } request) return;
        _pendingLivePreparation = null;
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _currentLivePreparation = completion.Task;
        lock (_preparationGate) _preparationOperations.Add(completion.Task);
        _ = PrepareLiveAsync(request, completion);
    }

    private async Task PrepareLiveAsync(PreparationRequest request, TaskCompletionSource completion)
    {
        try
        {
            // A replaceable progressive scope shares projection, descriptions, caches
            // and renderer with settled work, but never waits behind a cold detail body.
            var projection = await Task.Run(() => OpenCodeTranscriptPreparation.Project(request.Input, request.Demand,
                request.Toggles, request.Diagnostics,
                (message, options, suppress, streaming) => DescribeMessage(message, options, suppress, streaming, request.DataEpoch))).ConfigureAwait(false);
            await request.Lifetime.Dispatcher.InvokeAsync(() =>
            {
                if (!IsCurrentPreparation(request) || !ReferenceEquals(request, _latestPreparationRequest)) return;
                var visible = projection.Nodes.Select(candidate => candidate.Description.Source.Id).ToHashSet(StringComparer.Ordinal);
                foreach (var retired in Messages.Where(message => !visible.Contains(message.Id)).ToArray())
                { Messages.Remove(retired); _messagesById.Remove(retired.Id); }
            }, DispatcherPriority.Background);
            var node = projection.Nodes.LastOrDefault(candidate => candidate.Streaming);
            if (node is null) return;
            var results = new Dictionary<OpenCodeMarkdownRenderRequest, OpenCodeMarkdownParseResult>();
            var admitted = await request.Lifetime.Dispatcher.InvokeAsync(() =>
            {
                if (!IsCurrentPreparation(request) || !ReferenceEquals(request, _latestPreparationRequest)) return false;
                var inventory = projection.Sources;
                var source = node.Description.Source.Parts.FirstOrDefault() is OpenCodeRetrySegmentMessagePart retry ? retry.Source : node.Description.Source;
                if (inventory.TryGetValue(source.Id, out var canonical)) _acceptedMarkdownSources[source.Id] = canonical;
                foreach (var markdown in node.Description.Markdown)
                {
                    _acceptedMarkdownDemand[(markdown.MessageId, markdown.BlockOrdinal)] = markdown.Markdown;
                    _markdownDemandOwners[(markdown.MessageId, markdown.BlockOrdinal)] = source.Id;
                }
                return true;
            }, DispatcherPriority.Background);
            if (!admitted) return;
            foreach (var markdown in node.Description.Markdown)
                results[markdown] = TryGetMarkdown(markdown, out var cached) ? cached
                    : _streamingMarkdownRenderCoordinator.GetOrSchedule(markdown.MessageId, markdown.BlockOrdinal, markdown.Markdown, request.Lifetime);
            await request.Lifetime.Dispatcher.InvokeAsync(() =>
            {
                if (!IsCurrentPreparation(request) || !ReferenceEquals(request, _latestPreparationRequest) || IsTranscriptPreparing) return;
                var index = projection.Nodes.ToList().IndexOf(node);
                // Stable topology is reconciled by the settled scope. The progressive
                // scope can update its mounted tail or append only at its correct slot.
                if (index > Messages.Count || index < Messages.Count && Messages[index].Id != node.Description.Source.Id) return;
                if (projection.Nodes.Take(index).Where((candidate, position) => position >= Messages.Count || Messages[position].Id != candidate.Description.Source.Id).Any()) return;
                var item = GetMessage(node.Description.Source.Id) ?? new(node.Description.Source.Id);
                if (!item.HasRenderState || item.RenderFingerprint != node.Description.Fingerprint)
                    item.Apply(OpenCodeMessageRenderState.Create(node.Description.Source, node.Options, node.Description.Fingerprint,
                        node.SuppressEmpty, markdown => results[markdown], RestoreToolExpansionOverride, RestoreTranscriptDetailExpansionOverride, node.Description));
                _mountedNodes[item.Id] = node;
                _messagesById[item.Id] = item;
                if (index == Messages.Count) Messages.Add(item);
                SyncInlineThinkingIndicator();
            }, DispatcherPriority.Background);
        }
        catch (OperationCanceledException) { }
        catch (Exception error)
        {
            await request.Lifetime.Dispatcher.InvokeAsync(() =>
            { if (IsCurrentPreparation(request)) TranscriptPreparationFailed?.Invoke(error); }, DispatcherPriority.Background);
        }
        finally
        {
            await request.Lifetime.Dispatcher.InvokeAsync(() =>
            {
                _currentLivePreparation = null;
                lock (_preparationGate) _preparationOperations.Remove(completion.Task);
                completion.TrySetResult();
                StartLivePreparationIfNeeded();
            }, DispatcherPriority.Background);
        }
    }
}
