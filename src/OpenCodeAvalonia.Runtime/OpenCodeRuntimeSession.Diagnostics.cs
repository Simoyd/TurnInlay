using System.Diagnostics;
using System.Globalization;
using System.Text;
using OpenCodeAvalonia.Core;

namespace OpenCodeAvalonia.Runtime;

public sealed partial class OpenCodeRuntimeSession
{
    private const int MaxDiagnosticTraceWindows = 5;
    private const int MaxDiagnosticTraceEventsPerWindow = 300;
    private const int MaxDiagnosticTraceMetadataChars = 128;
    private const int MaxDiagnosticTraceErrorChars = 512;
    private const string DiagnosticTraceSchemaVersion = "runtime-trace-window.v1";
    private static readonly TimeSpan DiagnosticTraceSettleQuietWindow = TimeSpan.FromMilliseconds(100);
    private static readonly TimeSpan DiagnosticTraceSettleHardTimeout = TimeSpan.FromMilliseconds(750);

    private readonly string _diagnosticRuntimeInstanceId = $"rt_{Guid.NewGuid():N}";
    private readonly Queue<OpenCodeRuntimeDiagnosticTraceWindow> _diagnosticTraceCompletedWindows = new();
    private RuntimeDiagnosticTraceWindowBuilder? _diagnosticTraceCurrentWindow;
    private long _diagnosticTraceWindowSequence;
    private long _diagnosticTraceEventSequence;
    private int _diagnosticTraceDroppedWindowCount;

    internal OpenCodeRuntimeDiagnosticTraceSnapshot ExportDiagnosticTraceWindows()
    {
        lock (_diagnosticSync)
        {
            CloseExpiredDiagnosticTraceWindowLocked(DateTimeOffset.UtcNow, includeQuietWindow: true);
            return new OpenCodeRuntimeDiagnosticTraceSnapshot(
                DateTimeOffset.UtcNow,
                MaxDiagnosticTraceWindows,
                MaxDiagnosticTraceEventsPerWindow,
                _diagnosticTraceDroppedWindowCount,
                _diagnosticTraceCurrentWindow?.ToSnapshot(_diagnosticTraceDroppedWindowCount),
                _diagnosticTraceCompletedWindows.ToArray());
        }
    }

    private void StartDiagnosticTraceWindow(string trigger, string? promptMessageId = null)
    {
        lock (_diagnosticSync)
        {
            var now = DateTimeOffset.UtcNow;
            CloseExpiredDiagnosticTraceWindowLocked(now, includeQuietWindow: true);
            if (_diagnosticTraceCurrentWindow is not null)
            {
                if (_diagnosticTraceCurrentWindow.CompletedAtUtc is not null)
                {
                    EnqueueCompletedDiagnosticTraceWindowLocked(now);
                }
                else
                {
                    CompleteDiagnosticTraceWindowLocked("superseded", "new-window-started");
                }
            }

            var sequence = Interlocked.Increment(ref _diagnosticTraceWindowSequence);
            _diagnosticTraceCurrentWindow = new RuntimeDiagnosticTraceWindowBuilder(
                DiagnosticTraceSchemaVersion,
                $"rtw-{sequence.ToString(CultureInfo.InvariantCulture)}",
                sequence,
                _diagnosticRuntimeInstanceId,
                string.IsNullOrWhiteSpace(SessionId) ? null : SessionId,
                trigger,
                DateTimeOffset.UtcNow,
                Stopwatch.GetTimestamp());

            AddDiagnosticTraceEventLocked(
                "window",
                trigger,
                eventType: null,
                messageId: promptMessageId,
                partId: null,
                deltaLength: null,
                applied: null,
                rejectReason: null,
                refreshKind: null,
                status: null,
                durationMs: null,
                messagesBefore: null,
                messagesAfter: null,
                workBoundariesBefore: null,
                workBoundariesAfter: null);
        }
    }

    private void RecordPromptPostTrace(string action, int? statusCode = null, double? durationMs = null)
    {
        RecordDiagnosticTraceEvent(
            "prompt-post",
            action,
            eventType: "session.prompt_async",
            messageId: _latestSubmittedPromptMessageId,
            partId: null,
            deltaLength: null,
            applied: null,
            rejectReason: null,
            refreshKind: null,
            status: statusCode?.ToString(CultureInfo.InvariantCulture),
            durationMs,
            messagesBefore: null,
            messagesAfter: null,
            workBoundariesBefore: null,
            workBoundariesAfter: null);
    }

    private void RecordDiagnosticTraceEvent(
        string phase,
        string action,
        string? eventType,
        string? messageId,
        string? partId,
        int? deltaLength,
        bool? applied,
        string? rejectReason,
        string? refreshKind,
        string? status,
        double? durationMs,
        int? messagesBefore,
        int? messagesAfter,
        int? workBoundariesBefore,
        int? workBoundariesAfter)
    {
        lock (_diagnosticSync)
        {
            if (_diagnosticTraceCurrentWindow is null)
            {
                return;
            }

            AddDiagnosticTraceEventLocked(
                phase,
                action,
                eventType,
                messageId,
                partId,
                deltaLength,
                applied,
                rejectReason,
                refreshKind,
                status,
                durationMs,
                messagesBefore,
                messagesAfter,
                workBoundariesBefore,
                workBoundariesAfter);
        }
    }

    private void RecordDiagnosticTraceFromEvent(OpenCodeRuntimeDiagnosticEvent entry)
    {
        lock (_diagnosticSync)
        {
            CloseExpiredDiagnosticTraceWindowLocked(DateTimeOffset.UtcNow, includeQuietWindow: false);
            if (_diagnosticTraceCurrentWindow is null && ShouldOpenDiagnosticTraceWindow(entry))
            {
                var sequence = Interlocked.Increment(ref _diagnosticTraceWindowSequence);
                _diagnosticTraceCurrentWindow = new RuntimeDiagnosticTraceWindowBuilder(
                    DiagnosticTraceSchemaVersion,
                    $"rtw-{sequence.ToString(CultureInfo.InvariantCulture)}",
                    sequence,
                    _diagnosticRuntimeInstanceId,
                    string.IsNullOrWhiteSpace(SessionId) ? null : SessionId,
                    $"event:{entry.EventType ?? entry.Kind}",
                    entry.TimestampUtc,
                    Stopwatch.GetTimestamp());
            }

            if (_diagnosticTraceCurrentWindow is null)
            {
                return;
            }

            AddDiagnosticTraceEventLocked(
                entry.Kind,
                entry.Action,
                entry.EventType,
                entry.MessageId,
                entry.PartId,
                entry.DeltaLength,
                entry.DeltaApplied,
                entry.DeltaRejectReason,
                entry.QueuedRefreshKind,
                status: null,
                entry.MillisecondsSincePreviousStreamingDeltaNotification,
                messagesBefore: null,
                messagesAfter: null,
                workBoundariesBefore: null,
                workBoundariesAfter: null);
        }
    }

    private void RecordDiagnosticTraceFromRefresh(OpenCodeRuntimeDiagnosticRefresh entry)
    {
        RecordDiagnosticTraceEvent(
            "refresh",
            entry.Phase,
            eventType: null,
            messageId: null,
            partId: null,
            deltaLength: null,
            applied: null,
            rejectReason: null,
            refreshKind: entry.RequestedKind,
            status: entry.Error is null ? null : "error",
            durationMs: null,
            entry.MessagesBefore,
            entry.MessagesAfter,
            entry.WorkBoundariesBefore,
            entry.WorkBoundariesAfter);

        if (entry.Phase is "complete" or "failed" or "cancelled" && IsDiagnosticTraceTerminalState())
        {
            RequestDiagnosticTraceWindowCompletion(entry.Phase == "complete" ? "completed" : entry.Phase, $"refresh-{entry.Phase}");
        }
    }

    private void RequestDiagnosticTraceWindowCompletion(string status, string action)
    {
        lock (_diagnosticSync)
        {
            CloseExpiredDiagnosticTraceWindowLocked(DateTimeOffset.UtcNow, includeQuietWindow: false);
            if (_diagnosticTraceCurrentWindow is null)
            {
                return;
            }

            RequestDiagnosticTraceWindowCompletionLocked(status, action);
        }
    }

    private void RequestDiagnosticTraceWindowCompletionLocked(string status, string action)
    {
        var window = _diagnosticTraceCurrentWindow!;
        if (window.CompletedAtUtc is not null)
        {
            return;
        }

        AddDiagnosticTraceEventLocked(
            "window",
            action,
            eventType: null,
            messageId: null,
            partId: null,
            deltaLength: null,
            applied: null,
            rejectReason: null,
            refreshKind: null,
            status,
            durationMs: null,
            messagesBefore: null,
            messagesAfter: null,
            workBoundariesBefore: null,
            workBoundariesAfter: null);

        window.Status = status;
        window.CompletedAtUtc = DateTimeOffset.UtcNow;
    }

    private void CompleteDiagnosticTraceWindowLocked(string status, string action)
    {
        AddDiagnosticTraceEventLocked(
            "window",
            action,
            eventType: null,
            messageId: null,
            partId: null,
            deltaLength: null,
            applied: null,
            rejectReason: null,
            refreshKind: null,
            status,
            durationMs: null,
            messagesBefore: null,
            messagesAfter: null,
            workBoundariesBefore: null,
            workBoundariesAfter: null);

        var window = _diagnosticTraceCurrentWindow!;
        window.Status = status;
        window.CompletedAtUtc ??= DateTimeOffset.UtcNow;
        EnqueueCompletedDiagnosticTraceWindowLocked(DateTimeOffset.UtcNow);
    }

    private void CloseExpiredDiagnosticTraceWindowLocked(DateTimeOffset now, bool includeQuietWindow)
    {
        var window = _diagnosticTraceCurrentWindow;
        if (window is null || window.CompletedAtUtc is null)
        {
            return;
        }

        var quietElapsed = includeQuietWindow && now - window.LastEventAtUtc >= DiagnosticTraceSettleQuietWindow;
        var hardElapsed = now - window.CompletedAtUtc.Value >= DiagnosticTraceSettleHardTimeout;
        if (!quietElapsed && !hardElapsed)
        {
            return;
        }

        EnqueueCompletedDiagnosticTraceWindowLocked(now);
    }

    private void EnqueueCompletedDiagnosticTraceWindowLocked(DateTimeOffset settledAtUtc)
    {
        var window = _diagnosticTraceCurrentWindow!;
        window.SettledAtUtc = settledAtUtc;
        _diagnosticTraceCompletedWindows.Enqueue(window.ToSnapshot(_diagnosticTraceDroppedWindowCount));
        _diagnosticTraceCurrentWindow = null;
        while (_diagnosticTraceCompletedWindows.Count > MaxDiagnosticTraceWindows)
        {
            _diagnosticTraceCompletedWindows.Dequeue();
            _diagnosticTraceDroppedWindowCount++;
        }
    }

    private void AddDiagnosticTraceEventLocked(
        string phase,
        string action,
        string? eventType,
        string? messageId,
        string? partId,
        int? deltaLength,
        bool? applied,
        string? rejectReason,
        string? refreshKind,
        string? status,
        double? durationMs,
        int? messagesBefore,
        int? messagesAfter,
        int? workBoundariesBefore,
        int? workBoundariesAfter)
    {
        var window = _diagnosticTraceCurrentWindow;
        if (window is null)
        {
            return;
        }

        UpdateDiagnosticTraceCounters(window, phase, action, applied);
        if (window.Events.Count >= MaxDiagnosticTraceEventsPerWindow)
        {
            window.DroppedEventCount++;
            return;
        }

        var timestampUtc = DateTimeOffset.UtcNow;
        window.LastEventAtUtc = timestampUtc;
        window.Events.Add(new OpenCodeRuntimeDiagnosticTraceEvent(
            Interlocked.Increment(ref _diagnosticTraceEventSequence),
            timestampUtc,
            Stopwatch.GetElapsedTime(window.StartTimestamp, Stopwatch.GetTimestamp()).TotalMilliseconds,
            NormalizeDiagnosticMetadata(phase, MaxDiagnosticTraceMetadataChars) ?? string.Empty,
            NormalizeDiagnosticMetadata(action, MaxDiagnosticTraceMetadataChars) ?? string.Empty,
            NormalizeDiagnosticMetadata(eventType, MaxDiagnosticTraceMetadataChars),
            NormalizeDiagnosticMetadata(messageId, MaxDiagnosticTraceMetadataChars),
            NormalizeDiagnosticMetadata(partId, MaxDiagnosticTraceMetadataChars),
            deltaLength,
            applied,
            NormalizeDiagnosticMetadata(rejectReason, MaxDiagnosticTraceMetadataChars),
            NormalizeDiagnosticMetadata(refreshKind, MaxDiagnosticTraceMetadataChars),
            NormalizeDiagnosticMetadata(status, MaxDiagnosticTraceMetadataChars),
            durationMs,
            messagesBefore,
            messagesAfter,
            workBoundariesBefore,
            workBoundariesAfter));
    }

    private static bool ShouldOpenDiagnosticTraceWindow(OpenCodeRuntimeDiagnosticEvent entry)
    {
        if (entry.SessionMatched == false)
        {
            return false;
        }

        return entry.Kind is "sse" or "global-sse" or "stream-delta"
               && (entry.EventType?.StartsWith("message.", StringComparison.Ordinal) == true
                   || entry.EventType?.StartsWith("session.", StringComparison.Ordinal) == true);
    }

    private bool IsDiagnosticTraceTerminalState()
    {
        return State is OpenCodeSessionState.Ready or OpenCodeSessionState.Faulted or OpenCodeSessionState.Disposed;
    }

    private static string? NormalizeDiagnosticMetadata(string? value, int maxChars = MaxDiagnosticTraceMetadataChars)
    {
        if (string.IsNullOrWhiteSpace(value) || maxChars <= 0)
        {
            return null;
        }

        var trimmed = value.Trim();
        StringBuilder? builder = null;
        for (var index = 0; index < trimmed.Length; index++)
        {
            var character = trimmed[index];
            if (!char.IsControl(character))
            {
                builder?.Append(character);
                continue;
            }

            builder ??= new StringBuilder(trimmed.Length).Append(trimmed, 0, index);
            if (character is '\r' or '\n' or '\t')
            {
                builder.Append(' ');
            }
        }

        var normalized = builder?.ToString() ?? trimmed;
        if (normalized.Length == 0)
        {
            return null;
        }

        return normalized.Length <= maxChars ? normalized : normalized[..maxChars];
    }

    private static void UpdateDiagnosticTraceCounters(RuntimeDiagnosticTraceWindowBuilder window, string phase, string action, bool? applied)
    {
        switch (phase)
        {
            case "prompt-post" when action == "start":
                window.PromptPostStarts++;
                break;
            case "prompt-post" when action == "complete":
                window.PromptPostCompletes++;
                break;
            case "prompt-post" when action is "failed" or "cancelled":
                window.PromptPostFailures++;
                break;
            case "sse" or "global-sse" when action == "received":
                window.SseEventsReceived++;
                window.SseEventsMatched++;
                break;
            case "sse" or "global-sse" when action == "ignored-session-mismatch" || action == "ignored-sync":
                window.SseEventsIgnored++;
                break;
            case "stream-delta" when applied == true:
                window.StreamingDeltasApplied++;
                break;
            case "stream-delta" when applied == false:
                window.StreamingDeltasRejected++;
                break;
            case "notify":
                window.TranscriptNotificationsEmitted++;
                break;
            case "refresh" when action == "queued":
                window.RefreshesQueued++;
                break;
            case "refresh" when action == "start":
                window.RefreshesStarted++;
                break;
            case "refresh" when action == "complete":
                window.RefreshesCompleted++;
                break;
            case "refresh" when action is "failed" or "cancelled":
                window.RefreshesFailed++;
                break;
            case "state":
                window.StateChanges++;
                break;
        }
    }

    private sealed class RuntimeDiagnosticTraceWindowBuilder
    {
        public RuntimeDiagnosticTraceWindowBuilder(
            string schemaVersion,
            string windowId,
            long sequence,
            string runtimeInstanceId,
            string? sessionId,
            string trigger,
            DateTimeOffset startedAtUtc,
            long startTimestamp)
        {
            SchemaVersion = schemaVersion;
            WindowId = windowId;
            Sequence = sequence;
            RuntimeInstanceId = runtimeInstanceId;
            SessionId = sessionId;
            Trigger = trigger;
            StartedAtUtc = startedAtUtc;
            StartTimestamp = startTimestamp;
            LastEventAtUtc = startedAtUtc;
        }

        public string SchemaVersion { get; }

        public string WindowId { get; }

        public long Sequence { get; }

        public string RuntimeInstanceId { get; }

        public string? SessionId { get; }

        public string Trigger { get; }

        public DateTimeOffset StartedAtUtc { get; }

        public long StartTimestamp { get; }

        public DateTimeOffset LastEventAtUtc { get; set; }

        public string Status { get; set; } = "current";

        public DateTimeOffset? CompletedAtUtc { get; set; }

        public DateTimeOffset? SettledAtUtc { get; set; }

        public int DroppedEventCount { get; set; }

        public int PromptPostStarts { get; set; }

        public int PromptPostCompletes { get; set; }

        public int PromptPostFailures { get; set; }

        public int SseEventsReceived { get; set; }

        public int SseEventsMatched { get; set; }

        public int SseEventsIgnored { get; set; }

        public int StreamingDeltasApplied { get; set; }

        public int StreamingDeltasRejected { get; set; }

        public int TranscriptNotificationsEmitted { get; set; }

        public int RefreshesQueued { get; set; }

        public int RefreshesStarted { get; set; }

        public int RefreshesCompleted { get; set; }

        public int RefreshesFailed { get; set; }

        public int StateChanges { get; set; }

        public List<OpenCodeRuntimeDiagnosticTraceEvent> Events { get; } = [];

        public OpenCodeRuntimeDiagnosticTraceWindow ToSnapshot(int droppedWindowCount)
        {
            return new OpenCodeRuntimeDiagnosticTraceWindow(
                SchemaVersion,
                WindowId,
                Sequence,
                RuntimeInstanceId,
                SessionId,
                Status,
                Trigger,
                StartedAtUtc,
                CompletedAtUtc,
                SettledAtUtc,
                CompletedAtUtc is null ? null : (CompletedAtUtc.Value - StartedAtUtc).TotalMilliseconds,
                SettledAtUtc is null ? null : (SettledAtUtc.Value - StartedAtUtc).TotalMilliseconds,
                DroppedEventCount,
                droppedWindowCount,
                new OpenCodeRuntimeDiagnosticTraceCounters(
                    PromptPostStarts,
                    PromptPostCompletes,
                    PromptPostFailures,
                    SseEventsReceived,
                    SseEventsMatched,
                    SseEventsIgnored,
                    StreamingDeltasApplied,
                    StreamingDeltasRejected,
                    TranscriptNotificationsEmitted,
                    RefreshesQueued,
                    RefreshesStarted,
                    RefreshesCompleted,
                    RefreshesFailed,
                    StateChanges),
                Events.ToArray());
        }
    }
}
