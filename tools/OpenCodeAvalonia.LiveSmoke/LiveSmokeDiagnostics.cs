using OpenCodeAvalonia.Controls;
using OpenCodeAvalonia.Core;
using OpenCodeAvalonia.Runtime;

namespace OpenCodeAvalonia.LiveSmoke;

internal sealed class LiveSmokeDiagnosticTokenMap
{
    private readonly Dictionary<(string Kind, string Value), string> _tokens = [];
    private long _next;

    internal string? Get(string kind, string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var key = (kind, value.Trim());
        if (_tokens.TryGetValue(key, out var token))
        {
            return token;
        }

        token = $"{kind}:{++_next}";
        _tokens.Add(key, token);
        return token;
    }

    internal string Get(OpenCodeSessionBoundTaskKey key)
    {
        return Get("task", key.StableId)!;
    }
}

internal static class LiveSmokeDiagnostics
{
    internal static LiveSmokeFrameEvidence CreateFrameEvidence(
        int sequence,
        string phase,
        LiveSmokeRenderProof render,
        IOpenCodeSession session,
        OpenCodeControl control,
        LiveSmokeDiagnosticTokenMap tokens)
    {
        var activity = session is IOpenCodeChildTaskActivitySession activitySession
            ? activitySession.ChildTaskActivitySummaries
                .Select(pair => CreateActivityEvidence(pair.Key, pair.Value, tokens))
                .ToArray()
            : Array.Empty<LiveSmokeTaskActivityEvidence>();
        var boundTasks = control.SessionBoundTasks
            .Select(task => new LiveSmokeBoundTaskEvidence(
                tokens.Get(task.TaskKey),
                tokens.Get("child-session", task.ChildSession.SessionId),
                task.Status,
                task.IsActive,
                task.ActivitySummary is null ? null : CreateActivityEvidence(task.TaskKey, task.ActivitySummary, tokens)))
            .ToArray();
        var lifecycleCount = session is IOpenCodeChildTaskLifecycleSession lifecycleSession
            ? lifecycleSession.ChildTaskLifecycles.Count
            : 0;

        return new LiveSmokeFrameEvidence(
            sequence,
            phase,
            render.CapturedAtUtc,
            render.ScreenshotFileName,
            render.ControlWidth,
            render.ControlHeight,
            render.PixelWidth,
            render.PixelHeight,
            render.CompletedGenericTaskWithoutActivitySummary,
            render.WorkingRegionCount,
            render.CompactionRegionCount,
            render.ExpandedWorkingDetailCount,
            render.ExpandedCompactionDetailCount,
            render.CompactionWorkingRegionCount,
            render.CompactionToolRegionCount,
            render.ExpandedCompactionWorkingDetailCount,
            render.ExpandedCompactionToolDetailCount,
            session.State,
            session.IsBusy,
            render.LastPublishedSessionState,
            render.LastPublishedSessionStatusText,
            render.PublishedSessionStateChangeCount,
            session.Messages.Count,
            session.ToolActivities.Count,
            session.Capabilities.ChildSessions.Count,
            lifecycleCount,
            activity,
            boundTasks,
            render.VisibleText);
    }

    internal static async Task<LiveSmokeDiagnosticEvidence> CaptureAsync(
        OpenCodeControl control,
        IOpenCodeSession session,
        LiveSmokeDiagnosticTokenMap tokens,
        DateTimeOffset submittedAtUtc,
        CancellationToken cancellationToken)
    {
        var snapshot = await control.ExportDiagnosticSnapshotAsync(
            new OpenCodeDiagnosticCaptureOptions(
                IncludeText: false,
                IncludeToolInputs: false,
                HistoryLimit: 500,
                IncludePaths: false,
                IncludeRawPayload: false),
            cancellationToken);
        var events = snapshot.Runtime.Events
            .Where(entry => entry.TimestampUtc >= submittedAtUtc)
            .Select(entry => new LiveSmokeRuntimeEventEvidence(
                entry.Sequence,
                entry.TimestampUtc,
                entry.Kind,
                entry.EventType,
                entry.SessionMatched,
                entry.Action,
                tokens.Get("message", entry.MessageId),
                tokens.Get("part", entry.PartId),
                entry.ReceiveState,
                entry.RouteMode,
                entry.DirectoryMatched))
            .ToArray();
        var transitions = session is OpenCodeRuntimeSession runtimeSession
            ? runtimeSession.ExportTaskMetadataTransitions(500)
                .Where(entry => entry.TimestampUtc >= submittedAtUtc)
                .Select(entry => new LiveSmokeTaskMetadataTransitionEvidence(
                    entry.Sequence,
                    entry.TimestampUtc,
                    entry.Source,
                    entry.Action,
                    tokens.Get("message", entry.MessageId),
                    tokens.Get("part", entry.PartId),
                    tokens.Get("tool-call", entry.ToolCallId),
                    entry.Status,
                    entry.IsTaskTool,
                    entry.StateMetadataPresent,
                    entry.TopLevelMetadataPresent,
                    entry.AuthoritativeChildSessionPresent,
                    tokens.Get("child-session", entry.ChildSessionId),
                    tokens.Get("parent-session", entry.ParentSessionId),
                    entry.TerminalReason))
                .ToArray()
            : Array.Empty<LiveSmokeTaskMetadataTransitionEvidence>();

        return new LiveSmokeDiagnosticEvidence(
            DateTimeOffset.UtcNow,
            events,
            transitions,
            Array.Empty<OpenCodeRuntimeChildMessageDiagnostic>(),
            0,
            0,
            "Identifiers are run-scoped opaque tokens. Prompt/output text, tool inputs/outputs, paths, raw payloads, auth, and token-map values are not serialized.");
    }

    private static LiveSmokeTaskActivityEvidence CreateActivityEvidence(
        OpenCodeSessionBoundTaskKey taskKey,
        OpenCodeTaskActivitySummary summary,
        LiveSmokeDiagnosticTokenMap tokens)
    {
        return new LiveSmokeTaskActivityEvidence(
            tokens.Get(taskKey),
            summary.Kind,
            summary.Status,
            summary.ToolName,
            !string.IsNullOrWhiteSpace(summary.Title),
            summary.ToolCallCount,
            summary.RetryAttempt,
            summary.Duration?.TotalMilliseconds);
    }
}

internal sealed class LiveSmokeDiagnosticCollector(
    LiveSmokeDiagnosticTokenMap tokens,
    DateTimeOffset submittedAtUtc)
{
    private const int MaximumRuntimeEvents = 5000;
    private const int MaximumTaskMetadataTransitions = 1000;
    private readonly SortedDictionary<long, LiveSmokeRuntimeEventEvidence> _runtimeEvents = [];
    private readonly SortedDictionary<long, LiveSmokeTaskMetadataTransitionEvidence> _taskMetadataTransitions = [];
    private IReadOnlyList<OpenCodeRuntimeChildMessageDiagnostic> _childMessages = Array.Empty<OpenCodeRuntimeChildMessageDiagnostic>();
    private int _droppedRuntimeEvents;
    private int _droppedTaskMetadataTransitions;

    internal async Task CaptureAsync(
        OpenCodeControl control,
        IOpenCodeSession session,
        CancellationToken cancellationToken)
    {
        var capture = await LiveSmokeDiagnostics.CaptureAsync(
            control,
            session,
            tokens,
            submittedAtUtc,
            cancellationToken);
        foreach (var entry in capture.RuntimeEvents)
        {
            if (_runtimeEvents.ContainsKey(entry.Sequence))
            {
                continue;
            }

            if (_runtimeEvents.Count >= MaximumRuntimeEvents)
            {
                _droppedRuntimeEvents++;
                continue;
            }

            _runtimeEvents.Add(entry.Sequence, entry);
        }

        foreach (var entry in capture.TaskMetadataTransitions)
        {
            if (_taskMetadataTransitions.ContainsKey(entry.Sequence))
            {
                continue;
            }

            if (_taskMetadataTransitions.Count >= MaximumTaskMetadataTransitions)
            {
                _droppedTaskMetadataTransitions++;
                continue;
            }

            _taskMetadataTransitions.Add(entry.Sequence, entry);
        }
    }

    internal async Task CaptureChildMessagesAsync(
        IOpenCodeSession session,
        CancellationToken cancellationToken)
    {
        _childMessages = session is OpenCodeRuntimeSession runtimeSession
            ? await runtimeSession.ExportChildMessageDiagnosticsAsync(cancellationToken)
            : Array.Empty<OpenCodeRuntimeChildMessageDiagnostic>();
    }

    internal LiveSmokeDiagnosticEvidence ToEvidence()
    {
        return new LiveSmokeDiagnosticEvidence(
            DateTimeOffset.UtcNow,
            _runtimeEvents.Values.ToArray(),
            _taskMetadataTransitions.Values.ToArray(),
            _childMessages,
            _droppedRuntimeEvents,
            _droppedTaskMetadataTransitions,
            "Identifiers are run-scoped opaque tokens. Prompt/output text, tool inputs/outputs, paths, raw payloads, auth, and token-map values are not serialized.");
    }
}

internal sealed record LiveSmokeFrameEvidence(
    int Sequence,
    string Phase,
    DateTimeOffset CapturedAtUtc,
    string ScreenshotFileName,
    double ControlWidth,
    double ControlHeight,
    int PixelWidth,
    int PixelHeight,
    bool CompletedGenericTaskWithoutActivitySummary,
    int WorkingRegionCount,
    int CompactionRegionCount,
    int ExpandedWorkingDetailCount,
    int ExpandedCompactionDetailCount,
    int CompactionWorkingRegionCount,
    int CompactionToolRegionCount,
    int ExpandedCompactionWorkingDetailCount,
    int ExpandedCompactionToolDetailCount,
    OpenCodeSessionState State,
    bool IsBusy,
    OpenCodeSessionState? LastPublishedSessionState,
    string? LastPublishedSessionStatusText,
    int PublishedSessionStateChangeCount,
    int MessageCount,
    int ToolActivityCount,
    int CapabilityChildSessionCount,
    int ChildTaskLifecycleCount,
    IReadOnlyList<LiveSmokeTaskActivityEvidence> ActivitySummaries,
    IReadOnlyList<LiveSmokeBoundTaskEvidence> BoundTasks,
    IReadOnlyList<string> VisibleText);

internal sealed record LiveSmokeTaskActivityEvidence(
    string TaskToken,
    OpenCodeTaskActivitySummaryKind Kind,
    OpenCodeToolStatus Status,
    string ToolName,
    bool TitlePresent,
    int? ToolCallCount,
    int? RetryAttempt,
    double? DurationMs);

internal sealed record LiveSmokeBoundTaskEvidence(
    string TaskToken,
    string? ChildSessionToken,
    OpenCodeToolStatus Status,
    bool IsActive,
    LiveSmokeTaskActivityEvidence? ActivitySummary);

internal sealed record LiveSmokeDiagnosticEvidence(
    DateTimeOffset CapturedAtUtc,
    IReadOnlyList<LiveSmokeRuntimeEventEvidence> RuntimeEvents,
    IReadOnlyList<LiveSmokeTaskMetadataTransitionEvidence> TaskMetadataTransitions,
    IReadOnlyList<OpenCodeRuntimeChildMessageDiagnostic> ChildMessages,
    int DroppedRuntimeEventCount,
    int DroppedTaskMetadataTransitionCount,
    string Redaction);

internal sealed record LiveSmokeRuntimeEventEvidence(
    long Sequence,
    DateTimeOffset TimestampUtc,
    string Kind,
    string? EventType,
    bool? SessionMatched,
    string Action,
    string? MessageToken,
    string? PartToken,
    string? ReceiveState,
    string? RouteMode,
    bool? DirectoryMatched);

internal sealed record LiveSmokeTaskMetadataTransitionEvidence(
    long Sequence,
    DateTimeOffset TimestampUtc,
    string Source,
    string Action,
    string? MessageToken,
    string? PartToken,
    string? ToolCallToken,
    string? Status,
    bool IsTaskTool,
    bool StateMetadataPresent,
    bool TopLevelMetadataPresent,
    bool AuthoritativeChildSessionPresent,
    string? ChildSessionToken,
    string? ParentSessionToken,
    string TerminalReason);
