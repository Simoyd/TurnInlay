using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using TurnInlay.Core;
using TurnInlay.Runtime;

namespace TurnInlay.Controls;

public partial class AgentSessionView
{
    internal async Task<AgentSessionViewDiagnosticSnapshot> ExportDiagnosticSnapshotAsync(
        TurnInlayDiagnosticCaptureOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        options ??= new TurnInlayDiagnosticCaptureOptions();
        return await this.Dispatcher.InvokeAsync(() =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            var session = _activeSession ?? EmptySessionInstance;
            var messages = session.Messages;
            var runtime = session is TurnInlayRuntimeSession runtimeSession
                ? runtimeSession.ExportDiagnosticSnapshot(options.HistoryLimit, options.IncludeRawPayload, options.MaxPayloadChars)
                : null;

            return AgentSessionViewDiagnosticSnapshotBuilder.Build(
                session,
                messages,
                _viewModel.ExportProjectionDiagnostics(options),
                runtime,
                ExportControlSyncDiagnostics(options.HistoryLimit),
                ExportControlPresentationDiagnostics(options.HistoryLimit),
                ExportTranscriptScrollDiagnostics(options.HistoryLimit),
                options);
        });
    }

    internal async Task<TurnInlayTaskTruthDiagnosticSnapshot> ExportTaskTruthDiagnosticsAsync(
        TurnInlayTaskTruthDiagnosticCaptureContext context,
        CancellationToken cancellationToken = default)
    {
        return await this.Dispatcher.InvokeAsync(() =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            var session = _activeSession ?? EmptySessionInstance;
            var childTaskLifecycles = session is ITurnInlayChildTaskLifecycleSession lifecycleSession
                ? lifecycleSession.ChildTaskLifecycles
                : Array.Empty<TurnInlayChildTaskLifecycle>();
            var viewProjection = _viewModel.ExportTaskTruthViewProjectionDiagnostics(context.Tokens);
            return TurnInlayTaskTruthDiagnosticSnapshotBuilder.Build(
                session,
                childTaskLifecycles,
                _lastPublishedSessionBoundTasks,
                viewProjection,
                context,
                _syncDiagnosticSequence);
        });
    }

    internal TurnInlayLiveEventDiagnosticSummary ExportLiveEventDiagnosticSummary()
    {
        if (_activeSession is not TurnInlayRuntimeSession runtimeSession)
        {
            return TurnInlayLiveEventDiagnosticSummary.Empty;
        }

        var observations = runtimeSession.ExportGlobalHubDiagnosticHistory();
        if (observations.Count == 0)
        {
            return TurnInlayLiveEventDiagnosticSummary.Empty;
        }

        return new TurnInlayLiveEventDiagnosticSummary(
            true,
            observations.Max(static item => item.LogicalByteCount ?? 0),
            observations.Max(static item => item.PhysicalLineByteCount ?? 0),
            CollectPresence(observations, static item => item.EventType),
            CollectPresence(observations, static item => item.AcquisitionMode),
            CollectPresence(observations, static item => item.Outcome),
            CollectPresence(observations, static item => item.TerminalClassification));

        static IReadOnlyList<string> CollectPresence(
            IEnumerable<TurnInlayRuntimeGlobalHubDiagnosticFact> events,
            Func<TurnInlayRuntimeGlobalHubDiagnosticFact, string?> selector)
        {
            return events
                .Select(selector)
                .Where(static value => !string.IsNullOrWhiteSpace(value))
                .Select(static value => value!)
                .Distinct(StringComparer.Ordinal)
                .OrderBy(static value => value, StringComparer.Ordinal)
                .ToArray();
        }
    }

    private IReadOnlyList<AgentSessionViewSyncDiagnosticEvent> ExportControlSyncDiagnostics(int historyLimit)
    {
        historyLimit = Math.Clamp(historyLimit, 0, 1000);
        lock (_syncDiagnosticGate)
        {
            return _syncDiagnosticEvents.TakeLast(historyLimit).ToArray();
        }
    }

    private IReadOnlyList<AgentSessionViewPresentationDiagnosticEvent> ExportControlPresentationDiagnostics(int historyLimit)
    {
        historyLimit = Math.Clamp(historyLimit, 0, 1000);
        lock (_presentationDiagnosticGate)
        {
            return _presentationDiagnosticEvents.TakeLast(historyLimit).ToArray();
        }
    }

    private IReadOnlyList<AgentSessionViewTranscriptScrollDiagnosticEvent> ExportTranscriptScrollDiagnostics(int historyLimit)
    {
        historyLimit = Math.Clamp(historyLimit, 0, 1000);
        lock (_transcriptScrollDiagnosticGate)
        {
            return _transcriptScrollDiagnosticEvents.TakeLast(historyLimit).ToArray();
        }
    }

    private void QueueRenderPriorityPresentationDiagnostic(
        AgentSessionViewSyncScope scope,
        AgentSessionViewPresentationLifetime lifetime)
    {
        var now = DateTimeOffset.UtcNow;
        lock (_presentationDiagnosticGate)
        {
            _lastPresentationQueuedDiagnosticUtc = now;
        }

        PostTranscriptPresentation(
            lifetime,
            () => RecordControlPresentationDiagnosticEvent("render-priority", scope));
    }

    private void RecordControlPresentationDiagnosticEvent(string phase, AgentSessionViewSyncScope? scope = null)
    {
        var now = DateTimeOffset.UtcNow;
        var tail = _viewModel.Messages.LastOrDefault();
        var apply = _viewModel.LastRenderApplyDiagnostics;
        var tailBounds = CaptureTailRenderBounds(tail);
        lock (_presentationDiagnosticGate)
        {
            var elapsedSinceSyncApplied = _lastSyncAppliedDiagnosticUtc == DateTimeOffset.MinValue
                ? null
                : (double?)(now - _lastSyncAppliedDiagnosticUtc).TotalMilliseconds;
            var elapsedSincePresentationQueued = _lastPresentationQueuedDiagnosticUtc == DateTimeOffset.MinValue
                ? null
                : (double?)(now - _lastPresentationQueuedDiagnosticUtc).TotalMilliseconds;
            _presentationDiagnosticEvents.Enqueue(new AgentSessionViewPresentationDiagnosticEvent(
                ++_presentationDiagnosticSequence,
                now,
                phase,
                scope?.ToString(),
                this.Dispatcher.CheckAccess(),
                _viewModel.Messages.Count,
                tail?.Id,
                tail?.Role,
                tail?.PlainText.Length ?? 0,
                elapsedSinceSyncApplied,
                elapsedSincePresentationQueued,
                apply?.RowsApplied,
                apply?.RowsChanged,
                apply?.RowsNoOp,
                apply?.TailKind,
                apply?.TailRenderFingerprintBefore,
                apply?.TailRenderFingerprintAfter,
                apply?.TailRenderCacheHit,
                apply?.ApplyDurationMs,
                tailBounds is not null,
                tailBounds));
            while (_presentationDiagnosticEvents.Count > MaxControlPresentationDiagnosticEvents)
            {
                _presentationDiagnosticEvents.Dequeue();
            }

            if (string.Equals(phase, "sync-applied", StringComparison.Ordinal))
            {
                _lastSyncAppliedDiagnosticUtc = now;
            }
        }
    }

    private AgentSessionViewRenderBoundsDiagnostic? CaptureTailRenderBounds(TurnInlayMessageViewItem? tail)
    {
        if (tail is null)
        {
            return null;
        }

        var tailVisual = _transcriptItems.TryGetElement(_viewModel.Messages.Count - 1);
        if (tailVisual is null || !ReferenceEquals(tailVisual.DataContext, tail))
        {
            return null;
        }

        var bounds = tailVisual.Bounds;
        return new AgentSessionViewRenderBoundsDiagnostic(bounds.X, bounds.Y, bounds.Width, bounds.Height);
    }

    private void RecordTranscriptScrollDiagnosticEvent(string phase, bool? geometryChanged = null)
    {
        var extentHeight = _transcriptScrollViewer.Extent.Height;
        var viewportHeight = _transcriptScrollViewer.Viewport.Height;
        var offsetY = _transcriptScrollViewer.Offset.Y;
        var bottomOffsetY = Math.Max(0, extentHeight - viewportHeight) - offsetY;
        var atBottom = IsTranscriptAtBottom(_transcriptScrollViewer);
        lock (_transcriptScrollDiagnosticGate)
        {
            _transcriptScrollDiagnosticEvents.Enqueue(new AgentSessionViewTranscriptScrollDiagnosticEvent(
                ++_transcriptScrollDiagnosticSequence,
                DateTimeOffset.UtcNow,
                phase,
                this.Dispatcher.CheckAccess(),
                _transcriptBottomLocked,
                _transcriptUserScrollActive,
                _transcriptProgrammaticScroll,
                _transcriptFollowQueued,
                geometryChanged,
                extentHeight,
                viewportHeight,
                offsetY,
                bottomOffsetY,
                atBottom,
                _viewModel.Messages.Count));
            while (_transcriptScrollDiagnosticEvents.Count > MaxControlTranscriptScrollDiagnosticEvents)
            {
                _transcriptScrollDiagnosticEvents.Dequeue();
            }
        }
    }
}
