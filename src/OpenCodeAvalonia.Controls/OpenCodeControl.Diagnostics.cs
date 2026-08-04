using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using OpenCodeAvalonia.Core;
using OpenCodeAvalonia.Runtime;

namespace OpenCodeAvalonia.Controls;

public partial class OpenCodeControl
{
    internal async Task<OpenCodeControlDiagnosticSnapshot> ExportDiagnosticSnapshotAsync(
        OpenCodeDiagnosticCaptureOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        options ??= new OpenCodeDiagnosticCaptureOptions();
        return await Dispatcher.UIThread.InvokeAsync(() =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            var session = _activeSession ?? EmptySessionInstance;
            var messages = session.Messages;
            var runtime = session is OpenCodeRuntimeSession runtimeSession
                ? runtimeSession.ExportDiagnosticSnapshot(options.HistoryLimit, options.IncludeRawPayload, options.MaxPayloadChars)
                : null;

            return OpenCodeControlDiagnosticSnapshotBuilder.Build(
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

    internal async Task<OpenCodeTaskTruthDiagnosticSnapshot> ExportTaskTruthDiagnosticsAsync(
        OpenCodeTaskTruthDiagnosticCaptureContext context,
        CancellationToken cancellationToken = default)
    {
        return await Dispatcher.UIThread.InvokeAsync(() =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            var session = _activeSession ?? EmptySessionInstance;
            var childTaskLifecycles = session is IOpenCodeChildTaskLifecycleSession lifecycleSession
                ? lifecycleSession.ChildTaskLifecycles
                : Array.Empty<OpenCodeChildTaskLifecycle>();
            var viewProjection = _viewModel.ExportTaskTruthViewProjectionDiagnostics(context.Tokens);
            return OpenCodeTaskTruthDiagnosticSnapshotBuilder.Build(
                session,
                childTaskLifecycles,
                _lastPublishedSessionBoundTasks,
                viewProjection,
                context,
                _syncDiagnosticSequence);
        });
    }

    internal OpenCodeLiveEventDiagnosticSummary ExportLiveEventDiagnosticSummary()
    {
        if (_activeSession is not OpenCodeRuntimeSession runtimeSession)
        {
            return OpenCodeLiveEventDiagnosticSummary.Empty;
        }

        var observations = runtimeSession.ExportGlobalHubDiagnosticHistory();
        if (observations.Count == 0)
        {
            return OpenCodeLiveEventDiagnosticSummary.Empty;
        }

        return new OpenCodeLiveEventDiagnosticSummary(
            true,
            observations.Max(static item => item.LogicalByteCount ?? 0),
            observations.Max(static item => item.PhysicalLineByteCount ?? 0),
            CollectPresence(observations, static item => item.EventType),
            CollectPresence(observations, static item => item.AcquisitionMode),
            CollectPresence(observations, static item => item.Outcome),
            CollectPresence(observations, static item => item.TerminalClassification));

        static IReadOnlyList<string> CollectPresence(
            IEnumerable<OpenCodeRuntimeGlobalHubDiagnosticFact> events,
            Func<OpenCodeRuntimeGlobalHubDiagnosticFact, string?> selector)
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

    private IReadOnlyList<OpenCodeControlSyncDiagnosticEvent> ExportControlSyncDiagnostics(int historyLimit)
    {
        historyLimit = Math.Clamp(historyLimit, 0, 1000);
        lock (_syncDiagnosticGate)
        {
            return _syncDiagnosticEvents.TakeLast(historyLimit).ToArray();
        }
    }

    private IReadOnlyList<OpenCodeControlPresentationDiagnosticEvent> ExportControlPresentationDiagnostics(int historyLimit)
    {
        historyLimit = Math.Clamp(historyLimit, 0, 1000);
        lock (_presentationDiagnosticGate)
        {
            return _presentationDiagnosticEvents.TakeLast(historyLimit).ToArray();
        }
    }

    private IReadOnlyList<OpenCodeControlTranscriptScrollDiagnosticEvent> ExportTranscriptScrollDiagnostics(int historyLimit)
    {
        historyLimit = Math.Clamp(historyLimit, 0, 1000);
        lock (_transcriptScrollDiagnosticGate)
        {
            return _transcriptScrollDiagnosticEvents.TakeLast(historyLimit).ToArray();
        }
    }

    private void QueueRenderPriorityPresentationDiagnostic(
        OpenCodeControlSyncScope scope,
        OpenCodeControlPresentationLifetime lifetime)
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

    private void RecordControlPresentationDiagnosticEvent(string phase, OpenCodeControlSyncScope? scope = null)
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
            _presentationDiagnosticEvents.Enqueue(new OpenCodeControlPresentationDiagnosticEvent(
                ++_presentationDiagnosticSequence,
                now,
                phase,
                scope?.ToString(),
                Dispatcher.UIThread.CheckAccess(),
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

    private OpenCodeControlRenderBoundsDiagnostic? CaptureTailRenderBounds(OpenCodeMessageViewItem? tail)
    {
        if (tail is null)
        {
            return null;
        }

        var tailVisual = _transcriptItems
            .GetVisualDescendants()
            .OfType<Control>()
            .FirstOrDefault(control => ReferenceEquals(control.DataContext, tail));
        if (tailVisual is null)
        {
            return null;
        }

        var bounds = tailVisual.Bounds;
        return new OpenCodeControlRenderBoundsDiagnostic(bounds.X, bounds.Y, bounds.Width, bounds.Height);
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
            _transcriptScrollDiagnosticEvents.Enqueue(new OpenCodeControlTranscriptScrollDiagnosticEvent(
                ++_transcriptScrollDiagnosticSequence,
                DateTimeOffset.UtcNow,
                phase,
                Dispatcher.UIThread.CheckAccess(),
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
