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
    private const int MaxDiagnosticRefreshSummariesPerWindow = 80;
    private const int MaxDiagnosticRoutesPerRefresh = 12;
    private const int MaxDiagnosticEventTypeSummaries = 24;
    private const int MaxDiagnosticAssistantAnswerChunkSizesPerWindow = 80;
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

    private void RecordPromptPostTrace(
        string action,
        int? statusCode = null,
        double? durationMs = null,
        int? partCount = null,
        int? attachmentCount = null,
        bool? modelPresent = null,
        bool? variantPresent = null,
        bool? agentPresent = null)
    {
        if (action == "start")
        {
            _diagnosticLastSubmitStartedAtUtc = DateTimeOffset.UtcNow;
        }

        if (action == "complete" && statusCode is { } promptStatus)
        {
            RecordDiagnosticPromptShape(promptStatus, durationMs, partCount, attachmentCount, modelPresent, variantPresent, agentPresent);
        }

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

    private void RecordDiagnosticPromptShape(
        int statusCode,
        double? durationMs,
        int? partCount,
        int? attachmentCount,
        bool? modelPresent,
        bool? variantPresent,
        bool? agentPresent)
    {
        var entry = new OpenCodeRuntimeDiagnosticEvent(
            Interlocked.Increment(ref _diagnosticSequence),
            DateTimeOffset.UtcNow,
            "prompt-post",
            "session.prompt_async",
            true,
            "shape",
            NormalizeDiagnosticMetadata(_latestSubmittedPromptMessageId),
            null,
            null,
            null,
            PromptPartCount: partCount,
            PromptAttachmentCount: attachmentCount,
            PromptModelPresent: modelPresent,
            PromptVariantPresent: variantPresent,
            PromptAgentPresent: agentPresent,
            PromptResponseStatus: statusCode,
            PromptDurationMs: durationMs);
        lock (_diagnosticSync)
        {
            _diagnosticEvents.Enqueue(entry);
            while (_diagnosticEvents.Count > MaxDiagnosticEvents)
            {
                _diagnosticEvents.Dequeue();
            }
        }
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
                workBoundariesAfter: null,
                receiveState: entry.ReceiveState,
                hubPhase: null,
                sessionIdSource: entry.SessionIdSource,
                propertiesSessionUpperFieldPresent: entry.PropertiesSessionUpperFieldPresent,
                propertiesSessionLowerFieldPresent: entry.PropertiesSessionLowerFieldPresent,
                activeSubscriptionMatched: entry.ActiveSubscriptionMatched,
                directoryHeaderPresent: entry.DirectoryHeaderPresent,
                directoryMatched: entry.DirectoryMatched,
                subscriberCount: null);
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

    private void RecordDiagnosticRefreshSummary(OpenCodeRuntimeDiagnosticRefreshSummary summary)
    {
        lock (_diagnosticSync)
        {
            if (_diagnosticTraceCurrentWindow is null)
            {
                return;
            }

            var window = _diagnosticTraceCurrentWindow;
            if (summary.AssistantAnswerDelta > 0)
            {
                window.AssistantAnswerGrowthTotal += summary.AssistantAnswerDelta;
                window.AddAssistantAnswerChunkSize(summary.AssistantAnswerDelta);
                window.AssistantAnswerLength = summary.PostMergeAssistantAnswerLength;
                window.LoadedSnapshotGrowth |= summary.LoadedSnapshotAssistantAnswerLength > summary.PostMergeAssistantAnswerLength - summary.AssistantAnswerDelta;
                window.PostMergeGrowth = true;
                window.LastGrowthSource = "refresh";
                window.LastGrowthRefreshSequence = summary.Sequence;
                if (summary.CompletedAtUtc is { } completedAtUtc)
                {
                    window.FirstAssistantGrowthAtUtc ??= completedAtUtc;
                    var previousGrowth = window.LastAssistantGrowthAtUtc;
                    window.LastAssistantGrowthAtUtc = completedAtUtc;
                    if (previousGrowth is { } previous && State is OpenCodeSessionState.Running or OpenCodeSessionState.WaitingForTool or OpenCodeSessionState.Cancelling)
                    {
                        window.MaxNoGrowthIntervalWhileRunningMs = Math.Max(
                            window.MaxNoGrowthIntervalWhileRunningMs,
                            Math.Max(0, (int)(completedAtUtc - previous).TotalMilliseconds));
                    }
                }
            }

            if (summary.ReasoningDelta > 0)
            {
                window.ReasoningGrowthTotal += summary.ReasoningDelta;
            }

            window.RefreshSummaries.Add(summary);
            while (window.RefreshSummaries.Count > MaxDiagnosticRefreshSummariesPerWindow)
            {
                window.RefreshSummaries.RemoveAt(0);
                window.DroppedRefreshSummaryCount++;
            }

            window.LastEventAtUtc = DateTimeOffset.UtcNow;
        }
    }

    private void RecordDiagnosticGlobalHubEvent(OpenCodeGlobalEventHubDiagnosticEvent diagnostic)
    {
        var currentSessionId = string.IsNullOrWhiteSpace(SessionId) ? null : SessionId;
        var relevance = diagnostic.GetRuntimeRelevance(_normalizedWorkspacePath, currentSessionId);
        if (!relevance.Record)
        {
            return;
        }

        var entry = new OpenCodeRuntimeDiagnosticEvent(
            Interlocked.Increment(ref _diagnosticSequence),
            DateTimeOffset.UtcNow,
            "global-hub",
            NormalizeDiagnosticMetadata(diagnostic.EventType),
            relevance.SessionMatched,
            NormalizeDiagnosticMetadata(diagnostic.Action) ?? string.Empty,
            null,
            null,
            null,
            null,
            ReceiveState: relevance.ReceiveState,
            RouteMode: "managed-global-event",
            SessionIdSource: diagnostic.SessionIdSource,
            PropertiesSessionUpperFieldPresent: diagnostic.PropertiesSessionUpperFieldPresent,
            PropertiesSessionLowerFieldPresent: diagnostic.PropertiesSessionLowerFieldPresent,
            ActiveSubscriptionMatched: relevance.ActiveSubscriptionMatched,
            DirectoryHeaderPresent: diagnostic.DirectoryHeaderPresent,
            DirectoryMatched: diagnostic.DirectoryMatched);
        lock (_diagnosticSync)
        {
            _diagnosticEvents.Enqueue(entry);
            while (_diagnosticEvents.Count > MaxDiagnosticEvents)
            {
                _diagnosticEvents.Dequeue();
            }

            if (_diagnosticTraceCurrentWindow is not null && relevance.IncludeInTrace)
            {
                AddDiagnosticTraceEventLocked(
                    "global-hub",
                    diagnostic.Phase,
                    diagnostic.EventType,
                    messageId: null,
                    partId: null,
                    deltaLength: null,
                    applied: null,
                    rejectReason: null,
                    refreshKind: null,
                    status: diagnostic.Action,
                    durationMs: diagnostic.DispatchDurationMs,
                    messagesBefore: null,
                    messagesAfter: null,
                    workBoundariesBefore: null,
                    workBoundariesAfter: null,
                    receiveState: relevance.ReceiveState,
                    hubPhase: diagnostic.Phase,
                    sessionIdSource: diagnostic.SessionIdSource,
                    propertiesSessionUpperFieldPresent: diagnostic.PropertiesSessionUpperFieldPresent,
                    propertiesSessionLowerFieldPresent: diagnostic.PropertiesSessionLowerFieldPresent,
                    activeSubscriptionMatched: relevance.ActiveSubscriptionMatched,
                    directoryHeaderPresent: diagnostic.DirectoryHeaderPresent,
                    directoryMatched: diagnostic.DirectoryMatched,
                    subscriberCount: diagnostic.SubscriberCount);
            }
        }
    }

    private void RecordDiagnosticSnapshotSseTextGrowth(string eventType, int assistantDelta, int reasoningDelta)
    {
        if (assistantDelta <= 0 && reasoningDelta <= 0)
        {
            return;
        }

        lock (_diagnosticSync)
        {
            if (_diagnosticTraceCurrentWindow is null)
            {
                return;
            }

            var window = _diagnosticTraceCurrentWindow;
            if (assistantDelta > 0)
            {
                window.AppliedSnapshotSseVisibleGrowth = true;
                window.LiveSseGrowth = true;
                window.AssistantAnswerGrowthTotal += assistantDelta;
                window.AssistantAnswerLength += assistantDelta;
                window.AddAssistantAnswerChunkSize(assistantDelta);
                window.LastGrowthSource = eventType;
                window.LastGrowthSseSequence = _diagnosticTraceEventSequence;
                var now = DateTimeOffset.UtcNow;
                window.FirstAssistantGrowthAtUtc ??= now;
                window.LastAssistantGrowthAtUtc = now;
            }

            if (reasoningDelta > 0)
            {
                window.ReasoningGrowthTotal += reasoningDelta;
            }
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
        int? workBoundariesAfter,
        string? receiveState = null,
        string? hubPhase = null,
        string? sessionIdSource = null,
        bool? propertiesSessionUpperFieldPresent = null,
        bool? propertiesSessionLowerFieldPresent = null,
        bool? activeSubscriptionMatched = null,
        bool? directoryHeaderPresent = null,
        bool? directoryMatched = null,
        int? subscriberCount = null)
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
        var traceEvent = new OpenCodeRuntimeDiagnosticTraceEvent(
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
            workBoundariesAfter,
            NormalizeDiagnosticMetadata(receiveState, MaxDiagnosticTraceMetadataChars),
            NormalizeDiagnosticMetadata(hubPhase, MaxDiagnosticTraceMetadataChars),
            NormalizeDiagnosticMetadata(sessionIdSource, MaxDiagnosticTraceMetadataChars),
            propertiesSessionUpperFieldPresent,
            propertiesSessionLowerFieldPresent,
            activeSubscriptionMatched,
            directoryHeaderPresent,
            directoryMatched,
            subscriberCount);
        window.Events.Add(traceEvent);
        ApplyDiagnosticTraceAggregate(window, traceEvent);
    }

    private static void ApplyDiagnosticTraceAggregate(RuntimeDiagnosticTraceWindowBuilder window, OpenCodeRuntimeDiagnosticTraceEvent traceEvent)
    {
        if (traceEvent.EventType is not null)
        {
            var key = (traceEvent.EventType, traceEvent.Action);
            window.EventTypeCounts.TryGetValue(key, out var count);
            window.EventTypeCounts[key] = count + 1;
        }

        if (traceEvent.Phase is "sse" or "global-sse" or "global-hub")
        {
            window.SseRouteMode = traceEvent.Phase == "global-hub" ? "managed-global-event" : window.SseRouteMode;
            if (traceEvent.Action is "received" or "unsupported-event"
                || traceEvent is { Phase: "global-hub", HubPhase: "raw" or "first-event", ReceiveState: "parsed" or "diagnostic-only-sync" })
            {
                window.ParsedSseEvents++;
                if (window.FirstSseEventAtUtc is null)
                {
                    window.FirstSseEventAtUtc = traceEvent.TimestampUtc;
                }
            }
        }

        if (traceEvent.Phase == "stream-delta")
        {
            if (traceEvent.Applied == true && traceEvent.DeltaLength.GetValueOrDefault() > 0)
            {
                window.AppliedDeltaVisibleGrowth = true;
                window.LiveSseGrowth = true;
                var deltaLength = traceEvent.DeltaLength.GetValueOrDefault();
                window.AddAssistantAnswerChunkSize(deltaLength);
                window.AssistantAnswerGrowthTotal += deltaLength;
                window.LastGrowthSource = "sse-delta";
                window.LastGrowthSseSequence = traceEvent.Sequence;
                window.FirstAssistantGrowthAtUtc ??= traceEvent.TimestampUtc;
                window.LastAssistantGrowthAtUtc = traceEvent.TimestampUtc;
            }
            else if (traceEvent.Applied == false)
            {
                window.DeltaApplyRejected = true;
            }
        }
    }

    private static bool ShouldOpenDiagnosticTraceWindow(OpenCodeRuntimeDiagnosticEvent entry)
    {
        if (entry.SessionMatched == false)
        {
            return false;
        }

        return entry.Kind is "sse" or "global-sse" or "global-hub" or "stream-delta"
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
            case "sse" or "global-sse" or "global-hub" when action == "received":
                window.SseEventsReceived++;
                window.SseEventsMatched++;
                break;
            case "sse" or "global-sse" when action == "unsupported-event":
                window.SseEventsReceived++;
                window.SseEventsMatched++;
                break;
            case "sse" or "global-sse" or "global-hub" when action == "ignored-session-mismatch" || action == "ignored-sync":
                window.SseEventsIgnored++;
                break;
            case "global-hub" when action.StartsWith("drop", StringComparison.Ordinal):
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

        public int DroppedRefreshSummaryCount { get; set; }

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

        public string SseRouteMode { get; set; } = "unknown";

        public int ParsedSseEvents { get; set; }

        public DateTimeOffset? FirstSseEventAtUtc { get; set; }

        public bool AppliedDeltaVisibleGrowth { get; set; }

        public bool AppliedSnapshotSseVisibleGrowth { get; set; }

        public bool DeltaApplyRejected { get; set; }

        public bool LiveSseGrowth { get; set; }

        public bool LoadedSnapshotGrowth { get; set; }

        public bool PostMergeGrowth { get; set; }

        public int AssistantAnswerLength { get; set; }

        public int AssistantAnswerGrowthTotal { get; set; }

        public int ReasoningGrowthTotal { get; set; }

        public int MaxNoGrowthIntervalWhileRunningMs { get; set; }

        public DateTimeOffset? LastAssistantGrowthAtUtc { get; set; }

        public DateTimeOffset? FirstAssistantGrowthAtUtc { get; set; }

        public string LastGrowthSource { get; set; } = "none";

        public long? LastGrowthRefreshSequence { get; set; }

        public long? LastGrowthSseSequence { get; set; }

        public Dictionary<(string EventType, string Action), int> EventTypeCounts { get; } = [];

        public List<int> AssistantAnswerChunkSizes { get; } = [];

        public List<OpenCodeRuntimeDiagnosticRefreshSummary> RefreshSummaries { get; } = [];

        public List<OpenCodeRuntimeDiagnosticTraceEvent> Events { get; } = [];

        public int DroppedAssistantAnswerChunkSizeCount { get; private set; }

        public void AddAssistantAnswerChunkSize(int deltaLength)
        {
            if (deltaLength <= 0)
            {
                return;
            }

            AssistantAnswerChunkSizes.Add(deltaLength);
            while (AssistantAnswerChunkSizes.Count > MaxDiagnosticAssistantAnswerChunkSizesPerWindow)
            {
                AssistantAnswerChunkSizes.RemoveAt(0);
                DroppedAssistantAnswerChunkSizeCount++;
            }
        }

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
                DroppedRefreshSummaryCount,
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
                new OpenCodeRuntimeDiagnosticTraceClassifications(
                    ClassifyOutputSource(),
                    ClassifyDeltaReceiveState(),
                    ClassifyLimiter()),
                new OpenCodeRuntimeDiagnosticTextGrowthSummary(
                    AssistantAnswerGrowthTotal > 0,
                    GetFirstAssistantAnswerGrowthAfterSubmitMs(),
                    MaxNoGrowthIntervalWhileRunningMs,
                    AssistantAnswerLength,
                    AssistantAnswerGrowthTotal,
                    ReasoningGrowthTotal,
                    AssistantAnswerChunkSizes.ToArray(),
                    DroppedAssistantAnswerChunkSizeCount,
                    LastGrowthSource,
                    LastGrowthRefreshSequence,
                    LastGrowthSseSequence,
                    AppliedDeltaVisibleGrowth,
                    AppliedSnapshotSseVisibleGrowth,
                    LoadedSnapshotGrowth,
                    PostMergeGrowth,
                    LiveSseGrowth),
                new OpenCodeRuntimeDiagnosticSseReceiveSummary(
                    SseRouteMode,
                    SseEventsReceived > 0 ? "connected" : "unknown",
                    CompletedAtUtc is null,
                    HasDirectoryHeaderEvidence(),
                    GetDirectoryHeaderMatched(),
                    CountRawEventsRead(),
                    CountParsedEvents(),
                    CountDeliveredEvents(),
                    CountHubReceiveState("heartbeat"),
                    CountHubReceiveState("missing-directory"),
                    CountHubReceiveState("missing-session-id"),
                    CountUnsupportedEvents(),
                    CountHubDirectoryMismatches(),
                    CountHubReceiveState("no-subscriber"),
                    CountHubReceiveState("parse-or-envelope-error"),
                    CountHubReceiveState("diagnostic-only-sync"),
                    CountHubPhase("reconnect"),
                    CountHubPhase("fail-closed"),
                    Events.Count(static entry => entry.Phase == "global-hub" && entry.SessionIdSource == "properties.sessionID"),
                    Events.Count(static entry => entry.Phase == "global-hub" && entry.SessionIdSource == "properties.sessionId"),
                    Events.Count(static entry => entry.Phase is "sse" or "global-sse" && entry.Action is "received" or "unsupported-event"),
                    Events.Count(static entry => entry.Phase is "sse" or "global-sse" && entry.Action == "ignored-session-mismatch"),
                    Events.Count(static entry => entry.Phase == "global-hub" && entry.ActiveSubscriptionMatched == true),
                    Events.Count(static entry => entry.Phase == "global-hub" && entry.ActiveSubscriptionMatched == false),
                    FirstSseEventAtUtc is null ? null : (FirstSseEventAtUtc.Value - StartedAtUtc).TotalMilliseconds,
                    Events.Where(static entry => entry.Phase == "global-hub" && entry.DurationMs is not null).Select(static entry => entry.DurationMs!.Value).DefaultIfEmpty().Max(),
                    Events.Where(static entry => entry.Phase == "global-hub" && entry.SubscriberCount is not null).Select(static entry => entry.SubscriberCount!.Value).DefaultIfEmpty().Max(),
                    Events
                        .Where(static entry => IsReceivePathPhase(entry.Phase) && entry.EventType is not null)
                        .GroupBy(static entry => (EventType: entry.EventType!, Action: entry.Action))
                        .OrderByDescending(static group => group.Count())
                        .ThenBy(static group => group.Key.EventType, StringComparer.Ordinal)
                        .ThenBy(static group => group.Key.Action, StringComparer.Ordinal)
                        .Take(MaxDiagnosticEventTypeSummaries)
                        .Select(static group => new OpenCodeRuntimeDiagnosticEventTypeCount(group.Key.EventType, group.Key.Action, group.Count()))
                        .ToArray()),
                RefreshSummaries.ToArray(),
                Events.ToArray());
        }

        private string ClassifyOutputSource()
        {
            if (DroppedEventCount > 0 || DroppedRefreshSummaryCount > 0)
            {
                return "insufficient";
            }

            if (AppliedDeltaVisibleGrowth)
            {
                return "delta-streaming";
            }

            if (AppliedSnapshotSseVisibleGrowth)
            {
                return "sse-snapshot-text-growth";
            }

            if (PostMergeGrowth || LoadedSnapshotGrowth)
            {
                return "refresh-backed-text-growth";
            }

            return Events.Any(static entry => entry.Phase is "refresh" or "sse" or "global-sse" or "global-hub" or "notify")
                ? "activity-only"
                : "insufficient";
        }

        private int CountHubPhase(string phase)
        {
            return Events.Count(entry => entry.Phase == "global-hub" && entry.HubPhase == phase);
        }

        private int CountHubStatus(string status)
        {
            return Events.Count(entry => entry.Phase == "global-hub" && entry.Status == status);
        }

        private int CountHubReceiveState(string receiveState)
        {
            return Events.Count(entry => entry.Phase == "global-hub" && entry.ReceiveState == receiveState);
        }

        private bool HasDirectoryHeaderEvidence()
        {
            return Events.Any(static entry => IsReceivePathPhase(entry.Phase) && entry.DirectoryHeaderPresent == true);
        }

        private bool? GetDirectoryHeaderMatched()
        {
            var headerEvents = Events.Where(static entry => IsReceivePathPhase(entry.Phase) && entry.DirectoryHeaderPresent == true).ToArray();
            if (headerEvents.Length == 0)
            {
                return null;
            }

            if (headerEvents.Any(static entry => entry.DirectoryMatched == false))
            {
                return false;
            }

            return headerEvents.Any(static entry => entry.DirectoryMatched == true) ? true : null;
        }

        private int CountRawEventsRead()
        {
            var hubRawEvents = CountHubPhase("raw") + CountHubPhase("first-event");
            return hubRawEvents > 0 ? hubRawEvents : CountSessionHandlerParsedEvents();
        }

        private int CountParsedEvents()
        {
            var sessionHandlerReceipts = CountSessionHandlerParsedEvents();
            return sessionHandlerReceipts > 0
                ? sessionHandlerReceipts
                : CountHubReceiveState("parsed") + CountHubReceiveState("diagnostic-only-sync");
        }

        private int CountDeliveredEvents()
        {
            return CountSessionHandlerParsedEvents();
        }

        private int CountUnsupportedEvents()
        {
            return Events.Count(static entry => entry.Phase is "sse" or "global-sse" && entry.Action == "unsupported-event")
                + CountHubReceiveState("unsupported-event");
        }

        private int CountHubDirectoryMismatches()
        {
            return Events.Count(static entry => entry.Phase == "global-hub" && entry.ReceiveState == "directory-mismatch");
        }

        private int CountSessionReceiveEvents()
        {
            return Events.Count(static entry => entry.Phase is "sse" or "global-sse" && entry.Action == "received");
        }

        private int CountSessionHandlerParsedEvents()
        {
            return Events.Count(static entry => entry.Phase is "sse" or "global-sse"
                && entry.Action is "received" or "unsupported-event" or "ignored-session-mismatch" or "ignored-sync");
        }

        private string ClassifyDeltaReceiveState()
        {
            if (DroppedEventCount > 0 || DroppedRefreshSummaryCount > 0)
            {
                return "insufficient";
            }

            var receiveEvents = Events.Where(static entry => IsReceivePathPhase(entry.Phase)).ToArray();
            if (receiveEvents.Any(static entry => entry.Action == "no-subscription"))
            {
                return "no-subscription";
            }

            if (receiveEvents.Any(static entry => entry.Phase is "sse" or "global-sse" && (entry.Action == "ignored-session-mismatch" || entry.ReceiveState == "session-mismatch")))
            {
                return "session-mismatch";
            }

            if (DeltaApplyRejected)
            {
                return "apply-rejected";
            }

            if (AppliedDeltaVisibleGrowth || AppliedSnapshotSseVisibleGrowth)
            {
                return "applied-visible-growth";
            }

            if (receiveEvents.Any(static entry => entry.Phase == "stream-delta" && entry.Applied == true))
            {
                return "applied-no-visible-growth";
            }

            if (receiveEvents.Any(static entry => entry.Phase == "global-hub" && (entry.Action.StartsWith("drop", StringComparison.Ordinal) || entry.ReceiveState is "directory-mismatch" or "missing-directory" or "missing-session-id" or "unsupported-event" or "no-subscriber")))
            {
                return "hub-filtered";
            }

            if (receiveEvents.Any(static entry => entry.Phase is "sse" or "global-sse" && entry.Action == "unsupported-event"))
            {
                return "raw-events-no-delta";
            }

            if (receiveEvents.Length > 0 && !receiveEvents.Any(static entry => IsDeltaCapableEvent(entry.EventType)))
            {
                return receiveEvents.All(static entry => entry.EventType is null || entry.EventType.StartsWith("server.", StringComparison.Ordinal))
                    ? "connected-only"
                    : "raw-events-no-delta";
            }

            return "unknown";
        }

        private string ClassifyLimiter()
        {
            if (DroppedEventCount > 0 || DroppedRefreshSummaryCount > 0 || RefreshSummaries.Count == 0)
            {
                return "insufficient";
            }

            var completed = RefreshSummaries.Where(static summary => summary.Status == "complete").ToArray();
            if (completed.Length == 0)
            {
                return "unknown";
            }

            var latest = completed[^1];
            var wall = latest.DurationMs.GetValueOrDefault();
            if (wall <= 0)
            {
                return "unknown";
            }

            if (latest.RefreshLockWaitMs >= Math.Max(100, wall * 0.5))
            {
                return "refresh-lock-limited";
            }

            if (Math.Max(latest.PreflightStateLockWaitMs, latest.MergeStateLockWaitMs.GetValueOrDefault()) >= Math.Max(100, wall * 0.5))
            {
                return "state-lock-limited";
            }

            if (latest.MaxRouteDurationMs.GetValueOrDefault() >= Math.Max(150, wall * 0.5))
            {
                return "route-response-limited";
            }

            var mergeNotify = latest.MergeStateLockDurationMs.GetValueOrDefault() + latest.NotifyDurationMs.GetValueOrDefault();
            if (mergeNotify >= Math.Max(100, wall * 0.5))
            {
                return "merge/notify-limited";
            }

            if (latest.Source == "poll-tick"
                && latest.PreviousCompletionGapMs is { } previousGapMs
                && previousGapMs >= PollDelay.TotalMilliseconds - 50
                && previousGapMs <= PollDelay.TotalMilliseconds + Math.Max(100, wall)
                && latest.MaxRouteDurationMs.GetValueOrDefault() < 100
                && latest.RefreshLockWaitMs < 50
                && latest.PreflightStateLockWaitMs < 50
                && latest.MergeStateLockWaitMs.GetValueOrDefault() < 50)
            {
                return "poll/idle-limited";
            }

            return "unknown";
        }

        private int GetFirstAssistantAnswerGrowthAfterSubmitMs()
        {
            if (FirstAssistantGrowthAtUtc is { } firstGrowthAtUtc)
            {
                return Math.Max(0, (int)(firstGrowthAtUtc - StartedAtUtc).TotalMilliseconds);
            }

            var first = RefreshSummaries.FirstOrDefault(static summary => summary.AssistantAnswerDelta > 0);
            return first is null ? -1 : Math.Max(0, (int)(first.CompletedAtUtc.GetValueOrDefault(first.StartedAtUtc) - StartedAtUtc).TotalMilliseconds);
        }

        private static bool IsDeltaCapableEvent(string? eventType)
        {
            return eventType is "message.part.delta" or "message.updated" or "message.part.updated";
        }

        private static bool IsReceivePathPhase(string? phase)
        {
            return phase is "sse" or "global-sse" or "global-hub" or "stream-delta";
        }
    }
}
