using System.Collections.ObjectModel;
using System.Diagnostics;
using Avalonia.Threading;
using TurnInlay.Core;

namespace TurnInlay.Controls;

internal sealed partial class AgentSessionViewViewModel
{
    private sealed record PreparationRequest(TurnInlayTranscriptInput Input,
        IReadOnlyList<TurnInlaySessionBoundTask> Tasks, IReadOnlyDictionary<string, TurnInlayMessage> Sources,
        Lazy<TurnInlayCurrentTranscriptProjection> Current,
        AgentSessionViewPresentationLifetime Lifetime, TurnInlayTranscriptDemand Demand,
        TurnInlayFeatureToggles Toggles, bool Diagnostics, long Generation, long DataEpoch, AgentSessionViewSyncScope Scope);

    private readonly object _preparationGate = new();
    private readonly HashSet<Task> _preparationOperations = [];
    private PreparationRequest? _pendingPreparation;
    private TaskCompletionSource? _pendingPreparationCompletion;
    private PreparationRequest? _latestPreparationRequest;
    private TurnInlayTranscriptInput? _latestTranscriptInput;
    private IReadOnlyDictionary<string, TurnInlayMessage> _latestSourceInventory = new Dictionary<string, TurnInlayMessage>();
    private CancellationTokenSource? _preparationCancellation;
    private Task? _currentPreparation;
    private PreparationRequest? _pendingLivePreparation;
    private TaskCompletionSource? _pendingLivePreparationCompletion;
    private Task? _currentLivePreparation;
    private long _preparationGeneration;
    private bool _isTranscriptPreparing;
    private readonly Dictionary<string, TurnInlayTranscriptNode> _mountedNodes = new(StringComparer.Ordinal);
    private readonly Dictionary<(string MessageId, int Ordinal), string> _acceptedMarkdownDemand = [];
    private readonly Dictionary<(string MessageId, int Ordinal), string> _markdownDemandOwners = [];
    private readonly Dictionary<string, TurnInlayMessage> _acceptedMarkdownSources = new(StringComparer.Ordinal);

    public bool IsTranscriptPreparing => _isTranscriptPreparing;
    internal string? FocusedTranscriptMessageId { get; set; }
    internal Action<bool>? TranscriptPreparationStateChanged { get; set; }
    internal Func<AgentSessionViewPresentationLifetime, AgentSessionViewSyncScope, Action, CancellationToken, Task>? CommitTranscriptPresentationAsync { get; set; }
    internal Action<Exception>? TranscriptPreparationFailed { get; set; }

    private void SetTranscriptPreparing(bool value)
    {
        if (!SetField(ref _isTranscriptPreparing, value, nameof(IsTranscriptPreparing))) return;
        TranscriptPreparationStateChanged?.Invoke(value);
    }

    // UI thread required. Reconcile source membership and capture local intent;
    // semantic row projection, parsing and bindable children belong to the lanes.
    private void RequestTranscriptPreparation(ITurnInlaySession session, TurnInlayTranscriptInput input,
        IReadOnlyList<TurnInlaySessionBoundTask> tasks, TurnInlayFeatureToggles toggles, bool diagnostics, AgentSessionViewSyncScope scope)
    {
        if (_streamingMarkdownPresentationLifetime is not { } lifetime || !ReferenceEquals(lifetime.Session, session)) return;
        if (_latestPreparationRequest is { } old && (old.Input.SessionId != input.SessionId
            || old.Input.Capabilities != input.Capabilities || old.Toggles != toggles
            || old.Diagnostics != diagnostics || !ReferenceEquals(old.Lifetime, lifetime)))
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
        var inventory = TurnInlayTranscriptPreparation.SourceInventory(input);
        RevokeRemovedTranscriptSources(input, inventory);
        _latestTranscriptInput = input;
        var expansion = _detailExpansionOverrides.ToDictionary(pair => pair.Key, pair => pair.Value.IsExpanded, StringComparer.Ordinal);
        foreach (var detail in Messages.SelectMany(EnumerateExpandableTranscriptDetails))
            if (detail is not TurnInlayCompactionSummaryViewItem && detail.HasOperatorExpansionState)
                expansion[detail.ExpansionKey] = detail.IsExpanded;
        var selectedMarker = Messages.SelectMany(message => message.Blocks).Select(block => block.CompactionSummary)
            .FirstOrDefault(summary => summary?.IsExpanded == true && summary.CanRecall)?.Descriptor?.MarkerId;
        var mounted = Messages.SelectMany(message => EnumeratePresentedMessages([message]))
            .Where(message => message.HasRenderState && !message.IsPresentationPreparing).GroupBy(message => message.Id, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.First().RenderFingerprint, StringComparer.Ordinal);
        var demand = new TurnInlayTranscriptDemand(expansion, selectedMarker, FocusedTranscriptMessageId, mounted);
        long dataEpoch;
        lock (_renderDataGate) dataEpoch = _renderDataEpoch;
        // Start projection only if either lane consumes the request, not for
        // superseded pending inputs. This shares data, not a lane's completion.
        var current = new Lazy<TurnInlayCurrentTranscriptProjection>(() => TurnInlayTranscriptPreparation.ProjectCurrent(input, tasks, toggles, diagnostics,
            (message, options, suppress, streaming) => DescribeMessage(message, options, suppress, streaming, dataEpoch)));
        var request = new PreparationRequest(input, tasks, inventory, current, lifetime, demand, toggles, diagnostics, _preparationGeneration, dataEpoch, scope);
        _latestPreparationRequest = request;
        QueuePreparation(request, live: false);
        QueuePreparation(request, live: true);
        if (Messages.Count == 0) SetTranscriptPreparing(true);
        StartPreparationIfNeeded();
        StartLivePreparationIfNeeded();
    }

    private void RevokeRemovedTranscriptSources(TurnInlayTranscriptInput input, IReadOnlyDictionary<string, TurnInlayMessage> inventory)
    {
        // Capture owns sources before projection, parsing or mounting starts. A
        // removed cold source must retire its parser/cache even if it never reached
        // the published owner inventory. Descriptor rows have synthetic cache keys.
        var retired = _latestSourceInventory.Keys.Where(id => !inventory.ContainsKey(id)).ToHashSet(StringComparer.Ordinal);
        foreach (var descriptor in _latestTranscriptInput?.Baseline?.Regions ?? [])
            if (input.Baseline?.Regions.Contains(descriptor) != true)
                retired.Add(TurnInlayTranscriptProjectionKeys.CreateCompactionSummaryMessageId(descriptor.MarkerId));
        // Suspension drops captured input/maps, but intentionally keeps budgeted
        // descriptions. On return their own dependencies remain the retirement
        // authority, including a scope suspended before its first publication.
        lock (_renderDataGate)
            foreach (var (id, entry) in _messageRenderCache)
                if (!SourceIsAvailable(entry.Description.Source, input, inventory)) retired.Add(id);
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
        }
        retired.UnionWith(revoked);
        if (retired.Count > 0) _ = RetireMessageRenderStatesAsync(retired);
        PrunePhysicallyRetiredPresentationOwners(input.RetiredOwnerIds);
    }

    private static bool SourceIsAvailable(TurnInlayMessage source, TurnInlayTranscriptInput input, IReadOnlyDictionary<string, TurnInlayMessage> inventory, bool checkText = false)
    {
        if (input.RetiredOwnerIds.Contains(source.Id)) return false;
        if (source.Parts.FirstOrDefault() is TurnInlayWorkingSpanMessagePart working)
            return working.Messages.All(message => SourceIsAvailable(message, input, inventory, checkText));
        if (source.Parts.FirstOrDefault() is TurnInlayCompactionSummaryMessagePart summary)
            return summary.Descriptor is { } descriptor && !input.RetiredOwnerIds.Contains(descriptor.MarkerId)
                && input.Baseline?.Regions.Contains(descriptor) == true;
        if (source.Parts.FirstOrDefault() is TurnInlayRetrySegmentMessagePart retry) source = retry.Source;
        var candidate = inventory.GetValueOrDefault(source.Id)
            ?? input.Baseline?.CurrentRows.FirstOrDefault(row => row.StableId == source.Id)?.Message
            ?? input.SelectedRegion.Rows.FirstOrDefault(row => row.StableId == source.Id)?.Message;
        return candidate is not null && !input.RetiredOwnerIds.Contains(candidate.Id)
            && (!checkText || HaveSameTextDependencies(source, candidate));
    }

    // Dependency comparison, not a second demand/coalescing scanner. Native capture
    // may replace normalized wrappers for unchanged source text on every event.
    private static bool HaveSameTextDependencies(TurnInlayMessage left, TurnInlayMessage right)
    {
        if (left.Metadata.Notice != right.Metadata.Notice || left.Metadata.BackgroundResult != right.Metadata.BackgroundResult
            || left.Parts.Count != right.Parts.Count) return false;
        for (var index = 0; index < left.Parts.Count; index++)
        {
            var a = left.Parts[index]; var b = right.Parts[index];
            if (a.GetType() != b.GetType()) return false;
            if (a is TurnInlayTextMessagePart text && b is TurnInlayTextMessagePart old
                && (text.Text != old.Text || text.Format != old.Format
                    || text.Metadata.GetValueOrDefault("source") != old.Metadata.GetValueOrDefault("source"))) return false;
            if (a is TurnInlayReasoningMessagePart reasoning && b is TurnInlayReasoningMessagePart oldReasoning
                && (reasoning.Text != oldReasoning.Text || reasoning.CompletedAt != oldReasoning.CompletedAt)) return false;
            if (a is TurnInlayToolMessagePart tool && b is TurnInlayToolMessagePart oldTool
                && (tool.Status != oldTool.Status || tool.Summary != oldTool.Summary || tool.Input != oldTool.Input || tool.ErrorText != oldTool.ErrorText)) return false;
        }
        return true;
    }

    private void StartPreparationIfNeeded()
    {
        if (_currentPreparation is not null || _pendingPreparation is not { } request) return;
        _pendingPreparation = null;
        var cancellation = _preparationCancellation = new();
        var completion = _pendingPreparationCompletion!;
        _pendingPreparationCompletion = null;
        _currentPreparation = completion.Task;
        _ = RunPreparationAsync(request, cancellation, completion);
    }

    private async Task RunPreparationAsync(PreparationRequest request, CancellationTokenSource cancellation, TaskCompletionSource completion)
    {
        // This dictionary is temporary batch ownership, not another retention cache.
        // Eviction while a large cold scope is preparing cannot restart earlier work.
        var prepared = new Dictionary<TurnInlayMarkdownRenderRequest, TurnInlayPreparedMarkdownData>();
        var token = cancellation.Token;
        TaskCompletionSource? coalescedCompletion = null;
        try
        {
            var projection = await ProjectAsync(request).ConfigureAwait(false);
            await PrepareAsync(projection, request).ConfigureAwait(false);
            // Coalesce a busy producer's latest input without throwing away the stable
            // history already prepared. Live text never participates in settled waits.
            var pending = await request.Lifetime.Dispatcher.InvokeAsync(() =>
            {
                // Cancellation may have queued a fresh generation while this
                // worker was returning from PrepareAsync. The retired worker
                // must not consume and settle that new generation's pending input.
                token.ThrowIfCancellationRequested();
                if (!IsCurrentPreparation(request)) throw new OperationCanceledException();
                var next = _pendingPreparation;
                _pendingPreparation = null;
                coalescedCompletion = _pendingPreparationCompletion;
                _pendingPreparationCompletion = null;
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
                CompletePreparation(completion);
                CompletePreparation(coalescedCompletion);
                StartPreparationIfNeeded();
            }, DispatcherPriority.Background);
        }

        Task<TurnInlayTranscriptProjectionData> ProjectAsync(PreparationRequest captured) => Task.Run(() =>
        {
            token.ThrowIfCancellationRequested();
            var current = captured.Current.Value;
            token.ThrowIfCancellationRequested();
            var projection = TurnInlayTranscriptPreparation.ProjectSettled(captured.Input, current, captured.Demand, captured.Tasks,
                (message, options, suppress, streaming) => DescribeMessage(message, options, suppress, streaming, captured.DataEpoch));
            token.ThrowIfCancellationRequested();
            return projection;
        }, token);

        async Task PrepareAsync(TurnInlayTranscriptProjectionData projection, PreparationRequest captured)
        {
            await captured.Lifetime.Dispatcher.InvokeAsync(() =>
            {
                if (!IsCurrentPreparation(captured)) throw new OperationCanceledException();
                foreach (var node in TurnInlayTranscriptPreparation.EnumerateNodes(projection.Nodes))
                {
                    var source = node.Description.Source;
                    if (node.SelectedBody)
                    {
                        var summary = GetMessage(source.Id)?.Blocks.Select(block => block.CompactionSummary).FirstOrDefault(detail => detail is not null);
                        summary?.SetSourceMessageIds(node.Children.SelectMany(child => TurnInlayTranscriptProjection.EnumerateProjectedSourceIds(child.Description.Source))
                            .Distinct(StringComparer.Ordinal).ToArray());
                    }
                }
            }, DispatcherPriority.Background);
            foreach (var node in TurnInlayTranscriptPreparation.EnumerateNodes(projection.Nodes))
            {
                token.ThrowIfCancellationRequested();
                if (captured.Demand.MountedFingerprints.TryGetValue(node.Description.Source.Id, out var fingerprint)
                    && fingerprint == node.Description.Fingerprint) continue;
                foreach (var markdown in node.Description.Markdown)
                {
                    if (prepared.ContainsKey(markdown)) continue;
                    // Only the progressive scope owns a live adapter. A settled
                    // batch must never overwrite its accepted rendering with an
                    // earlier snapshot of an empty/pending live parse.
                    if (node.Streaming) continue;
                    if (!TryGetMarkdown(markdown, captured.DataEpoch, out var result))
                    {
                        Task<TurnInlayMarkdownParseResult> parse = null!;
                        // Parser admission and source retirement share the UI owner.
                        // Checking only the batch token lets an older batch create a
                        // removed later row's slot after an earlier held parse settles.
                        // Only admission runs here; parsing itself stays off-thread.
                        await captured.Lifetime.Dispatcher.InvokeAsync(() =>
                        {
                            token.ThrowIfCancellationRequested();
                            if (!IsCurrentPreparation(captured)
                                || !SourceIsAvailable(node.Description.Source, _latestTranscriptInput!, _latestSourceInventory, checkText: true))
                                throw new OperationCanceledException();
                            parse = _streamingMarkdownRenderCoordinator.PrepareAsync(markdown, captured.Lifetime, token);
                        }, DispatcherPriority.Background);
                        result = await parse.ConfigureAwait(false);
                        token.ThrowIfCancellationRequested();
                    }
                    PrepareText(result);

                    void PrepareText(TurnInlayMarkdownParseResult parsed)
                    {
                        var source = node.Description.Source;
                        var owner = source.Parts.FirstOrDefault() is TurnInlayRetrySegmentMessagePart retry ? retry.Source.Id : source.Id;
                        var blocks = parsed.Bind(owner);
                        if (!node.Options.AllowGranularActions) blocks = blocks.Select(block => block.WithoutGranularActions()).ToArray();
                        prepared[markdown] = new(parsed, blocks, TurnInlayTextBlockViewItem.CreateSelectableRenderBlocks(blocks));
                    }
                }
            }
        }
    }

    private bool IsCurrentPreparation(PreparationRequest request) => request.Generation == _preparationGeneration
        && ReferenceEquals(request.Lifetime, _streamingMarkdownPresentationLifetime)
        && _latestTranscriptInput?.SessionId == request.Input.SessionId;

    private static bool SameTranscriptTopology(TurnInlayTranscriptInput prepared, TurnInlayTranscriptInput latest)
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

    private async Task PublishPreparedTranscriptAsync(PreparationRequest request, TurnInlayTranscriptProjectionData projection,
        IReadOnlyDictionary<TurnInlayMarkdownRenderRequest, TurnInlayPreparedMarkdownData> prepared, CancellationToken token)
    {
        var dispatcher = request.Lifetime.Dispatcher;
        var watch = Stopwatch.StartNew();
        var changed = 0;
        var exposeDetails = new List<Action>();
        var existingRows = await dispatcher.InvokeAsync(() => EnumeratePresentedMessages(Messages)
            .GroupBy(message => message.Id, StringComparer.Ordinal).ToDictionary(group => group.Key, group => group.First(), StringComparer.Ordinal), DispatcherPriority.Background);
        string? beforeTailId = null;
        int? beforeTailFingerprint = null;
        TurnInlayTranscriptInput cacheInput = null!;
        IReadOnlyDictionary<string, TurnInlayMessage> cacheSources = null!;
        long cacheEpoch = 0;
        var nextIds = projection.Nodes.Select(node => node.Description.Source.Id).ToHashSet(StringComparer.Ordinal);
        await OnUi(() =>
        {
            beforeTailId = Messages.LastOrDefault()?.Id;
            beforeTailFingerprint = Messages.LastOrDefault()?.RenderFingerprint;
            var inventory = _latestSourceInventory;
            if (projection.Nodes.Any(node => !SourceIsAvailable(node.Description.Source, _latestTranscriptInput!, inventory))) throw new OperationCanceledException();
            ReconcileMaterializedPresentationOwners(projection.Current, projection.Owners);
            cacheInput = _latestTranscriptInput!;
            cacheSources = inventory;
            lock (_renderDataGate) cacheEpoch = _renderDataEpoch;
            foreach (var stale in Messages.Where(message => !nextIds.Contains(message.Id)).ToArray())
            { Messages.Remove(stale); _messagesById.Remove(stale.Id); }
        }).ConfigureAwait(false);
        // Pure validation/accounting of a large prepared batch stays off-thread.
        // Retirement changes the cache epoch before later inserts can take hold.
        foreach (var node in TurnInlayTranscriptPreparation.EnumerateNodes(projection.Nodes))
            if (!node.Streaming && SourceIsAvailable(node.Description.Source, cacheInput, cacheSources, checkText: true))
                foreach (var markdown in node.Description.Markdown)
                    if (prepared.TryGetValue(markdown, out var result))
                        CacheMarkdownParseResult(markdown.MessageId, markdown.Markdown, result.Parsed, cacheEpoch);

        for (var index = 0; index < projection.Nodes.Count; index++)
            if (!projection.Nodes[index].Streaming)
                await StageNodeAsync(projection.Nodes[index], Messages, index, false).ConfigureAwait(false);

        await OnUi(() =>
        {
            var mountedIds = TurnInlayTranscriptPreparation.EnumerateNodes(projection.Nodes).Select(node => node.Description.Source.Id).ToHashSet(StringComparer.Ordinal);
            foreach (var id in _mountedNodes.Keys.Where(id => !mountedIds.Contains(id)).ToArray()) _mountedNodes.Remove(id);
            SyncToolChildSessionNavigationTargets(request.Tasks, request.Toggles.ShowChildSessions);
            SyncMessageRuntimeSourceActions(_latestTranscriptInput!.Capabilities);
            SyncInlineThinkingIndicator(transcriptSynced: true);
            _contextTokenCount = ExtractLatestContextTokenCount(request.Input.Messages);
            RefreshContextSizeText();
            _lastProjectionDiagnostics = BuildProjectionDiagnostics(request.Input.Messages, projection.Current,
                projection.Nodes.FirstOrDefault()?.Options ?? default, new());
            UpdateRenderApplyDiagnostics(projection.Nodes.Count, new(changed, changed, projection.Nodes.Count - changed),
                beforeTailId, beforeTailFingerprint, watch.Elapsed.TotalMilliseconds);
        }).ConfigureAwait(false);
        void ExposeDetails()
        {
            if (!IsCurrentPreparation(request) || !SameTranscriptTopology(request.Input, _latestTranscriptInput!)) throw new OperationCanceledException();
            var inventory = _latestSourceInventory;
            if (TurnInlayTranscriptPreparation.EnumerateNodes(projection.Nodes).Where(node => !node.Streaming)
                .Any(node => !SourceIsAvailable(node.Description.Source, _latestTranscriptInput!, inventory, checkText: true)))
                throw new OperationCanceledException();
            foreach (var expose in exposeDetails) expose();
        }
        if (CommitTranscriptPresentationAsync is { } commit) await commit(request.Lifetime, request.Scope, ExposeDetails, token).ConfigureAwait(false);
        else await OnUi(ExposeDetails).ConfigureAwait(false);
        Task liveCommit = Task.CompletedTask;
        await OnUi(() =>
        {
            SetTranscriptPreparing(false);
            if (_latestPreparationRequest is { } latest) liveCommit = QueuePreparation(latest, live: true);
            StartLivePreparationIfNeeded();
        }).ConfigureAwait(false);
        await liveCommit.ConfigureAwait(false);

        async Task OnUi(Action action)
        {
            await dispatcher.InvokeAsync(() =>
            {
                token.ThrowIfCancellationRequested();
                if (!IsCurrentPreparation(request) || !SameTranscriptTopology(request.Input, _latestTranscriptInput!)) throw new OperationCanceledException();
                action();
            }, DispatcherPriority.Background);
        }

        async Task StageNodeAsync(TurnInlayTranscriptNode node, ObservableCollection<TurnInlayMessageViewItem> target, int index, bool tight)
        {
            TurnInlayMessageViewItem item = null!;
            ObservableCollection<TurnInlayMessageViewItem>? children = null;
            TurnInlayWorkingSpanViewItem? working = null;
            TurnInlayCompactionSummaryViewItem? summary = null;
            var stagedText = new List<(ObservableCollection<TurnInlayTextBlockViewItem> Target, IReadOnlyList<TurnInlayTextBlockViewItem> Content)>();
            await OnUi(() =>
            {
                var source = node.Description.Source;
                if (!SourceIsAvailable(source, _latestTranscriptInput!, _latestSourceInventory, checkText: true))
                    throw new OperationCanceledException();
                item = existingRows.GetValueOrDefault(source.Id) ?? new(source.Id);
                var previousNode = _mountedNodes.GetValueOrDefault(source.Id);
                var previousWorking = item.Blocks.Select(block => block.Working).FirstOrDefault(detail => detail is not null);
                var previousSummary = item.Blocks.Select(block => block.CompactionSummary).FirstOrDefault(detail => detail is not null);
                if (!item.HasRenderState || item.IsPresentationPreparing || item.RenderFingerprint != node.Description.Fingerprint)
                {
                    var state = TurnInlayMessageRenderState.Create(source, node.Options, node.Description.Fingerprint, node.SuppressEmpty,
                        markdown => prepared.TryGetValue(markdown, out var parsed) ? parsed.Parsed
                            : throw new InvalidOperationException("A settled transcript block was not prepared."),
                        RestoreToolExpansionOverride, RestoreTranscriptDetailExpansionOverride, node.Description, prepared);
                    item.SetPresentationPreparing(true);
                    foreach (var block in state.Blocks.Where(block => block.RenderedTextBlocks.Count > 0))
                        stagedText.Add(block.StageText());
                    exposeDetails.Add(() => item.SetPresentationPreparing(false));
                    item.InvalidateRenderState();
                    item.Apply(state);
                    if (ReferenceEquals(target, Messages)) changed++;
                }
                item.SetUsesTightTrailingSpacing(tight);
                foreach (var detail in GetExpandableTranscriptDetails(item))
                    if (request.Demand.Expansion.TryGetValue(detail.ExpansionKey, out var expanded)) detail.RestoreExpansionState(expanded, true);
                _mountedNodes[source.Id] = node;
                if (ReferenceEquals(target, Messages)) _messagesById[source.Id] = item;
                var targetIndex = Math.Min(index, target.Count);
                if (targetIndex >= target.Count || !ReferenceEquals(target[targetIndex], item))
                {
                    var oldIndex = target.IndexOf(item);
                    if (oldIndex >= 0) target.Move(oldIndex, Math.Min(targetIndex, target.Count - 1));
                    else target.Insert(targetIndex, item);
                }
                working = item.Blocks.Select(block => block.Working).FirstOrDefault(detail => detail is not null);
                summary = item.Blocks.Select(block => block.CompactionSummary).FirstOrDefault(detail => detail is not null);
                if (working is not null)
                {
                    working.RestoreExpansionState(node.Expanded, request.Demand.Expansion.ContainsKey(working.ExpansionKey));
                    item.SetUsesTightTrailingSpacing(tight || !node.Expanded);
                    if (node.Expanded)
                    {
                        children = ReferenceEquals(previousWorking, working) ? working.MaterializedMessages as ObservableCollection<TurnInlayMessageViewItem> : null;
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
                        summary.SetRecallState(request.Input.SelectedRegion, preparing: newDemand && request.Input.SelectedRegion.Status == TurnInlayCompactionRegionBodyStatus.Complete);
                        if (request.Input.SelectedRegion.Status == TurnInlayCompactionRegionBodyStatus.Complete)
                        {
                            children = ReferenceEquals(previousSummary, summary) ? summary.Messages as ObservableCollection<TurnInlayMessageViewItem> : null;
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
            foreach (var text in stagedText)
                foreach (var block in text.Content)
                    await OnUi(() => text.Target.Add(block)).ConfigureAwait(false);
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
                            node.Children.SelectMany(child => TurnInlayTranscriptProjection.EnumerateProjectedSourceIds(child.Description.Source)).Distinct(StringComparer.Ordinal).ToArray());
                    });
                }).ConfigureAwait(false);
            }
        }
    }

    private void RefreshTranscriptDemand()
    {
        if (_latestPreparationRequest is not { Lifetime.Session: { } session } request) return;
        CancelTranscriptPreparation(clearPending: true);
        // Local disclosure demand can follow a synchronous history-selection
        // transition, before the queued session notification is applied.
        var input = session.CaptureTranscriptInput();
        RequestTranscriptPreparation(session, input, AgentSessionView.ProjectSessionBoundTasks(input),
            request.Toggles, request.Diagnostics, AgentSessionViewSyncScope.Transcript);
    }

    private void CancelTranscriptPreparation(bool clearPending)
    {
        ++_preparationGeneration;
        _preparationCancellation?.Cancel();
        if (clearPending)
        {
            _pendingPreparation = null; _pendingLivePreparation = null;
            CompletePreparation(_pendingPreparationCompletion);
            CompletePreparation(_pendingLivePreparationCompletion);
            _pendingPreparationCompletion = _pendingLivePreparationCompletion = null;
        }
    }

    // UI thread required. Pending inputs already belong to this lifetime. Register
    // their finite settlement before they can be started by a predecessor's finally.
    // Replacing a pending input settles only that superseded input, not its successor.
    private Task QueuePreparation(PreparationRequest request, bool live)
    {
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        lock (_preparationGate) _preparationOperations.Add(completion.Task);
        if (live)
        {
            CompletePreparation(_pendingLivePreparationCompletion);
            _pendingLivePreparation = request;
            _pendingLivePreparationCompletion = completion;
        }
        else
        {
            CompletePreparation(_pendingPreparationCompletion);
            _pendingPreparation = request;
            _pendingPreparationCompletion = completion;
        }
        return completion.Task;
    }

    private void CompletePreparation(TaskCompletionSource? completion)
    {
        if (completion is null) return;
        lock (_preparationGate) _preparationOperations.Remove(completion.Task);
        completion.TrySetResult();
    }

    private void PruneAcceptedMarkdownDemand()
    {
        // This is publication authority for pending live slots, not another body
        // retention cache. Settled batches own their data until commit directly.
        var pending = _streamingMarkdownRenderCoordinator.PendingMessageIds();
        foreach (var key in _acceptedMarkdownDemand.Keys.Where(key => !pending.Contains(key.MessageId)).ToArray())
        { _acceptedMarkdownDemand.Remove(key); _markdownDemandOwners.Remove(key); }
        var owners = _markdownDemandOwners.Values.ToHashSet(StringComparer.Ordinal);
        foreach (var id in _acceptedMarkdownSources.Keys.Where(id => !owners.Contains(id)).ToArray())
            _acceptedMarkdownSources.Remove(id);
    }

    private Task DrainPreparationAsync()
    {
        lock (_preparationGate) return Task.WhenAll(_preparationOperations);
    }

    private void StartLivePreparationIfNeeded()
    {
        if (_currentLivePreparation is not null || _pendingLivePreparation is not { } request) return;
        _pendingLivePreparation = null;
        var completion = _pendingLivePreparationCompletion!;
        _pendingLivePreparationCompletion = null;
        _currentLivePreparation = completion.Task;
        _ = PrepareLiveAsync(request, completion);
    }

    private async Task PrepareLiveAsync(PreparationRequest request, TaskCompletionSource completion)
    {
        try
        {
            // Only current topology and the live row are needed here. Cold
            // descriptions and selected history stay in the settled lane.
            var current = await Task.Run(() => request.Current.Value).ConfigureAwait(false);
            var visible = current.Rows.Select(row => row.Id).ToHashSet(StringComparer.Ordinal);
            await request.Lifetime.Dispatcher.InvokeAsync(() =>
            {
                if (!IsCurrentPreparation(request) || !ReferenceEquals(request, _latestPreparationRequest)) return;
                foreach (var retired in Messages.Where(message => !visible.Contains(message.Id)).ToArray())
                { Messages.Remove(retired); _messagesById.Remove(retired.Id); }
            }, DispatcherPriority.Background);
            if (current.StreamingNode is not { } node) return;
            var results = new Dictionary<TurnInlayMarkdownRenderRequest, TurnInlayMarkdownParseResult>();
            var admitted = await request.Lifetime.Dispatcher.InvokeAsync(() =>
            {
                if (!IsCurrentPreparation(request) || !ReferenceEquals(request, _latestPreparationRequest)
                    || !SourceIsAvailable(node.Description.Source, _latestTranscriptInput!, _latestSourceInventory, checkText: true)) return false;
                var source = node.Description.Source.Parts.FirstOrDefault() is TurnInlayRetrySegmentMessagePart retry ? retry.Source : node.Description.Source;
                if (request.Sources.TryGetValue(source.Id, out var canonical)) _acceptedMarkdownSources[source.Id] = canonical;
                long admissionEpoch;
                lock (_renderDataGate) admissionEpoch = _renderDataEpoch;
                foreach (var markdown in node.Description.Markdown)
                {
                    _acceptedMarkdownDemand[(markdown.MessageId, markdown.BlockOrdinal)] = markdown.Markdown;
                    _markdownDemandOwners[(markdown.MessageId, markdown.BlockOrdinal)] = source.Id;
                    // No retirement can interleave between authority registration
                    // and slot creation. The coordinator still parses on its worker.
                    results[markdown] = TryGetMarkdown(markdown, admissionEpoch, out var cached) ? cached
                        : _streamingMarkdownRenderCoordinator.GetOrSchedule(markdown.MessageId, markdown.BlockOrdinal, markdown.Markdown, request.Lifetime);
                }
                return true;
            }, DispatcherPriority.Background);
            if (!admitted) return;
            await request.Lifetime.Dispatcher.InvokeAsync(() =>
            {
                if (!IsCurrentPreparation(request) || !ReferenceEquals(request, _latestPreparationRequest) || IsTranscriptPreparing) return;
                var index = current.StreamingIndex;
                // Stable topology is reconciled by the settled scope. The progressive
                // scope can update its mounted tail or append only at its correct slot.
                if (index > Messages.Count) return;
                if (current.Rows.Take(index).Where((candidate, position) => position >= Messages.Count || Messages[position].Id != candidate.Id).Any()) return;
                var item = GetMessage(node.Description.Source.Id) ?? new(node.Description.Source.Id);
                if (!item.HasRenderState || item.RenderFingerprint != node.Description.Fingerprint)
                    item.Apply(TurnInlayMessageRenderState.Create(node.Description.Source, node.Options, node.Description.Fingerprint,
                        node.SuppressEmpty, markdown => results[markdown], RestoreToolExpansionOverride, RestoreTranscriptDetailExpansionOverride, node.Description));
                item.SetPresentationPreparing(false);
                _mountedNodes[item.Id] = node;
                _messagesById[item.Id] = item;
                if (index == Messages.Count) Messages.Add(item);
                else if (!ReferenceEquals(Messages[index], item))
                {
                    var previousIndex = Messages.IndexOf(item);
                    if (previousIndex >= 0) Messages.Move(previousIndex, index);
                    else Messages.Insert(index, item);
                }
                SyncToolChildSessionNavigationTargets(request.Tasks, request.Toggles.ShowChildSessions);
                SyncMessageRuntimeSourceActions(_latestTranscriptInput!.Capabilities);
                SyncInlineThinkingIndicator();
                PruneAcceptedMarkdownDemand();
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
                CompletePreparation(completion);
                StartLivePreparationIfNeeded();
            }, DispatcherPriority.Background);
        }
    }
}
