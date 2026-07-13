using System.Diagnostics;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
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
    private const int MaxDiagnosticUpstreamEventsPerWindow = 120;
    private const int MaxDiagnosticUpstreamStageSummaries = 48;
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
                _diagnosticTraceCurrentWindow?.ToSnapshot(_diagnosticTraceDroppedWindowCount, GetDiagnosticSidecarProvenance()),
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
                _diagnosticActiveCorrelationLabel,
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
        int? workBoundariesAfter,
        double? receiveToApplyMs = null,
        double? stateLockWaitMs = null,
        double? stateLockDurationMs = null,
        double? applyToNotifyMs = null,
        bool? activeRefreshOverlap = null)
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
                workBoundariesAfter,
                receiveToApplyMs: receiveToApplyMs,
                stateLockWaitMs: stateLockWaitMs,
                stateLockDurationMs: stateLockDurationMs,
                applyToNotifyMs: applyToNotifyMs,
                activeRefreshOverlap: activeRefreshOverlap);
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
                    _diagnosticActiveCorrelationLabel,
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
                subscriberCount: null,
                receiveToApplyMs: entry.ReceiveToApplyMs,
                stateLockWaitMs: entry.StateLockWaitMs,
                stateLockDurationMs: entry.StateLockDurationMs,
                applyToNotifyMs: entry.ApplyToNotifyMs,
                activeRefreshOverlap: entry.ActiveRefreshOverlap);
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
            _diagnosticRefreshSummaryHistory.Enqueue(summary);
            while (_diagnosticRefreshSummaryHistory.Count > MaxDiagnosticRefreshes)
            {
                _diagnosticRefreshSummaryHistory.Dequeue();
            }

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

    private void RecordTaskMetadataTransitionFromPartElement(
        string source,
        string action,
        string? messageId,
        string? partId,
        JsonElement part)
    {
        if (!string.Equals(GetOptionalString(part, "type"), "tool", StringComparison.OrdinalIgnoreCase)
            || !string.Equals(GetOptionalString(part, "tool"), "task", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        var stateMetadataPresent = false;
        var topLevelMetadataPresent = false;
        var stateMetadataChildPresent = false;
        var topLevelMetadataChildPresent = false;
        var authoritative = false;
        var childSessionId = (string?)null;
        var parentSessionId = (string?)null;

        if (part.TryGetProperty("state", out var state) && state.ValueKind == JsonValueKind.Object)
        {
            if (state.TryGetProperty("metadata", out var stateMetadata) && stateMetadata.ValueKind == JsonValueKind.Object)
            {
                stateMetadataPresent = true;
                stateMetadataChildPresent = TaskMetadataHasChildSessionId(stateMetadata);
                authoritative = TryGetTaskMetadataIdentity(stateMetadata, SessionId, out var parsedChildSessionId, out var parsedParentSessionId);
                if (authoritative)
                {
                    childSessionId = parsedChildSessionId;
                    parentSessionId = parsedParentSessionId;
                }
            }
        }

        if (!authoritative && part.TryGetProperty("metadata", out var topLevelMetadata) && topLevelMetadata.ValueKind == JsonValueKind.Object)
        {
            topLevelMetadataPresent = true;
            topLevelMetadataChildPresent = TaskMetadataHasChildSessionId(topLevelMetadata);
            authoritative = TryGetTaskMetadataIdentity(topLevelMetadata, SessionId, out var parsedChildSessionId, out var parsedParentSessionId);
            if (authoritative)
            {
                childSessionId = parsedChildSessionId;
                parentSessionId = parsedParentSessionId;
            }
        }

        var hasAnyMetadata = stateMetadataPresent || topLevelMetadataPresent;
        RecordTaskMetadataTransition(new OpenCodeRuntimeTaskMetadataTransition(
            Interlocked.Increment(ref _diagnosticSequence),
            DateTimeOffset.UtcNow,
            NormalizeDiagnosticMetadata(source) ?? "unknown",
            NormalizeDiagnosticMetadata(action) ?? "unknown",
            NormalizeDiagnosticMetadata(messageId),
            NormalizeDiagnosticMetadata(partId),
            NormalizeDiagnosticMetadata(GetOptionalString(part, "callID") ?? GetOptionalString(part, "callId")),
            part.TryGetProperty("state", out var statusState) && statusState.ValueKind == JsonValueKind.Object
                ? NormalizeDiagnosticMetadata(GetOptionalString(statusState, "status"))
                : null,
            true,
            stateMetadataPresent,
            topLevelMetadataPresent,
            stateMetadataChildPresent,
            topLevelMetadataChildPresent,
            authoritative,
            TokenizeTaskDiagnosticIdentifier("childSession", childSessionId),
            TokenizeTaskDiagnosticIdentifier("session", parentSessionId),
            authoritative
                ? "task-metadata.authoritative-child-present"
                : hasAnyMetadata
                    ? "task-metadata.present-without-authoritative-child"
                    : "task-metadata.absent"));
    }

    private void RecordTaskMetadataTransitionFromParsedToolPart(
        string source,
        string action,
        string? messageId,
        string? partId,
        OpenCodeToolMessagePart toolPart)
    {
        var isTask = string.Equals(toolPart.ToolName, "task", StringComparison.OrdinalIgnoreCase);
        if (!isTask)
        {
            return;
        }

        var hasMetadata = toolPart.Details.TryGetValue("metadata", out var metadataText)
            && !string.IsNullOrWhiteSpace(metadataText);
        var childSessionId = (string?)null;
        var parentSessionId = (string?)null;
        var authoritative = false;
        if (hasMetadata)
        {
            authoritative = TryGetTaskToolMetadataIdentity(toolPart, SessionId, out var parsedChildSessionId, out var parsedParentSessionId);
            if (authoritative)
            {
                childSessionId = parsedChildSessionId;
                parentSessionId = parsedParentSessionId;
            }
        }

        RecordTaskMetadataTransition(new OpenCodeRuntimeTaskMetadataTransition(
            Interlocked.Increment(ref _diagnosticSequence),
            DateTimeOffset.UtcNow,
            NormalizeDiagnosticMetadata(source) ?? "unknown",
            NormalizeDiagnosticMetadata(action) ?? "unknown",
            NormalizeDiagnosticMetadata(messageId),
            NormalizeDiagnosticMetadata(partId),
            NormalizeDiagnosticMetadata(toolPart.CallId),
            toolPart.Status.ToString(),
            true,
            false,
            false,
            false,
            false,
            authoritative,
            TokenizeTaskDiagnosticIdentifier("childSession", childSessionId),
            TokenizeTaskDiagnosticIdentifier("session", parentSessionId),
            authoritative
                ? "task-metadata.authoritative-child-present"
                : hasMetadata
                    ? "task-metadata.present-without-authoritative-child"
                    : "task-metadata.absent"));
    }

    private string? TokenizeTaskDiagnosticIdentifier(string kind, string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes($"{kind}\0{value.Trim()}"));
        return $"{kind}:{Convert.ToHexString(bytes, 0, 8).ToLowerInvariant()}";
    }

    private void RecordTaskMetadataTransition(OpenCodeRuntimeTaskMetadataTransition transition)
    {
        lock (_diagnosticSync)
        {
            _taskMetadataTransitions.Enqueue(transition);
            while (_taskMetadataTransitions.Count > MaxTaskMetadataTransitions)
            {
                _taskMetadataTransitions.Dequeue();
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
            if (assistantDelta > 0 && IsUsefulDiagnosticTranscriptMessageEvent(eventType))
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
        _diagnosticTraceCompletedWindows.Enqueue(window.ToSnapshot(_diagnosticTraceDroppedWindowCount, GetDiagnosticSidecarProvenance()));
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
        int? subscriberCount = null,
        double? receiveToApplyMs = null,
        double? stateLockWaitMs = null,
        double? stateLockDurationMs = null,
        double? applyToNotifyMs = null,
        bool? activeRefreshOverlap = null)
    {
        var window = _diagnosticTraceCurrentWindow;
        if (window is null)
        {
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
            subscriberCount,
            receiveToApplyMs,
            stateLockWaitMs,
            stateLockDurationMs,
            applyToNotifyMs,
            activeRefreshOverlap);
        UpdateDiagnosticTraceCounters(window, phase, action, eventType, applied);
        ApplyDiagnosticTraceAggregate(window, traceEvent);
        if (window.Events.Count >= MaxDiagnosticTraceEventsPerWindow)
        {
            window.DroppedEventCount++;
            return;
        }

        window.Events.Add(traceEvent);
    }

    private OpenCodeRuntimeDiagnosticSidecarProvenance GetDiagnosticSidecarProvenance()
    {
        return _diagnosticSidecarProvenance
               ?? OpenCodeRuntimeDiagnosticSidecarProvenance.Unknown(
                   OpenCodeRuntimeSidecarResolver.ExpectedForkSourceCommit,
                   OpenCodeRuntimeStreamDiagnostics.SchemaMarker,
                   OpenCodeRuntimeStreamDiagnostics.IsEnabled());
    }

    private void RecordUpstreamStreamDiagnostics(JsonElement root, string? correlationLabel)
    {
        var schema = GetOptionalString(root, "schema") ?? "unknown";
        var enabled = GetOptionalBoolean(root, "enabled") == true;
        var dropped = root.TryGetProperty("dropped", out var droppedProperty) && droppedProperty.TryGetInt32(out var droppedValue)
            ? Math.Max(0, droppedValue)
            : 0;
        var droppedSummaries = root.TryGetProperty("droppedSummaries", out var droppedSummariesProperty) && droppedSummariesProperty.TryGetInt32(out var droppedSummariesValue)
            ? Math.Max(0, droppedSummariesValue)
            : 0;
        var overflow = GetOptionalBoolean(root, "overflow") == true || dropped > 0;
        var summaryOverflow = GetOptionalBoolean(root, "summaryOverflow") == true || droppedSummaries > 0;
        var stageSummaries = root.TryGetProperty("stageSummaries", out var summariesProperty) && summariesProperty.ValueKind == JsonValueKind.Array
            ? summariesProperty.EnumerateArray().Select(item => ParseUpstreamStageSummary(item, correlationLabel)).Where(item => item is not null).Select(item => item!).ToArray()
            : Array.Empty<OpenCodeRuntimeDiagnosticUpstreamStageSummary>();
        var events = root.TryGetProperty("events", out var eventsProperty) && eventsProperty.ValueKind == JsonValueKind.Array
            ? eventsProperty.EnumerateArray().Select(item => ParseUpstreamDiagnosticEvent(item, correlationLabel)).Where(item => item is not null).Select(item => item!).ToArray()
            : Array.Empty<OpenCodeRuntimeDiagnosticUpstreamEvent>();

        lock (_diagnosticSync)
        {
            var window = _diagnosticTraceCurrentWindow;
            if (window is null || !string.Equals(window.CorrelationLabel, correlationLabel, StringComparison.Ordinal))
            {
                return;
            }

            window.UpstreamSchemaMarker = NormalizeDiagnosticMetadata(schema) ?? "unknown";
            window.UpstreamEnabled = enabled;
            window.UpstreamDroppedEventCount = dropped;
            window.UpstreamOverflow = overflow;
            window.UpstreamDroppedStageSummaryCount = droppedSummaries;
            window.UpstreamStageSummaryOverflow = summaryOverflow;
            window.UpstreamStageSummaries.Clear();
            window.UpstreamStageSummaries.AddRange(stageSummaries.Take(MaxDiagnosticUpstreamStageSummaries));
            if (stageSummaries.Length > MaxDiagnosticUpstreamStageSummaries)
            {
                window.UpstreamDroppedStageSummaryCount += stageSummaries.Length - MaxDiagnosticUpstreamStageSummaries;
                window.UpstreamStageSummaryOverflow = true;
            }

            foreach (var entry in events)
            {
                if (window.UpstreamEvents.Count >= MaxDiagnosticUpstreamEventsPerWindow)
                {
                    window.UpstreamDroppedEventCount++;
                    window.UpstreamOverflow = true;
                    continue;
                }

                window.UpstreamEvents.Add(entry);
            }

            AddDiagnosticTraceEventLocked(
                "upstream-chain",
                enabled ? "snapshot" : "disabled",
                eventType: null,
                messageId: null,
                partId: null,
                deltaLength: null,
                applied: null,
                rejectReason: null,
                refreshKind: null,
                status: schema,
                durationMs: null,
                messagesBefore: null,
                messagesAfter: null,
                workBoundariesBefore: null,
                workBoundariesAfter: null);
        }
    }

    private static OpenCodeRuntimeDiagnosticUpstreamStageSummary? ParseUpstreamStageSummary(JsonElement item, string? correlationLabel)
    {
        if (item.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        var stage = NormalizeDiagnosticMetadata(GetOptionalString(item, "stage"));
        if (stage is null)
        {
            return null;
        }

        var correlation = GetOptionalString(item, "correlation");
        var correlationMatched = !string.IsNullOrWhiteSpace(correlationLabel)
            && string.Equals(correlation, correlationLabel, StringComparison.Ordinal);
        return new OpenCodeRuntimeDiagnosticUpstreamStageSummary(
            stage,
            NormalizeDiagnosticMetadata(GetOptionalString(item, "action")) ?? "unknown",
            NormalizeDiagnosticMetadata(GetOptionalString(item, "eventType")) ?? "unknown",
            GetOptionalInt(item, "count").GetValueOrDefault(),
            correlationMatched,
            NormalizeDiagnosticMetadata(GetOptionalString(item, "shape")) ?? "unknown",
            NormalizeDiagnosticMetadata(GetOptionalString(item, "routeMode")) ?? "unknown",
            GetOptionalDouble(item, "firstRelativeMs").GetValueOrDefault(),
            GetOptionalDouble(item, "lastRelativeMs").GetValueOrDefault(),
            GetOptionalDouble(item, "minRelativeMs").GetValueOrDefault(),
            GetOptionalDouble(item, "maxRelativeMs").GetValueOrDefault(),
            GetOptionalInt(item, "minCount"),
            GetOptionalInt(item, "maxCount"),
            GetOptionalInt(item, "minLength"),
            GetOptionalInt(item, "maxLength"),
            GetOptionalInt(item, "lengthTotal").GetValueOrDefault());
    }

    private static OpenCodeRuntimeDiagnosticUpstreamEvent? ParseUpstreamDiagnosticEvent(JsonElement item, string? correlationLabel)
    {
        if (item.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        var stage = NormalizeDiagnosticMetadata(GetOptionalString(item, "stage"));
        if (stage is null)
        {
            return null;
        }

        var correlation = GetOptionalString(item, "correlation");
        var correlationMatched = !string.IsNullOrWhiteSpace(correlationLabel)
            && string.Equals(correlation, correlationLabel, StringComparison.Ordinal);
        return new OpenCodeRuntimeDiagnosticUpstreamEvent(
            item.TryGetProperty("seq", out var seqProperty) && seqProperty.TryGetInt64(out var seq) ? seq : 0,
            item.TryGetProperty("relativeMs", out var relativeMsProperty) && relativeMsProperty.TryGetDouble(out var relativeMs) ? Math.Max(0, relativeMs) : 0,
            stage,
            NormalizeDiagnosticMetadata(GetOptionalString(item, "action")),
            NormalizeDiagnosticMetadata(GetOptionalString(item, "eventType")),
            GetOptionalInt(item, "count"),
            GetOptionalInt(item, "length"),
            NormalizeDiagnosticMetadata(GetOptionalString(item, "readiness")),
            GetOptionalBoolean(item, "overflow"),
            NormalizeDiagnosticMetadata(GetOptionalString(item, "routeMode")),
            NormalizeDiagnosticMetadata(GetOptionalString(item, "shape")),
            string.IsNullOrWhiteSpace(correlation) ? null : correlationMatched,
            GetOptionalBoolean(item, "match"));
    }

    private static int? GetOptionalInt(JsonElement element, string propertyName)
    {
        return element.TryGetProperty(propertyName, out var property) && property.TryGetInt32(out var value)
            ? Math.Max(0, value)
            : null;
    }

    private static double? GetOptionalDouble(JsonElement element, string propertyName)
    {
        return element.TryGetProperty(propertyName, out var property) && property.TryGetDouble(out var value) && double.IsFinite(value)
            ? Math.Max(0, value)
            : null;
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
            window.HasReceivePathEvent = true;
            window.ReceivePathEventCount++;
            if (traceEvent.EventType is not null && !traceEvent.EventType.StartsWith("server.", StringComparison.Ordinal))
            {
                window.ReceivePathNonServerEventCount++;
            }

            if (traceEvent.EventType is not null)
            {
                var receiveKey = (traceEvent.EventType, traceEvent.Action);
                window.ReceiveEventTypeCounts.TryGetValue(receiveKey, out var receiveCount);
                window.ReceiveEventTypeCounts[receiveKey] = receiveCount + 1;
            }

            if (traceEvent.Phase is "sse" or "global-sse"
                && traceEvent.Action is "received" or "unsupported-event" or "ignored-session-mismatch" or "ignored-sync")
            {
                window.RawSseEventsRead++;
                window.DeliveredSseEvents++;
            }

            if (traceEvent.Phase == "global-hub")
            {
                if (traceEvent.HubPhase is "raw" or "first-event")
                {
                    window.RawSseEventsRead++;
                }

                if (traceEvent.HubPhase == "reconnect")
                {
                    window.ReconnectCount++;
                }

                if (traceEvent.HubPhase == "fail-closed")
                {
                    window.FailClosedCount++;
                }

                switch (traceEvent.ReceiveState)
                {
                    case "heartbeat":
                        window.IgnoredHeartbeats++;
                        break;
                    case "missing-directory":
                        window.IgnoredMissingDirectory++;
                        break;
                    case "missing-session-id":
                        window.IgnoredMissingSessionId++;
                        break;
                    case "unsupported-event":
                        window.IgnoredUnsupportedEventCount++;
                        break;
                    case "directory-mismatch":
                        window.DirectoryMismatchCount++;
                        break;
                    case "no-subscriber":
                        window.NoSubscriberDropCount++;
                        break;
                    case "parse-or-envelope-error":
                        window.ParseOrEnvelopeErrorCount++;
                        break;
                    case "diagnostic-only-sync":
                        window.DiagnosticOnlySyncEventCount++;
                        break;
                }

                if (traceEvent.SessionIdSource == "properties.sessionID")
                {
                    window.SessionIdFromUpperFieldCount++;
                }
                else if (traceEvent.SessionIdSource == "properties.sessionId")
                {
                    window.SessionIdFromLowerFieldCount++;
                }

                if (traceEvent.ActiveSubscriptionMatched == true)
                {
                    window.ActiveSubscriptionMatchCount++;
                }
                else if (traceEvent.ActiveSubscriptionMatched == false)
                {
                    window.ActiveSubscriptionMismatchCount++;
                }

                if (traceEvent.DurationMs is { } dispatchDurationMs)
                {
                    window.MaxGlobalHubDispatchDurationMs = Math.Max(window.MaxGlobalHubDispatchDurationMs, dispatchDurationMs);
                }

                if (traceEvent.SubscriberCount is { } subscriberCount)
                {
                    window.MaxGlobalHubSubscriberCount = Math.Max(window.MaxGlobalHubSubscriberCount, subscriberCount);
                }
            }

            if (traceEvent.Phase is "sse" or "global-sse" && traceEvent.Action == "unsupported-event")
            {
                window.IgnoredUnsupportedEventCount++;
            }

            if (traceEvent.Phase is "sse" or "global-sse" && traceEvent.Action is "received" or "unsupported-event")
            {
                window.SessionIdMatchCount++;
            }
            else if (traceEvent.Phase is "sse" or "global-sse" && traceEvent.Action == "ignored-session-mismatch")
            {
                window.SessionIdMismatchCount++;
            }

            if (traceEvent.DirectoryHeaderPresent == true)
            {
                window.DirectoryHeaderPresentEvidence = true;
            }

            if (traceEvent.DirectoryMatched == true)
            {
                window.DirectoryHeaderMatchedEvidence = true;
            }
            else if (traceEvent.DirectoryMatched == false)
            {
                window.DirectoryHeaderMismatchedEvidence = true;
            }

            if (traceEvent.Action == "no-subscription")
            {
                window.HasNoSubscriptionReceiveEvent = true;
            }

            if (traceEvent.Action == "ignored-session-mismatch" || traceEvent.ReceiveState == "session-mismatch")
            {
                window.HasSessionMismatchReceiveEvent = true;
            }

            if (traceEvent.Phase == "global-hub" && (traceEvent.Action.StartsWith("drop", StringComparison.Ordinal) || traceEvent.ReceiveState is "directory-mismatch" or "missing-directory" or "missing-session-id" or "unsupported-event" or "no-subscriber"))
            {
                window.HasHubFilteredReceiveEvent = true;
            }

            if (traceEvent.Action == "unsupported-event")
            {
                window.HasUnsupportedReceiveEvent = true;
            }

            if (IsUsefulDiagnosticTranscriptMessageEvent(traceEvent.EventType))
            {
                window.HasDeltaCapableReceiveEvent = true;
            }

            if (IsUsefulDiagnosticTranscriptMessageEvent(traceEvent.EventType) && traceEvent.Action is "received" or "unsupported-event" or "applied")
            {
                window.RuntimeReceivedUsefulTranscriptMessageEvent = true;
            }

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
            window.HasReceivePathEvent = true;
            if (IsUsefulDiagnosticTranscriptMessageEvent(traceEvent.EventType))
            {
                window.HasDeltaCapableReceiveEvent = true;
            }

            if (IsUsefulDiagnosticTranscriptMessageEvent(traceEvent.EventType) && traceEvent.Action is "received" or "unsupported-event" or "applied")
            {
                window.RuntimeReceivedUsefulTranscriptMessageEvent = true;
            }

            if (traceEvent.Applied == true && IsUsefulDiagnosticTranscriptMessageEvent(traceEvent.EventType) && traceEvent.DeltaLength.GetValueOrDefault() > 0)
            {
                window.AppliedDeltaVisibleGrowth = true;
                window.LiveSseGrowth = true;
                var deltaLength = traceEvent.DeltaLength.GetValueOrDefault();
                window.RecordStreamingDeltaTiming(traceEvent, deltaLength);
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
                window.RecordRejectedStreamingDeltaTiming(traceEvent);
            }
        }
    }

    private string? GetCurrentDiagnosticTraceCorrelationLabel()
    {
        lock (_diagnosticSync)
        {
            return _diagnosticTraceCurrentWindow?.CorrelationLabel;
        }
    }

    private void UpdateDiagnosticProtocolProbeSnapshot(OpenCodeStreamingProtocolProbeSnapshot snapshot)
    {
        lock (_diagnosticSync)
        {
            if (_diagnosticTraceCurrentWindow is not null)
            {
                _diagnosticTraceCurrentWindow.ProtocolProbeSnapshot = snapshot;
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
               && entry.EventType?.StartsWith("message.", StringComparison.Ordinal) == true;
    }

    private static bool IsUsefulDiagnosticTranscriptMessageEvent(string? eventType)
    {
        return eventType is "message.part.delta" or "message.updated" or "message.part.updated";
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

    private static void UpdateDiagnosticTraceCounters(RuntimeDiagnosticTraceWindowBuilder window, string phase, string action, string? eventType, bool? applied)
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
            case "stream-delta" when applied == true && IsUsefulDiagnosticTranscriptMessageEvent(eventType):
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
            string? correlationLabel,
            string trigger,
            DateTimeOffset startedAtUtc,
            long startTimestamp)
        {
            SchemaVersion = schemaVersion;
            WindowId = windowId;
            Sequence = sequence;
            RuntimeInstanceId = runtimeInstanceId;
            SessionId = sessionId;
            CorrelationLabel = correlationLabel;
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

        public string? CorrelationLabel { get; }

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

        public Dictionary<(string EventType, string Action), int> ReceiveEventTypeCounts { get; } = [];

        public List<int> AssistantAnswerChunkSizes { get; } = [];

        public List<OpenCodeRuntimeDiagnosticRefreshSummary> RefreshSummaries { get; } = [];

        public List<OpenCodeRuntimeDiagnosticTraceEvent> Events { get; } = [];

        public List<OpenCodeRuntimeDiagnosticUpstreamEvent> UpstreamEvents { get; } = [];

        public List<OpenCodeRuntimeDiagnosticUpstreamStageSummary> UpstreamStageSummaries { get; } = [];

        public string UpstreamSchemaMarker { get; set; } = OpenCodeRuntimeStreamDiagnostics.SchemaMarker;

        public OpenCodeStreamingProtocolProbeSnapshot? ProtocolProbeSnapshot { get; set; }

        public bool UpstreamEnabled { get; set; }

        public int UpstreamDroppedEventCount { get; set; }

        public bool UpstreamOverflow { get; set; }

        public int UpstreamDroppedStageSummaryCount { get; set; }

        public bool UpstreamStageSummaryOverflow { get; set; }

        public bool HasReceivePathEvent { get; set; }

        public bool HasNoSubscriptionReceiveEvent { get; set; }

        public bool HasSessionMismatchReceiveEvent { get; set; }

        public bool HasHubFilteredReceiveEvent { get; set; }

        public bool HasUnsupportedReceiveEvent { get; set; }

        public bool HasDeltaCapableReceiveEvent { get; set; }

        public bool RuntimeReceivedUsefulTranscriptMessageEvent { get; set; }

        public int ReceivePathEventCount { get; set; }

        public int ReceivePathNonServerEventCount { get; set; }

        public int RawSseEventsRead { get; set; }

        public int DeliveredSseEvents { get; set; }

        public int IgnoredHeartbeats { get; set; }

        public int IgnoredMissingDirectory { get; set; }

        public int IgnoredMissingSessionId { get; set; }

        public int IgnoredUnsupportedEventCount { get; set; }

        public int DirectoryMismatchCount { get; set; }

        public int NoSubscriberDropCount { get; set; }

        public int ParseOrEnvelopeErrorCount { get; set; }

        public int DiagnosticOnlySyncEventCount { get; set; }

        public int ReconnectCount { get; set; }

        public int FailClosedCount { get; set; }

        public int SessionIdFromUpperFieldCount { get; set; }

        public int SessionIdFromLowerFieldCount { get; set; }

        public int SessionIdMatchCount { get; set; }

        public int SessionIdMismatchCount { get; set; }

        public int ActiveSubscriptionMatchCount { get; set; }

        public int ActiveSubscriptionMismatchCount { get; set; }

        public bool DirectoryHeaderPresentEvidence { get; set; }

        public bool DirectoryHeaderMatchedEvidence { get; set; }

        public bool DirectoryHeaderMismatchedEvidence { get; set; }

        public double MaxGlobalHubDispatchDurationMs { get; set; }

        public int MaxGlobalHubSubscriberCount { get; set; }

        public int StreamingDeltaNotifyEmittedCount { get; set; }

        public int StreamingDeltaNotifySuppressedCount { get; set; }

        public int StreamingDeltaActiveRefreshOverlapCount { get; set; }

        public int StreamingDeltaLengthTotal { get; set; }

        public int StreamingDeltaLengthMin { get; set; }

        public int StreamingDeltaLengthMax { get; set; }

        public double StreamingDeltaReceiveToApplyTotalMs { get; set; }

        public int StreamingDeltaReceiveToApplyCount { get; set; }

        public double StreamingDeltaReceiveToApplyMaxMs { get; set; }

        public double StreamingDeltaStateLockWaitTotalMs { get; set; }

        public int StreamingDeltaStateLockWaitCount { get; set; }

        public double StreamingDeltaStateLockWaitMaxMs { get; set; }

        public double StreamingDeltaStateLockDurationTotalMs { get; set; }

        public int StreamingDeltaStateLockDurationCount { get; set; }

        public double StreamingDeltaStateLockDurationMaxMs { get; set; }

        public double StreamingDeltaApplyToNotifyTotalMs { get; set; }

        public int StreamingDeltaApplyToNotifyCount { get; set; }

        public double StreamingDeltaApplyToNotifyMaxMs { get; set; }

        public double StreamingDeltaInterAppliedGapTotalMs { get; set; }

        public int StreamingDeltaInterAppliedGapCount { get; set; }

        public double StreamingDeltaInterAppliedGapMaxMs { get; set; }

        public DateTimeOffset? PreviousAppliedStreamingDeltaAtUtc { get; set; }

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

        public OpenCodeRuntimeDiagnosticTraceWindow ToSnapshot(
            int droppedWindowCount,
            OpenCodeRuntimeDiagnosticSidecarProvenance sidecarProvenance)
        {
            var protocolProbe = BuildProtocolProbe(ProtocolProbeSnapshot);
            var upstreamChain = BuildUpstreamChain(CorrelationLabel);
            var routeCorrelation = BuildRouteCorrelation(protocolProbe, upstreamChain, CorrelationLabel);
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
                BuildStreamingDeltaSummary(),
                BuildRefreshInterferenceSummary(),
                new OpenCodeRuntimeDiagnosticSseReceiveSummary(
                    SseRouteMode,
                    SseEventsReceived > 0 ? "connected" : "unknown",
                    CompletedAtUtc is null,
                    DirectoryHeaderPresentEvidence,
                    GetAggregateDirectoryHeaderMatched(),
                    RawSseEventsRead,
                    ParsedSseEvents,
                    DeliveredSseEvents,
                    IgnoredHeartbeats,
                    IgnoredMissingDirectory,
                    IgnoredMissingSessionId,
                    IgnoredUnsupportedEventCount,
                    DirectoryMismatchCount,
                    NoSubscriberDropCount,
                    ParseOrEnvelopeErrorCount,
                    DiagnosticOnlySyncEventCount,
                    ReconnectCount,
                    FailClosedCount,
                    SessionIdFromUpperFieldCount,
                    SessionIdFromLowerFieldCount,
                    SessionIdMatchCount,
                    SessionIdMismatchCount,
                    ActiveSubscriptionMatchCount,
                    ActiveSubscriptionMismatchCount,
                    FirstSseEventAtUtc is null ? null : (FirstSseEventAtUtc.Value - StartedAtUtc).TotalMilliseconds,
                    MaxGlobalHubDispatchDurationMs == 0 ? null : MaxGlobalHubDispatchDurationMs,
                    MaxGlobalHubSubscriberCount,
                    ReceiveEventTypeCounts
                        .OrderByDescending(static pair => pair.Value)
                        .ThenBy(static pair => pair.Key.EventType, StringComparer.Ordinal)
                        .ThenBy(static pair => pair.Key.Action, StringComparer.Ordinal)
                        .Take(MaxDiagnosticEventTypeSummaries)
                        .Select(static pair => new OpenCodeRuntimeDiagnosticEventTypeCount(pair.Key.EventType, pair.Key.Action, pair.Value))
                        .ToArray()),
                sidecarProvenance,
                upstreamChain,
                protocolProbe,
                routeCorrelation,
                BuildEventLossTree(sidecarProvenance, protocolProbe, upstreamChain, routeCorrelation),
                RefreshSummaries.ToArray(),
                Events.ToArray());
        }

        public void RecordStreamingDeltaTiming(OpenCodeRuntimeDiagnosticTraceEvent traceEvent, int deltaLength)
        {
            if (deltaLength > 0)
            {
                StreamingDeltaLengthTotal += deltaLength;
                StreamingDeltaLengthMin = StreamingDeltaLengthMin == 0 ? deltaLength : Math.Min(StreamingDeltaLengthMin, deltaLength);
                StreamingDeltaLengthMax = Math.Max(StreamingDeltaLengthMax, deltaLength);
            }

            if (traceEvent.ActiveRefreshOverlap == true)
            {
                StreamingDeltaActiveRefreshOverlapCount++;
            }

            if (traceEvent.ApplyToNotifyMs is null)
            {
                StreamingDeltaNotifySuppressedCount++;
            }
            else
            {
                StreamingDeltaNotifyEmittedCount++;
                (StreamingDeltaApplyToNotifyTotalMs, StreamingDeltaApplyToNotifyCount, StreamingDeltaApplyToNotifyMaxMs) = AddTiming(
                    traceEvent.ApplyToNotifyMs.Value,
                    StreamingDeltaApplyToNotifyTotalMs,
                    StreamingDeltaApplyToNotifyCount,
                    StreamingDeltaApplyToNotifyMaxMs);
            }

            if (traceEvent.ReceiveToApplyMs is { } receiveToApplyMs)
            {
                (StreamingDeltaReceiveToApplyTotalMs, StreamingDeltaReceiveToApplyCount, StreamingDeltaReceiveToApplyMaxMs) = AddTiming(
                    receiveToApplyMs,
                    StreamingDeltaReceiveToApplyTotalMs,
                    StreamingDeltaReceiveToApplyCount,
                    StreamingDeltaReceiveToApplyMaxMs);
            }

            if (traceEvent.StateLockWaitMs is { } stateLockWaitMs)
            {
                (StreamingDeltaStateLockWaitTotalMs, StreamingDeltaStateLockWaitCount, StreamingDeltaStateLockWaitMaxMs) = AddTiming(
                    stateLockWaitMs,
                    StreamingDeltaStateLockWaitTotalMs,
                    StreamingDeltaStateLockWaitCount,
                    StreamingDeltaStateLockWaitMaxMs);
            }

            if (traceEvent.StateLockDurationMs is { } stateLockDurationMs)
            {
                (StreamingDeltaStateLockDurationTotalMs, StreamingDeltaStateLockDurationCount, StreamingDeltaStateLockDurationMaxMs) = AddTiming(
                    stateLockDurationMs,
                    StreamingDeltaStateLockDurationTotalMs,
                    StreamingDeltaStateLockDurationCount,
                    StreamingDeltaStateLockDurationMaxMs);
            }

            if (PreviousAppliedStreamingDeltaAtUtc is { } previous)
            {
                var gapMs = Math.Max(0, (traceEvent.TimestampUtc - previous).TotalMilliseconds);
                StreamingDeltaInterAppliedGapTotalMs += gapMs;
                StreamingDeltaInterAppliedGapCount++;
                StreamingDeltaInterAppliedGapMaxMs = Math.Max(StreamingDeltaInterAppliedGapMaxMs, gapMs);
            }

            PreviousAppliedStreamingDeltaAtUtc = traceEvent.TimestampUtc;
        }

        public void RecordRejectedStreamingDeltaTiming(OpenCodeRuntimeDiagnosticTraceEvent traceEvent)
        {
            if (traceEvent.ActiveRefreshOverlap == true)
            {
                StreamingDeltaActiveRefreshOverlapCount++;
            }

            if (traceEvent.ReceiveToApplyMs is { } receiveToApplyMs)
            {
                (StreamingDeltaReceiveToApplyTotalMs, StreamingDeltaReceiveToApplyCount, StreamingDeltaReceiveToApplyMaxMs) = AddTiming(
                    receiveToApplyMs,
                    StreamingDeltaReceiveToApplyTotalMs,
                    StreamingDeltaReceiveToApplyCount,
                    StreamingDeltaReceiveToApplyMaxMs);
            }

            if (traceEvent.StateLockWaitMs is { } stateLockWaitMs)
            {
                (StreamingDeltaStateLockWaitTotalMs, StreamingDeltaStateLockWaitCount, StreamingDeltaStateLockWaitMaxMs) = AddTiming(
                    stateLockWaitMs,
                    StreamingDeltaStateLockWaitTotalMs,
                    StreamingDeltaStateLockWaitCount,
                    StreamingDeltaStateLockWaitMaxMs);
            }

            if (traceEvent.StateLockDurationMs is { } stateLockDurationMs)
            {
                (StreamingDeltaStateLockDurationTotalMs, StreamingDeltaStateLockDurationCount, StreamingDeltaStateLockDurationMaxMs) = AddTiming(
                    stateLockDurationMs,
                    StreamingDeltaStateLockDurationTotalMs,
                    StreamingDeltaStateLockDurationCount,
                    StreamingDeltaStateLockDurationMaxMs);
            }
        }

        private OpenCodeRuntimeDiagnosticStreamingDeltaSummary BuildStreamingDeltaSummary()
        {
            return new OpenCodeRuntimeDiagnosticStreamingDeltaSummary(
                StreamingDeltasApplied,
                StreamingDeltasRejected,
                StreamingDeltaNotifyEmittedCount,
                StreamingDeltaNotifySuppressedCount,
                StreamingDeltaActiveRefreshOverlapCount,
                StreamingDeltaLengthTotal,
                StreamingDeltaLengthMin,
                StreamingDeltaLengthMax,
                StreamingDeltasApplied == 0 ? null : (double)StreamingDeltaLengthTotal / StreamingDeltasApplied,
                AverageOrNull(StreamingDeltaReceiveToApplyTotalMs, StreamingDeltaReceiveToApplyCount, max: true, maxValue: StreamingDeltaReceiveToApplyMaxMs),
                AverageOrNull(StreamingDeltaReceiveToApplyTotalMs, StreamingDeltaReceiveToApplyCount),
                AverageOrNull(StreamingDeltaStateLockWaitTotalMs, StreamingDeltaStateLockWaitCount, max: true, maxValue: StreamingDeltaStateLockWaitMaxMs),
                AverageOrNull(StreamingDeltaStateLockWaitTotalMs, StreamingDeltaStateLockWaitCount),
                AverageOrNull(StreamingDeltaStateLockDurationTotalMs, StreamingDeltaStateLockDurationCount, max: true, maxValue: StreamingDeltaStateLockDurationMaxMs),
                AverageOrNull(StreamingDeltaStateLockDurationTotalMs, StreamingDeltaStateLockDurationCount),
                AverageOrNull(StreamingDeltaApplyToNotifyTotalMs, StreamingDeltaApplyToNotifyCount, max: true, maxValue: StreamingDeltaApplyToNotifyMaxMs),
                AverageOrNull(StreamingDeltaApplyToNotifyTotalMs, StreamingDeltaApplyToNotifyCount),
                AverageOrNull(StreamingDeltaInterAppliedGapTotalMs, StreamingDeltaInterAppliedGapCount, max: true, maxValue: StreamingDeltaInterAppliedGapMaxMs),
                AverageOrNull(StreamingDeltaInterAppliedGapTotalMs, StreamingDeltaInterAppliedGapCount));
        }

        private OpenCodeRuntimeDiagnosticRefreshInterferenceSummary BuildRefreshInterferenceSummary()
        {
            var refreshes = RefreshSummaries.ToArray();
            return new OpenCodeRuntimeDiagnosticRefreshInterferenceSummary(
                refreshes.Length,
                refreshes.Count(static summary => summary.RefreshCompletedLiveRevision != summary.RefreshStartedLiveRevision),
                refreshes.Count(static summary => summary.PendingLiveMessageCountBeforeMerge > 0 || summary.PendingLivePartCountBeforeMerge > 0),
                refreshes.Count(static summary => summary.PendingLiveMessageCountAfterMerge > 0 || summary.PendingLivePartCountAfterMerge > 0),
                refreshes.Count(static summary => summary.MergeOutcome == "live-text-preserved"),
                refreshes.Count(static summary => summary.MergeOutcome == "pending-live-caught-up"),
                refreshes.Count(static summary => summary.MergeOutcome == "snapshot-replaced-live"),
                refreshes.Select(static summary => summary.PendingLiveMessageCountBeforeMerge).DefaultIfEmpty().Max(),
                refreshes.Select(static summary => summary.PendingLivePartCountBeforeMerge).DefaultIfEmpty().Max(),
                refreshes.Select(static summary => Math.Max(0, summary.RefreshCompletedLiveRevision - summary.RefreshStartedLiveRevision)).DefaultIfEmpty().Max());
        }

        private static (double Total, int Count, double Max) AddTiming(double value, double total, int count, double max)
        {
            value = Math.Max(0, value);
            return (total + value, count + 1, Math.Max(max, value));
        }

        private static double? AverageOrNull(double total, int count, bool max = false, double maxValue = 0)
        {
            if (count == 0)
            {
                return null;
            }

            return max ? maxValue : total / count;
        }

        private OpenCodeRuntimeDiagnosticUpstreamChain BuildUpstreamChain(string? correlationLabel)
        {
            var stageSummaries = UpstreamStageSummaries.Count > 0
                ? UpstreamStageSummaries
                    .OrderByDescending(static summary => summary.Count)
                    .ThenBy(static summary => summary.Stage, StringComparer.Ordinal)
                    .ThenBy(static summary => summary.Action, StringComparer.Ordinal)
                    .ThenBy(static summary => summary.EventType, StringComparer.Ordinal)
                    .Take(MaxDiagnosticUpstreamStageSummaries)
                    .ToArray()
                : BuildStageSummariesFromRetainedEvents();
            var correlationMatched = !string.IsNullOrWhiteSpace(correlationLabel)
                                     && (stageSummaries.Any(static entry => entry.CorrelationMatched)
                                         || UpstreamEvents.Any(static entry => entry.CorrelationMatched == true));
            return new OpenCodeRuntimeDiagnosticUpstreamChain(
                UpstreamSchemaMarker,
                UpstreamEnabled,
                UpstreamEvents.Count,
                UpstreamDroppedEventCount,
                UpstreamOverflow,
                correlationMatched,
                stageSummaries,
                UpstreamEvents.ToArray(),
                UpstreamDroppedStageSummaryCount,
                UpstreamStageSummaryOverflow);
        }

        private OpenCodeRuntimeDiagnosticUpstreamStageSummary[] BuildStageSummariesFromRetainedEvents()
        {
            return UpstreamEvents
                .GroupBy(static entry => (
                    entry.Stage,
                    Action: entry.Action ?? "unknown",
                    EventType: entry.EventType ?? "unknown",
                    Shape: entry.Shape ?? "unknown",
                    RouteMode: entry.RouteMode ?? "unknown",
                    CorrelationMatched: entry.CorrelationMatched == true))
                .OrderByDescending(static group => group.Count())
                .ThenBy(static group => group.Key.Stage, StringComparer.Ordinal)
                .Take(MaxDiagnosticUpstreamStageSummaries)
                .Select(static group => new OpenCodeRuntimeDiagnosticUpstreamStageSummary(
                    group.Key.Stage,
                    group.Key.Action,
                    group.Key.EventType,
                    group.Count(),
                    group.Key.CorrelationMatched,
                    group.Key.Shape,
                    group.Key.RouteMode,
                    group.Select(static entry => entry.RelativeMs).DefaultIfEmpty().Min(),
                    group.Select(static entry => entry.RelativeMs).DefaultIfEmpty().Max(),
                    group.Select(static entry => entry.RelativeMs).DefaultIfEmpty().Min(),
                    group.Select(static entry => entry.RelativeMs).DefaultIfEmpty().Max(),
                    group.Where(static entry => entry.Count is not null).Select(static entry => entry.Count!.Value).DefaultIfEmpty().Min(),
                    group.Where(static entry => entry.Count is not null).Select(static entry => entry.Count!.Value).DefaultIfEmpty().Max(),
                    group.Where(static entry => entry.Length is not null).Select(static entry => entry.Length!.Value).DefaultIfEmpty().Min(),
                    group.Where(static entry => entry.Length is not null).Select(static entry => entry.Length!.Value).DefaultIfEmpty().Max(),
                    group.Sum(static entry => entry.Length.GetValueOrDefault())))
                .ToArray();
        }

        private static OpenCodeRuntimeDiagnosticProtocolProbe BuildProtocolProbe(OpenCodeStreamingProtocolProbeSnapshot? snapshot)
        {
            if (snapshot is null)
            {
                return new OpenCodeRuntimeDiagnosticProtocolProbe(
                    Enabled: false,
                    StartedBeforePromptPost: false,
                    "not-started",
                    DroppedEventCount: 0,
                    Routes: Array.Empty<OpenCodeRuntimeDiagnosticProtocolProbeRoute>(),
                    DroppedRequiredEvidenceCount: 0);
            }

            var routes = snapshot.Routes.Select(static route => new OpenCodeRuntimeDiagnosticProtocolProbeRoute(
                route.RouteMode,
                route.ConnectState,
                route.ReadyBeforePromptPost,
                route.RawEventsRead,
                route.ParsedEvents,
                route.MessagePartDeltaCount,
                route.MessagePartUpdatedCount,
                route.MessageUpdatedCount,
                route.SessionStatusCount,
                route.SessionErrorCount,
                route.HeartbeatCount,
                route.MalformedCount,
                route.DroppedEventCount,
                route.FirstEventAfterConnectMs,
                route.FirstUsefulEventAfterPromptStartMs,
                route.EndState,
                route.EventShapeCategory,
                route.UsefulEventCount,
                route.LastUsefulEventAfterPromptStartMs,
                route.MaxUsefulInterEventGapMs,
                route.AverageUsefulInterEventGapMs,
                route.UsefulGapOver250MsCount,
                route.UsefulGapOver500MsCount,
                route.UsefulGapOver1000MsCount,
                route.UsefulGapOver1500MsCount,
                route.BurstCount,
                route.MaxUsefulEventsPerBurst,
                route.DeltaLengthMin,
                route.DeltaLengthMax,
                route.DeltaLengthTotal)).ToArray();
            return new OpenCodeRuntimeDiagnosticProtocolProbe(
                Enabled: true,
                snapshot.AllRoutesReadyBeforePromptPost,
                snapshot.SubscriptionRaceSuspected ? "insufficient/subscription-race" : "ready",
                snapshot.DroppedEventCount,
                routes,
                snapshot.DroppedRequiredEvidenceCount);
        }

        private static OpenCodeRuntimeDiagnosticRouteCorrelation BuildRouteCorrelation(
            OpenCodeRuntimeDiagnosticProtocolProbe protocolProbe,
            OpenCodeRuntimeDiagnosticUpstreamChain upstreamChain,
            string? correlationLabel)
        {
            var globalUseful = protocolProbe.Routes.Any(static route => route.RouteMode == "managed-global-event" && HasUsefulRouteEvents(route));
            var filteredUseful = protocolProbe.Routes.Any(static route => route.RouteMode == "instance-event-filtered" && HasUsefulRouteEvents(route));
            var unfilteredUseful = protocolProbe.Routes.Any(static route => route.RouteMode == "instance-event-unfiltered" && HasUsefulRouteEvents(route));
            return new OpenCodeRuntimeDiagnosticRouteCorrelation(
                PromptCorrelationLabelSent: !string.IsNullOrWhiteSpace(correlationLabel),
                SidecarCorrelationObserved: upstreamChain.CorrelationMatched || upstreamChain.Events.Any(static entry => entry.CorrelationMatched is not null),
                UpstreamRouteCorrelationMatched: upstreamChain.CorrelationMatched,
                GlobalEventObservedUsefulMessageEvent: globalUseful,
                FilteredEventObservedUsefulMessageEvent: filteredUseful,
                UnfilteredEventObservedUsefulMessageEvent: unfilteredUseful,
                RouteProbeReadyBeforePromptPost: protocolProbe.Enabled && protocolProbe.StartedBeforePromptPost,
                SubscriptionRaceSuspected: protocolProbe.Readiness == "insufficient/subscription-race");
        }

        private OpenCodeRuntimeDiagnosticEventLossTree BuildEventLossTree(
            OpenCodeRuntimeDiagnosticSidecarProvenance sidecarProvenance,
            OpenCodeRuntimeDiagnosticProtocolProbe protocolProbe,
            OpenCodeRuntimeDiagnosticUpstreamChain upstreamChain,
            OpenCodeRuntimeDiagnosticRouteCorrelation routeCorrelation)
        {
            if (sidecarProvenance.DiagnosticEnabled && (!sidecarProvenance.StampSourceMatched || !sidecarProvenance.ExecutableHashMatched || sidecarProvenance.ExpectedForkSourceCommit != OpenCodeRuntimeSidecarResolver.ExpectedForkSourceCommit))
            {
                return new OpenCodeRuntimeDiagnosticEventLossTree("blocked/instrumented-artifact-not-proven", "sidecar.provenance", "blocked", true, "sidecar provenance does not prove the expected instrumented artifact");
            }

            if (DroppedRefreshSummaryCount > 0 || protocolProbe.DroppedRequiredEvidenceCount > 0)
            {
                return new OpenCodeRuntimeDiagnosticEventLossTree("insufficient/retention-overflow", "retention", "insufficient", true, "bounded diagnostics dropped required evidence");
            }

            if (UpstreamStageSummaryOverflow || (UpstreamStageSummaries.Count == 0 && UpstreamDroppedEventCount > 0))
            {
                return new OpenCodeRuntimeDiagnosticEventLossTree("insufficient/retention-overflow", "retention", "insufficient", true, "bounded diagnostics dropped required evidence");
            }

            if (protocolProbe.Readiness == "insufficient/subscription-race")
            {
                return new OpenCodeRuntimeDiagnosticEventLossTree("insufficient/subscription-race", "protocol-probe.readiness", "insufficient", true, "one or more protocol probes were not ready before prompt POST");
            }

            if (sidecarProvenance.DiagnosticEnabled && !upstreamChain.Enabled)
            {
                return new OpenCodeRuntimeDiagnosticEventLossTree("blocked/upstream-diagnostics-disabled", "upstream.debug-route", "blocked", true, "sidecar diagnostics route did not report enabled state");
            }

            if (sidecarProvenance.DiagnosticEnabled && !upstreamChain.CorrelationMatched)
            {
                return new OpenCodeRuntimeDiagnosticEventLossTree("insufficient/correlation-missing", "upstream.correlation", "insufficient", true, "prompt correlation label was not observed in upstream diagnostics");
            }

            var firstMissing = GetFirstMissingEventHop(routeCorrelation);
            if (firstMissing is not null)
            {
                return firstMissing;
            }

            return new OpenCodeRuntimeDiagnosticEventLossTree("no-loss-detected", "none", "classified", false, "retained diagnostics observed the adjacent event path through transcript projection");
        }

        private OpenCodeRuntimeDiagnosticEventLossTree? GetFirstMissingEventHop(OpenCodeRuntimeDiagnosticRouteCorrelation routeCorrelation)
        {
            var hops = new[]
            {
                new EventHop("provider.stream", HasCorrelatedProviderDeltaEvidence(), "provider-boundary-missing", "provider stream did not emit correlated delta evidence"),
                new EventHop("processor.delta", HasCorrelatedProcessorDeltaEvidence(), "processor-delta-missing", "processor did not observe correlated provider delta evidence"),
                new EventHop("session.updatePartDelta", HasCorrelatedUpdatePartDeltaSuccess(), "session-updatePartDelta-missing", "session updatePartDelta did not return correlated processor delta evidence"),
                new EventHop("bus.publish", HasCorrelatedBusPublishSuccess(), "bus-publish-missing", "Bus.publish did not publish correlated transcript delta evidence"),
                new EventHop("global.bus", HasCorrelatedGlobalBusSuccess(), "global-bus-emit-missing", "GlobalBus did not emit correlated transcript delta evidence"),
                new EventHop("route.event.write", HasCorrelatedUsefulRouteWrite() || routeCorrelation.FilteredEventObservedUsefulMessageEvent || routeCorrelation.UnfilteredEventObservedUsefulMessageEvent || routeCorrelation.GlobalEventObservedUsefulMessageEvent, "route-write-missing", "no event route wrote a useful transcript message event"),
                new EventHop("runtime.receive", HasRuntimeReceivedUsefulTranscriptMessageEvent(), "runtime-receive-missing", "C# runtime did not receive a useful transcript message event"),
                new EventHop("runtime.apply", StreamingDeltasApplied > 0 || AppliedDeltaVisibleGrowth || AppliedSnapshotSseVisibleGrowth, "runtime-apply-missing", "C# runtime received useful transcript event evidence but did not apply visible growth"),
                new EventHop("control.projection", AssistantAnswerGrowthTotal > 0 || PostMergeGrowth || LoadedSnapshotGrowth, "projection-growth-missing", "runtime applied or refreshed transcript evidence but retained projection did not show text growth"),
            };

            foreach (var hop in hops)
            {
                if (!hop.Present)
                {
                    return new OpenCodeRuntimeDiagnosticEventLossTree(hop.Classification, hop.Stage, "classified", false, hop.Reason);
                }
            }

            return null;
        }

        private bool HasCorrelatedProviderDeltaEvidence()
        {
            if (UpstreamStageSummaries.Any(static entry =>
                    IsCorrelatedUsefulUpstreamSummary(entry)
                    && entry.Stage == "provider.stream"
                    && entry.Action == "chunk"
                    && IsProviderDeltaEvent(entry.EventType)
                    && entry.MaxLength.GetValueOrDefault() > 0))
            {
                return true;
            }

            return UpstreamEvents.Any(static entry =>
                IsCorrelatedUsefulUpstreamEntry(entry)
                && entry.Stage == "provider.stream"
                && entry.Action == "chunk"
                && IsProviderDeltaEvent(entry.EventType)
                && entry.Length.GetValueOrDefault() > 0);
        }

        private bool HasCorrelatedProcessorDeltaEvidence()
        {
            if (UpstreamStageSummaries.Any(static entry =>
                    IsCorrelatedUsefulUpstreamSummary(entry)
                    && entry.Stage == "processor.delta"
                    && entry.Action is "observed" or "updated"
                    && IsProviderDeltaEvent(entry.EventType)
                    && entry.MaxLength.GetValueOrDefault() > 0))
            {
                return true;
            }

            return UpstreamEvents.Any(static entry =>
                IsCorrelatedUsefulUpstreamEntry(entry)
                && entry.Stage == "processor.delta"
                && entry.Action is "observed" or "updated"
                && IsProviderDeltaEvent(entry.EventType)
                && entry.Length.GetValueOrDefault() > 0);
        }

        private bool HasCorrelatedUpdatePartDeltaSuccess()
        {
            if (UpstreamStageSummaries.Any(static entry =>
                    IsCorrelatedUsefulUpstreamSummary(entry)
                    && entry.Stage == "session.updatePartDelta"
                    && entry.Action is "returned" or "success"
                    && entry.EventType == "message.part.delta"))
            {
                return true;
            }

            return UpstreamEvents.Any(static entry =>
                IsCorrelatedUsefulUpstreamEntry(entry)
                && entry.Stage == "session.updatePartDelta"
                && entry.Action is "returned" or "success"
                && entry.EventType == "message.part.delta");
        }

        private bool HasCorrelatedBusPublishSuccess()
        {
            if (UpstreamStageSummaries.Any(static entry =>
                    IsCorrelatedUsefulUpstreamSummary(entry)
                    && entry.Stage == "bus.publish"
                    && entry.Action is "published" or "success"
                    && entry.EventType == "message.part.delta"))
            {
                return true;
            }

            return UpstreamEvents.Any(static entry =>
                IsCorrelatedUsefulUpstreamEntry(entry)
                && entry.Stage == "bus.publish"
                && entry.Action is "published" or "success"
                && entry.EventType == "message.part.delta");
        }

        private bool HasCorrelatedGlobalBusSuccess()
        {
            if (UpstreamStageSummaries.Any(static entry =>
                    IsCorrelatedUsefulUpstreamSummary(entry)
                    && entry.EventType == "message.part.delta"
                    && ((entry.Stage == "bus.global" && entry.Action is "emit-returned" or "success")
                        || (entry.Stage == "global.bus" && entry.Action == "emit"))))
            {
                return true;
            }

            return UpstreamEvents.Any(static entry =>
                IsCorrelatedUsefulUpstreamEntry(entry)
                && entry.EventType == "message.part.delta"
                && ((entry.Stage == "bus.global" && entry.Action is "emit-returned" or "success")
                    || (entry.Stage == "global.bus" && entry.Action == "emit")));
        }

        private bool HasCorrelatedUsefulRouteWrite()
        {
            if (UpstreamStageSummaries.Any(static entry =>
                    IsCorrelatedUsefulUpstreamSummary(entry)
                    && entry.Stage is "route.event" or "route.global"
                    && entry.Action is "queue" or "write"
                    && IsUsefulTranscriptMessageEvent(entry.EventType)))
            {
                return true;
            }

            return UpstreamEvents.Any(static entry =>
                IsCorrelatedUsefulUpstreamEntry(entry)
                && entry.Stage is "route.event" or "route.global"
                && entry.Action is "queue" or "write"
                && IsUsefulTranscriptMessageEvent(entry.EventType));
        }

        private static bool IsCorrelatedUsefulUpstreamEntry(OpenCodeRuntimeDiagnosticUpstreamEvent entry)
        {
            return entry.CorrelationMatched == true && entry.Match != false;
        }

        private static bool IsCorrelatedUsefulUpstreamSummary(OpenCodeRuntimeDiagnosticUpstreamStageSummary entry)
        {
            return entry.CorrelationMatched && entry.Count > 0;
        }

        private static bool IsProviderDeltaEvent(string? eventType)
        {
            return eventType is "text-delta" or "reasoning-delta";
        }

        private bool HasRuntimeReceivedUsefulTranscriptMessageEvent()
        {
            return RuntimeReceivedUsefulTranscriptMessageEvent;
        }

        private static bool HasUsefulRouteEvents(OpenCodeRuntimeDiagnosticProtocolProbeRoute route)
        {
            return route.MessagePartDeltaCount > 0
                   || route.MessagePartUpdatedCount > 0
                   || route.MessageUpdatedCount > 0;
        }

        private readonly record struct EventHop(string Stage, bool Present, string Classification, string Reason);

        private string ClassifyOutputSource()
        {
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

        private bool? GetAggregateDirectoryHeaderMatched()
        {
            if (!DirectoryHeaderPresentEvidence)
            {
                return null;
            }

            if (DirectoryHeaderMismatchedEvidence)
            {
                return false;
            }

            return DirectoryHeaderMatchedEvidence ? true : null;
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
            return Events.Count(static entry => entry.Phase == "global-hub" && entry.ReceiveState is "directory-mismatch" or "session-id-directory-mismatch-tolerated");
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
            if (HasNoSubscriptionReceiveEvent)
            {
                return "no-subscription";
            }

            if (HasSessionMismatchReceiveEvent)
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

            if (StreamingDeltasApplied > 0)
            {
                return "applied-no-visible-growth";
            }

            if (HasHubFilteredReceiveEvent)
            {
                return "hub-filtered";
            }

            if (HasUnsupportedReceiveEvent)
            {
                return "raw-events-no-delta";
            }

            if (HasReceivePathEvent && !HasDeltaCapableReceiveEvent)
            {
                return ReceivePathNonServerEventCount == 0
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

            if (latest.Source == "watchdog"
                && latest.PreviousCompletionGapMs is { } previousGapMs
                && previousGapMs >= TranscriptRepairWatchdogDelay.TotalMilliseconds - 50
                && previousGapMs <= TranscriptRepairWatchdogMaxDelay.TotalMilliseconds + Math.Max(100, wall)
                && latest.MaxRouteDurationMs.GetValueOrDefault() < 100
                && latest.RefreshLockWaitMs < 50
                && latest.PreflightStateLockWaitMs < 50
                && latest.MergeStateLockWaitMs.GetValueOrDefault() < 50)
            {
                return "watchdog/idle-limited";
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
            return IsUsefulTranscriptMessageEvent(eventType);
        }

        private static bool IsUsefulTranscriptMessageEvent(string? eventType)
        {
            return IsUsefulDiagnosticTranscriptMessageEvent(eventType);
        }

        private static bool IsReceivePathPhase(string? phase)
        {
            return phase is "sse" or "global-sse" or "global-hub" or "stream-delta";
        }
    }
}
