using System.Text.Json.Nodes;
using System.Collections.Immutable;
using TurnInlay.Core;
using static TurnInlay.Runtime.NativeJson;

namespace TurnInlay.Runtime;

public sealed partial class TurnInlayRuntimeSession
{
    private object? _presentationOwner;
    private long _selection;
    private CancellationTokenSource? _selectionCancellation;
    private readonly HashSet<Task> _historyReads = [];
    private ImmutableHashSet<string> _retiredTranscriptOwners = ImmutableHashSet.Create<string>(StringComparer.Ordinal);
    private readonly HashSet<string> _stagedRetiredOwners = new(StringComparer.Ordinal);
    private long _presentationRevertThrough = -1;
    private TurnInlayNativeSessionState? _selectedNative;
    private List<JsonObject>? _selectedEvents;

    public TurnInlayTranscriptBaseline TranscriptBaseline { get; private set; } = TurnInlayTranscriptBaseline.Empty;
    public TurnInlayCompactionRegionBody SelectedCompactionRegion { get; private set; } = TurnInlayCompactionRegionBody.Empty;
    public IReadOnlySet<string> PhysicallyRetiredTranscriptOwnerIds => Volatile.Read(ref _retiredTranscriptOwners);

    private string TranscriptPath(string? marker = null) => "/api/experimental/session/" + Uri.EscapeDataString(SessionId)
        + "/transcript" + (marker is null ? "" : "/" + Uri.EscapeDataString(marker));

    public void AttachTranscriptPresentation(object owner)
    {
        ArgumentNullException.ThrowIfNull(owner);
        lock (_sync)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_presentationOwner is not null && !ReferenceEquals(owner, _presentationOwner))
                throw new InvalidOperationException("This session already has a transcript presentation owner.");
            _presentationOwner = owner;
        }
    }

    public void DetachTranscriptPresentation(object owner)
    {
        lock (_sync)
        {
            if (!ReferenceEquals(owner, _presentationOwner)) return;
            _presentationOwner = null;
            RetireSelectedRegion();
        }
        Notify();
    }

    private void RetireSelectedRegion()
    {
        ++_selection;
        _selectionCancellation?.Cancel();
        _selectionCancellation = null;
        _selectedNative = null;
        _selectedEvents = null;
        SelectedCompactionRegion = TurnInlayCompactionRegionBody.Empty;
        var sources = DeliveredActionSources();
        Capabilities = Capabilities with { RuntimeActions = Capabilities.RuntimeActions.Select(action => action.Kind is TurnInlayRuntimeActionKind.Undo or TurnInlayRuntimeActionKind.Fork
            ? action with { SupportedSourceMessageIds = sources } : action).ToArray() };
        PublishChildTasks();
    }

    private void RetireRevertedPresentation(JsonObject envelope)
    {
        if (String(envelope, "type") == "session.revert.staged")
        {
            _stagedRetiredOwners.Clear();
            var id = String(envelope["data"]?["revert"], "messageID");
            var known = _native.Messages.Values.Concat(_selectedNative?.Messages.Values ?? Enumerable.Empty<JsonObject>()).ToArray();
            var boundary = known.FirstOrDefault(m => String(m, "id") == id);
            if (Number(boundary, "seq") is { } seq)
            {
                _stagedRetiredOwners.UnionWith(known.Where(m => Number(m, "seq") >= seq).Select(m => String(m, "id")!));
                _stagedRetiredOwners.UnionWith(_native.Regions.Where(r => Number(r, "seq") >= seq).Select(r => String(r, "id")!));
            }
        }
        else
        {
            if (String(envelope, "type") == "session.revert.committed")
                Volatile.Write(ref _retiredTranscriptOwners, _retiredTranscriptOwners.Union(_stagedRetiredOwners));
            _stagedRetiredOwners.Clear();
        }
        RetireSelectedRegion();
        Notify();
    }

    public Task SelectCompactionRegionAsync(TurnInlayCompactionRegionDescriptor? descriptor, CancellationToken cancellationToken = default)
    {
        Task task;
        lock (_sync)
        {
            RetireSelectedRegion();
            if (descriptor is null) { Notify(); return Task.CompletedTask; }
            EnsureTransport();
            if (_presentationOwner is null) throw new InvalidOperationException("Attach a transcript presentation before selecting history.");
            if (!TranscriptBaseline.Regions.Contains(descriptor)) throw new InvalidOperationException("The compaction region is no longer current.");
            var cancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _lifetime.Token);
            _selectionCancellation = cancellation;
            _selectedEvents = [];
            SelectedCompactionRegion = new(descriptor, TurnInlayCompactionRegionBodyStatus.Loading, []);
            task = ReadSelectedRegionAsync(descriptor, TranscriptPath(descriptor.MarkerId), _generation, _selection, cancellation);
            _historyReads.Add(task);
        }
        _ = task.ContinueWith(completed => { lock (_sync) _historyReads.Remove(completed); }, CancellationToken.None,
            TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
        Notify();
        return task;
    }

    private async Task ReadSelectedRegionAsync(TurnInlayCompactionRegionDescriptor descriptor, string path, long generation,
        long selection, CancellationTokenSource cancellation)
    {
        // Defer HTTP until the selection task is registered under the ownership gate.
        await Task.Yield();
        bool Current() => !_disposed && generation == _generation && selection == _selection && _presentationOwner is not null
            && TranscriptBaseline.Regions.Contains(descriptor);
        try
        {
            var response = await RequestAsync(HttpMethod.Get, path, null, cancellation.Token).ConfigureAwait(false);
            lock (_sync)
            {
                if (!Current() || cancellation.IsCancellationRequested) return;
                var body = (JsonObject)response["data"]!;
                var canonical = _native.Regions.Single(region => String(region, "id") == descriptor.MarkerId);
                if (!JsonNode.DeepEquals(body["region"], canonical)) throw new InvalidDataException("The canonical region changed during selection.");
                _selectedNative = new();
                _selectedNative.LoadBody(body, SessionId);
                foreach (var envelope in _selectedEvents!) ApplyToSelected(envelope);
                _selectedEvents = null;
                PublishSelectedBody(descriptor);
                PublishState();
            }
            await RefreshChildTasksAsync(generation, cancellation.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
            lock (_sync) if (Current()) RetireSelectedRegion();
        }
        catch (Exception error)
        {
            lock (_sync) if (Current())
            {
                _selectedNative = null; _selectedEvents = null;
                SelectedCompactionRegion = new(descriptor, TurnInlayCompactionRegionBodyStatus.Error, [], SafeError(error));
            }
        }
        finally
        {
            lock (_sync) if (ReferenceEquals(_selectionCancellation, cancellation)) _selectionCancellation = null;
            cancellation.Dispose();
            Notify();
        }
    }

    public async Task DrainPresentationAsync(CancellationToken cancellationToken = default)
    {
        Task[] reads;
        lock (_sync) reads = _historyReads.ToArray();
        await Task.WhenAll(reads).WaitAsync(cancellationToken).ConfigureAwait(false);
    }

    private bool ApplySelectedEvent(JsonObject envelope)
    {
        if (_selectedEvents is not null) _selectedEvents.Add(Copy(envelope));
        else if (_selectedNative is not null && SelectedCompactionRegion.Descriptor is { } descriptor)
        {
            var changed = ApplyToSelected(envelope);
            var type = String(envelope, "type")!;
            // Pending adornments are current inbox authority even for retained result rows.
            var pendingChanged = type.StartsWith("session.inbox.", StringComparison.Ordinal)
                && _selectedNative.Messages.ContainsKey(String(envelope["data"], "inboxID") ?? "")
                || type.StartsWith("session.execution.", StringComparison.Ordinal)
                    && SelectedCompactionRegion.Messages.Any(message => message.Metadata.PendingInput is not null);
            if (!changed && !pendingChanged) return false;
            PublishSelectedBody(descriptor);
            return true;
        }
        return false;
    }

    private bool ApplyToSelected(JsonObject envelope)
    {
        if (Number(envelope["durable"], "seq") is { } sequence && sequence <= _selectedNative!.Through) return false;
        if (String(envelope["data"], "assistantMessageID") is { } id && _selectedNative!.Messages.ContainsKey(id)
            || String(envelope, "type") == "session.shell.ended" && String(envelope["data"]?["shell"], "id") is { } shellId
                && _selectedNative!.Messages.Values.Any(m => String(m, "shellID") == shellId))
        {
            _selectedNative.Apply(envelope);
            return true;
        }
        return false;
    }

    private static TurnInlayCompactionRegionDescriptor Descriptor(JsonObject region) => new(
        String(region, "startID")!, DateTimeOffset.FromUnixTimeMilliseconds(Number(region, "startCreated")!.Value),
        String(region, "id")!, DateTimeOffset.FromUnixTimeMilliseconds(Number(region, "created")!.Value),
        (int)Number(region, "count")!.Value, (int)Number(region, "count")!.Value, String(region, "id")!, String(region, "summaryPreview") ?? "")
    { PrecedingSummaryMessageId = String(region, "precedingID") };

    private static TurnInlayTranscriptSemanticRow[] SemanticRows(IEnumerable<TurnInlayMessage> messages) => messages.Select(message =>
        new TurnInlayTranscriptSemanticRow(message.Id,
            message.Role != TurnInlayMessageRole.Assistant ? TurnInlayTranscriptSemanticRowKind.Ordinary
                : message.Metadata.Failure is null && message.Metadata.FinishReason is "stop" or "end-turn"
                    ? TurnInlayTranscriptSemanticRowKind.Final : TurnInlayTranscriptSemanticRowKind.Working, message)
        { SourceMessageId = message.Id }).ToArray();

    private void PublishTranscript()
    {
        var rows = SemanticRows(Messages);
        // A provider step can finish while the native turn continues. Only persisted
        // turn completion permits grouping; keep the suffix raw, including on reattach.
        var completedThrough = _native.Messages.Values.Where(message => String(message, "type") == "idle")
            .Max(message => Number(message, "seq"));
        var lastFinal = Array.FindLastIndex(rows, row => row.Kind == TurnInlayTranscriptSemanticRowKind.Final
            && Number(_native.Messages.GetValueOrDefault(row.Message.Id), "seq") < completedThrough);
        for (var index = lastFinal + 1; index < rows.Length; index++)
        {
            if (rows[index].Kind is TurnInlayTranscriptSemanticRowKind.Working or TurnInlayTranscriptSemanticRowKind.Final)
                rows[index] = rows[index] with { Kind = TurnInlayTranscriptSemanticRowKind.Ordinary };
        }
        TranscriptBaseline = new(_native.Regions.Select(Descriptor).ToArray()) { CurrentRows = rows };
        if (SelectedCompactionRegion.Descriptor is { } descriptor && !TranscriptBaseline.Regions.Contains(descriptor)) RetireSelectedRegion();
    }

    private void PublishSelectedBody(TurnInlayCompactionRegionDescriptor descriptor)
    {
        var pending = _native.ProjectPendingInputs().ToDictionary(input => input.Id, StringComparer.Ordinal);
        // Historical failure never authorizes retrying the active session's last prompt.
        var messages = _selectedNative!.ProjectMessages().Select(message => message with
        {
            AvailableActions = message.AvailableActions & TurnInlayMessageActionAvailability.Copy,
            Metadata = message.Metadata with { PendingInput = pending.GetValueOrDefault(message.Id) },
        }).ToArray();
        var preceding = messages.FirstOrDefault(m => m.Id == descriptor.PrecedingSummaryMessageId);
        var body = messages.Where(m => m.Id != descriptor.PrecedingSummaryMessageId).ToArray();
        SelectedCompactionRegion = new(descriptor, TurnInlayCompactionRegionBodyStatus.Complete, body)
        {
            Rows = SemanticRows(body),
            PrecedingSummaryRow = preceding is null ? null : new(preceding.Id, TurnInlayTranscriptSemanticRowKind.PrecedingSummary, preceding),
        };
    }
}
