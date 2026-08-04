#if OPENCODE_AVALONIA_ZELLIJ_SAMPLEHOST_DIAGNOSTICS

using Avalonia.Threading;
using OpenCodeAvalonia.Core;
using System.Diagnostics;
using System.Globalization;
using System.Text;

namespace OpenCodeAvalonia.ZellijSampleHost;

internal sealed class ZellijSampleLiveDiagnosticsRecorder : IDisposable
{
    internal const int TargetReportBytes = 128 * 1024;
    internal const int HardReportBytes = 256 * 1024;
    private const int MaxCategoryLabels = 48;
    private static readonly TimeSpan HeartbeatInterval = TimeSpan.FromSeconds(1);
    private readonly object _sync = new();
    private readonly DateTimeOffset _startedUtc = DateTimeOffset.UtcNow;
    private readonly Stopwatch _uptime = Stopwatch.StartNew();
    private readonly Dictionary<string, long> _counters = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Dictionary<string, long>> _categoryCounters = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _tokens = new(StringComparer.Ordinal);
    private readonly Dictionary<string, int> _tokenCounters = new(StringComparer.Ordinal);
    private readonly ZellijSampleDiagnosticsRing<ZellijSampleDiagnosticsSlowEvent> _slowEvents = new(64);
    private readonly ZellijSampleDiagnosticsRing<double> _dispatcherDelayMilliseconds = new(600);
    private readonly DispatcherTimer _heartbeatTimer = new() { Interval = HeartbeatInterval };
    private DateTimeOffset _nextHeartbeatUtc;
    private long _dispatcherDelayOver16Ms;
    private long _dispatcherDelayOver50Ms;
    private long _dispatcherDelayOver100Ms;
    private long _dispatcherDelayOver500Ms;
    private double _dispatcherMaxDelayMs;
    private bool _disposed;

    public ZellijSampleLiveDiagnosticsRecorder()
    {
        _heartbeatTimer.Tick += OnHeartbeatTick;
    }

    public DateTimeOffset StartedUtc => _startedUtc;

    public TimeSpan Uptime => _uptime.Elapsed;

    public void StartDispatcherHeartbeat()
    {
        if (_disposed || _heartbeatTimer.IsEnabled)
        {
            return;
        }

        _nextHeartbeatUtc = DateTimeOffset.UtcNow + HeartbeatInterval;
        _heartbeatTimer.Start();
    }

    public void Dispose()
    {
        _disposed = true;
        _heartbeatTimer.Stop();
        _heartbeatTimer.Tick -= OnHeartbeatTick;
    }

    public void Increment(string counterName)
    {
        lock (_sync)
        {
            _counters[counterName] = _counters.GetValueOrDefault(counterName) + 1;
        }
    }

    public void Add(string counterName, long value)
    {
        lock (_sync)
        {
            _counters[counterName] = _counters.GetValueOrDefault(counterName) + value;
        }
    }

    public void ObserveMax(string counterName, double value)
    {
        var rounded = (long)Math.Ceiling(value);
        lock (_sync)
        {
            if (!_counters.TryGetValue(counterName, out var current) || rounded > current)
            {
                _counters[counterName] = rounded;
            }
        }
    }

    public void IncrementCategory(string group, string label)
    {
        label = NormalizeLabel(label);
        lock (_sync)
        {
            if (!_categoryCounters.TryGetValue(group, out var counts))
            {
                counts = new Dictionary<string, long>(StringComparer.Ordinal);
                _categoryCounters[group] = counts;
            }

            if (!counts.ContainsKey(label) && counts.Count >= MaxCategoryLabels)
            {
                label = "other";
            }

            counts[label] = counts.GetValueOrDefault(label) + 1;
        }
    }

    public void RecordDuration(string kind, string category, TimeSpan duration, int itemCount = 0, double slowThresholdMs = 50)
    {
        var elapsedMs = duration.TotalMilliseconds;
        Add($"{kind}.duration.total.ms", (long)Math.Round(elapsedMs));
        ObserveMax($"{kind}.duration.max.ms", elapsedMs);
        if (elapsedMs >= slowThresholdMs)
        {
            _slowEvents.Add(new ZellijSampleDiagnosticsSlowEvent(DateTimeOffset.UtcNow, NormalizeLabel(kind), NormalizeLabel(category), Math.Round(elapsedMs, 2), itemCount));
        }
    }

    public void RecordInputSourceCandidate(bool accepted, TimeSpan duration, int visiblePaneCount)
    {
        var elapsedMs = duration.TotalMilliseconds;
        var roundedMs = (long)Math.Round(elapsedMs);
        lock (_sync)
        {
            _counters["input.source-candidate.calls"] = _counters.GetValueOrDefault("input.source-candidate.calls") + 1;
            var outcomeCounter = accepted ? "input.source-candidate.accepted" : "input.source-candidate.rejected";
            _counters[outcomeCounter] = _counters.GetValueOrDefault(outcomeCounter) + 1;
            _counters["input.source-candidate.duration.total.ms"] = _counters.GetValueOrDefault("input.source-candidate.duration.total.ms") + roundedMs;
            var durationMaxCounter = "input.source-candidate.duration.max.ms";
            if (!_counters.TryGetValue(durationMaxCounter, out var currentMax) || roundedMs > currentMax)
            {
                _counters[durationMaxCounter] = roundedMs;
            }

            if (accepted)
            {
                _counters["input.source-candidate.visible-scan.total"] = _counters.GetValueOrDefault("input.source-candidate.visible-scan.total") + visiblePaneCount;
            }
        }

        if (elapsedMs >= 4)
        {
            _slowEvents.Add(new ZellijSampleDiagnosticsSlowEvent(DateTimeOffset.UtcNow, "input.source-candidate", accepted ? "accepted" : "rejected", Math.Round(elapsedMs, 2), accepted ? visiblePaneCount : 0));
        }
    }

    public string Tokenize(string kind, string? rawValue)
    {
        if (string.IsNullOrWhiteSpace(rawValue))
        {
            return "(none)";
        }

        kind = NormalizeLabel(kind);
        var key = kind + "\u001f" + rawValue;
        lock (_sync)
        {
            if (_tokens.TryGetValue(key, out var token))
            {
                return token;
            }

            var next = _tokenCounters.GetValueOrDefault(kind) + 1;
            _tokenCounters[kind] = next;
            token = FormattableString.Invariant($"{kind}:{next}");
            _tokens[key] = token;
            return token;
        }
    }

    public ZellijSampleDiagnosticsRecorderSnapshot CaptureRecorderSnapshot()
    {
        lock (_sync)
        {
            return new ZellijSampleDiagnosticsRecorderSnapshot(
                new Dictionary<string, long>(_counters, StringComparer.Ordinal),
                _categoryCounters.ToDictionary(
                    group => group.Key,
                    group => (IReadOnlyDictionary<string, long>)new Dictionary<string, long>(group.Value, StringComparer.Ordinal),
                    StringComparer.Ordinal),
                _slowEvents.Snapshot(),
                _slowEvents.DroppedCount,
                CaptureDispatcherSnapshotLocked());
        }
    }

    public static string CanonicalizeReason(string? reason)
    {
        if (string.IsNullOrWhiteSpace(reason))
        {
            return "unspecified";
        }

        var value = reason.Trim().ToLowerInvariant();
        if (value.Contains("all-active", StringComparison.Ordinal)) return "all-active";
        if (value.Contains("fixed-recent", StringComparison.Ordinal) || value.Contains("subagent", StringComparison.Ordinal)) return "subagent";
        if (value.Contains("prompt draft", StringComparison.Ordinal)) return "prompt-draft";
        if (value.Contains("prompt", StringComparison.Ordinal) || value.Contains("recorded user", StringComparison.Ordinal)) return "prompt";
        if (value.Contains("workspace", StringComparison.Ordinal)) return "workspace";
        if (value.Contains("pane", StringComparison.Ordinal)) return "pane";
        if (value.Contains("session", StringComparison.Ordinal)) return "session";
        if (value.Contains("model catalog", StringComparison.Ordinal) || value.Contains("catalog", StringComparison.Ordinal)) return "catalog";
        if (value.Contains("render", StringComparison.Ordinal) || value.Contains("layout", StringComparison.Ordinal)) return "render-layout";
        if (value.Contains("close", StringComparison.Ordinal) || value.Contains("shutdown", StringComparison.Ordinal)) return "shutdown";
        if (value.Contains("error", StringComparison.Ordinal) || value.Contains("failed", StringComparison.Ordinal)) return "failure";
        return "other";
    }

    public static string ClassifyException(Exception? exception)
    {
        return exception switch
        {
            null => "none",
            IOException => "io",
            UnauthorizedAccessException => "unauthorized",
            NotSupportedException => "not-supported",
            OperationCanceledException => "canceled",
            _ => "other",
        };
    }

    internal static string NormalizeLabel(string? label)
    {
        if (string.IsNullOrWhiteSpace(label))
        {
            return "unspecified";
        }

        Span<char> buffer = stackalloc char[Math.Min(label.Length, 64)];
        var written = 0;
        foreach (var ch in label.Trim().ToLowerInvariant())
        {
            if (written >= buffer.Length)
            {
                break;
            }

            if ((ch >= 'a' && ch <= 'z') || (ch >= '0' && ch <= '9'))
            {
                buffer[written++] = ch;
            }
            else if (ch is '-' or '_' or '.' or '/' or ' ')
            {
                buffer[written++] = '-';
            }
        }

        var normalized = new string(buffer[..written]).Trim('-');
        return string.IsNullOrWhiteSpace(normalized) ? "other" : normalized;
    }

    private void OnHeartbeatTick(object? sender, EventArgs e)
    {
        var now = DateTimeOffset.UtcNow;
        var expected = _nextHeartbeatUtc == default ? now : _nextHeartbeatUtc;
        var delayMs = Math.Max(0, (now - expected).TotalMilliseconds);
        _nextHeartbeatUtc = now + HeartbeatInterval;
        lock (_sync)
        {
            _dispatcherDelayMilliseconds.Add(Math.Round(delayMs, 2));
            _dispatcherMaxDelayMs = Math.Max(_dispatcherMaxDelayMs, delayMs);
            if (delayMs >= 16) _dispatcherDelayOver16Ms++;
            if (delayMs >= 50) _dispatcherDelayOver50Ms++;
            if (delayMs >= 100) _dispatcherDelayOver100Ms++;
            if (delayMs >= 500) _dispatcherDelayOver500Ms++;
        }
    }

    private ZellijSampleDiagnosticsDispatcherSnapshot CaptureDispatcherSnapshotLocked()
    {
        var samples = _dispatcherDelayMilliseconds.Snapshot();
        var sorted = samples.OrderBy(static sample => sample).ToArray();
        return new ZellijSampleDiagnosticsDispatcherSnapshot(
            samples.Count,
            Math.Round(_dispatcherMaxDelayMs, 2),
            Percentile(sorted, 0.50),
            Percentile(sorted, 0.95),
            Percentile(sorted, 0.99),
            _dispatcherDelayOver16Ms,
            _dispatcherDelayOver50Ms,
            _dispatcherDelayOver100Ms,
            _dispatcherDelayOver500Ms,
            _dispatcherDelayMilliseconds.DroppedCount);
    }

    private static double Percentile(IReadOnlyList<double> sorted, double percentile)
    {
        if (sorted.Count == 0)
        {
            return 0;
        }

        var index = (int)Math.Ceiling(percentile * sorted.Count) - 1;
        return Math.Round(sorted[Math.Clamp(index, 0, sorted.Count - 1)], 2);
    }
}

internal sealed class ZellijSampleDiagnosticsRing<T>
{
    private readonly object _sync = new();
    private readonly T[] _items;
    private int _next;
    private int _count;
    private long _totalAdded;
    private long _dropped;

    public ZellijSampleDiagnosticsRing(int capacity)
    {
        if (capacity <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(capacity));
        }

        _items = new T[capacity];
    }

    public int Capacity => _items.Length;

    public long TotalAdded
    {
        get { lock (_sync) return _totalAdded; }
    }

    public long DroppedCount
    {
        get { lock (_sync) return _dropped; }
    }

    public void Add(T item)
    {
        lock (_sync)
        {
            if (_count == _items.Length)
            {
                _dropped++;
            }
            else
            {
                _count++;
            }

            _items[_next] = item;
            _next = (_next + 1) % _items.Length;
            _totalAdded++;
        }
    }

    public IReadOnlyList<T> Snapshot()
    {
        lock (_sync)
        {
            var result = new T[_count];
            var start = _count == _items.Length ? _next : 0;
            for (var i = 0; i < _count; i++)
            {
                result[i] = _items[(start + i) % _items.Length];
            }

            return result;
        }
    }
}

internal sealed record ZellijSampleDiagnosticsRecorderSnapshot(
    IReadOnlyDictionary<string, long> Counters,
    IReadOnlyDictionary<string, IReadOnlyDictionary<string, long>> CategoryCounters,
    IReadOnlyList<ZellijSampleDiagnosticsSlowEvent> RecentSlowEvents,
    long SlowEventDroppedCount,
    ZellijSampleDiagnosticsDispatcherSnapshot Dispatcher);

internal sealed record ZellijSampleDiagnosticsSnapshot(
    string Schema,
    DateTimeOffset CaptureUtc,
    DateTimeOffset StartedUtc,
    TimeSpan Uptime,
    ZellijSampleDiagnosticsPaneInventory PaneInventory,
    ZellijSampleDiagnosticsAllActiveState AllActive,
    IReadOnlyList<ZellijSampleDiagnosticsSubagentSourceState> SubagentSources,
    ZellijSampleDiagnosticsLiveEventState LiveEvents,
    ZellijSampleDiagnosticsRecorderSnapshot Recorder,
    ZellijSampleDiagnosticsProcessSnapshot Process,
    IReadOnlyList<string> OmittedSections);

internal sealed record ZellijSampleDiagnosticsLiveEventState(
    int ControlObservationSources,
    long MaxLogicalByteCount,
    long MaxPhysicalLineByteCount,
    IReadOnlyList<string> EventTypes,
    IReadOnlyList<string> AcquisitionModes,
    IReadOnlyList<string> Outcomes,
    IReadOnlyList<string> TerminalClassifications);

internal sealed record ZellijSampleDiagnosticsPaneInventory(
    int TotalPanes,
    int ActiveTabPanes,
    int InactiveTabPanes,
    int VisiblePanes,
    int HiddenPanes,
    int MountedPanes,
    int UnmountedPanes,
    int StartedPanes,
    int StartedHiddenPanes,
    int StartedInactiveWorkspacePanes,
    int PendingOperationPanes,
    int StartupFailedPanes,
    IReadOnlyDictionary<string, int> SessionStates,
    IReadOnlyDictionary<string, int> OperationKinds);

internal sealed record ZellijSampleDiagnosticsAllActiveState(
    int TransientSlotCount,
    int OrphanTransientSlotCount,
    int StaleTransientSlotCount,
    int ActiveKeyCount,
    int TerminalKeyCount,
    int GraceTimerCount,
    int CloseIntentCount,
    int ExplicitCleanupIntentCount,
    IReadOnlyList<ZellijSampleDiagnosticsTokenCount> TransientSlotsBySource);

internal sealed record ZellijSampleDiagnosticsSubagentSourceState(
    string SourcePaneToken,
    string Mode,
    int ActivationRegistryCount,
    int LastKnownChildSessionCount,
    long SourceGeneration,
    int FixedRecentSlotCount,
    int AllActiveSlotCount,
    int MonitorChildCount);

internal sealed record ZellijSampleDiagnosticsTokenCount(string Token, int Count);

internal sealed record ZellijSampleDiagnosticsSlowEvent(DateTimeOffset Utc, string Kind, string Category, double DurationMs, int ItemCount);

internal sealed record ZellijSampleDiagnosticsDispatcherSnapshot(
    int SampleCount,
    double MaxDelayMs,
    double P50DelayMs,
    double P95DelayMs,
    double P99DelayMs,
    long DelayOver16Ms,
    long DelayOver50Ms,
    long DelayOver100Ms,
    long DelayOver500Ms,
    long DroppedSamples);

internal sealed record ZellijSampleDiagnosticsProcessSnapshot(
    long ManagedMemoryBytes,
    int Gen0Collections,
    int Gen1Collections,
    int Gen2Collections,
    int ThreadCount,
    TimeSpan ProcessUptime);

internal static class ZellijSampleDiagnosticsReportFormatter
{
    public static string Format(ZellijSampleDiagnosticsSnapshot snapshot, int hardCapBytes = ZellijSampleLiveDiagnosticsRecorder.HardReportBytes)
    {
        var builder = new StringBuilder(capacity: 16 * 1024);
        AppendLine(builder, "# OpenCodeAvalonia Zellij SampleHost Live Diagnostics");
        AppendLine(builder, string.Empty);
        AppendLine(builder, "## Metadata");
        AppendPair(builder, "schema", snapshot.Schema);
        AppendPair(builder, "captureUtc", snapshot.CaptureUtc.ToString("O", CultureInfo.InvariantCulture));
        AppendPair(builder, "uptimeSeconds", Math.Round(snapshot.Uptime.TotalSeconds, 1).ToString(CultureInfo.InvariantCulture));
        AppendPair(builder, "identifierMode", "process-local opaque tokens only; raw ids and paths omitted");
        AppendPair(builder, "historyLimits", "slowEvents=64 dispatcherSamples=600 categoryLabels=48");
        AppendPair(builder, "targetReportBytes", ZellijSampleLiveDiagnosticsRecorder.TargetReportBytes.ToString(CultureInfo.InvariantCulture));
        AppendPair(builder, "hardReportBytes", hardCapBytes.ToString(CultureInfo.InvariantCulture));
        AppendLine(builder, string.Empty);

        AppendPaneInventory(builder, snapshot.PaneInventory);
        AppendAllActive(builder, snapshot.AllActive);
        AppendSubagentSources(builder, snapshot.SubagentSources);
        AppendLiveEvents(builder, snapshot.LiveEvents);
        AppendCounters(builder, snapshot.Recorder);
        AppendDispatcher(builder, snapshot.Recorder.Dispatcher);
        AppendProcess(builder, snapshot.Process);
        AppendSlowEvents(builder, snapshot.Recorder.RecentSlowEvents, snapshot.Recorder.SlowEventDroppedCount);
        AppendOmissions(builder, snapshot.OmittedSections);
        AppendPrivacyFooter(builder);

        var report = builder.ToString();
        if (Encoding.UTF8.GetByteCount(report) <= hardCapBytes)
        {
            return report;
        }

        var marker = Environment.NewLine
            + "\n## Truncation\n- report truncated to hard cap; low-priority sections omitted before clipboard copy\n"
            + "\n## Redaction Metadata\n- clipboardOnly=true\n- rawIds=false\n- rawPaths=false\n- promptsTranscriptsPayloadsSecrets=false\n- providerAccountModelIdentifiers=false\n- rawStatusErrorText=false\n";
        var markerBytes = Encoding.UTF8.GetByteCount(marker);
        var maxChars = Math.Max(0, hardCapBytes - markerBytes);
        while (Encoding.UTF8.GetByteCount(report.AsSpan(0, Math.Min(report.Length, maxChars)).ToString()) + markerBytes > hardCapBytes && maxChars > 0)
        {
            maxChars -= 256;
        }

        return report[..Math.Min(report.Length, maxChars)] + marker;
    }

    private static void AppendPaneInventory(StringBuilder builder, ZellijSampleDiagnosticsPaneInventory inventory)
    {
        AppendLine(builder, "## Pane Inventory");
        AppendPair(builder, "total", inventory.TotalPanes);
        AppendPair(builder, "activeTab", inventory.ActiveTabPanes);
        AppendPair(builder, "inactiveTabs", inventory.InactiveTabPanes);
        AppendPair(builder, "visible", inventory.VisiblePanes);
        AppendPair(builder, "hidden", inventory.HiddenPanes);
        AppendPair(builder, "mounted", inventory.MountedPanes);
        AppendPair(builder, "unmounted", inventory.UnmountedPanes);
        AppendPair(builder, "started", inventory.StartedPanes);
        AppendPair(builder, "startedHidden", inventory.StartedHiddenPanes);
        AppendPair(builder, "startedInactiveWorkspace", inventory.StartedInactiveWorkspacePanes);
        AppendPair(builder, "pendingOperation", inventory.PendingOperationPanes);
        AppendPair(builder, "startupFailed", inventory.StartupFailedPanes);
        AppendMap(builder, "sessionStates", inventory.SessionStates);
        AppendMap(builder, "operationKinds", inventory.OperationKinds);
        AppendLine(builder, string.Empty);
    }

    private static void AppendAllActive(StringBuilder builder, ZellijSampleDiagnosticsAllActiveState state)
    {
        AppendLine(builder, "## All-Active Subagent State");
        AppendPair(builder, "transientSlots", state.TransientSlotCount);
        AppendPair(builder, "orphanTransientSlots", state.OrphanTransientSlotCount);
        AppendPair(builder, "staleTransientSlots", state.StaleTransientSlotCount);
        AppendPair(builder, "activeKeys", state.ActiveKeyCount);
        AppendPair(builder, "terminalKeys", state.TerminalKeyCount);
        AppendPair(builder, "graceTimers", state.GraceTimerCount);
        AppendPair(builder, "closeIntents", state.CloseIntentCount);
        AppendPair(builder, "explicitCleanupIntents", state.ExplicitCleanupIntentCount);
        foreach (var source in state.TransientSlotsBySource.Take(32))
        {
            AppendPair(builder, $"transientSlotsBySource.{source.Token}", source.Count);
        }

        AppendLine(builder, string.Empty);
    }

    private static void AppendSubagentSources(StringBuilder builder, IReadOnlyList<ZellijSampleDiagnosticsSubagentSourceState> sources)
    {
        AppendLine(builder, "## Subagent Sources");
        AppendPair(builder, "sourceCount", sources.Count);
        foreach (var source in sources.Take(64))
        {
            AppendLine(builder, $"- {source.SourcePaneToken}: mode={source.Mode}; activations={source.ActivationRegistryCount.ToString(CultureInfo.InvariantCulture)}; childSessions={source.LastKnownChildSessionCount.ToString(CultureInfo.InvariantCulture)}; generation={source.SourceGeneration.ToString(CultureInfo.InvariantCulture)}; fixedRecentSlots={source.FixedRecentSlotCount.ToString(CultureInfo.InvariantCulture)}; allActiveSlots={source.AllActiveSlotCount.ToString(CultureInfo.InvariantCulture)}; monitorChildren={source.MonitorChildCount.ToString(CultureInfo.InvariantCulture)}");
        }

        if (sources.Count > 64)
        {
            AppendPair(builder, "truncatedSubagentSources", sources.Count - 64);
        }

        AppendLine(builder, string.Empty);
    }

    private static void AppendCounters(StringBuilder builder, ZellijSampleDiagnosticsRecorderSnapshot recorder)
    {
        AppendLine(builder, "## Rolling Counters");
        foreach (var counter in recorder.Counters.OrderBy(static entry => entry.Key, StringComparer.Ordinal))
        {
            AppendPair(builder, counter.Key, counter.Value);
        }

        foreach (var group in recorder.CategoryCounters.OrderBy(static entry => entry.Key, StringComparer.Ordinal))
        {
            AppendMap(builder, group.Key, group.Value);
        }

        AppendLine(builder, string.Empty);
    }

    private static void AppendLiveEvents(StringBuilder builder, ZellijSampleDiagnosticsLiveEventState liveEvents)
    {
        AppendLine(builder, "## Live Event Transport");
        AppendPair(builder, "controlObservationSources", liveEvents.ControlObservationSources);
        AppendPair(builder, "maxLogicalByteCount", liveEvents.MaxLogicalByteCount);
        AppendPair(builder, "maxPhysicalLineByteCount", liveEvents.MaxPhysicalLineByteCount);
        AppendPresence(builder, "eventTypes", liveEvents.EventTypes);
        AppendPresence(builder, "acquisitionModes", liveEvents.AcquisitionModes);
        AppendPresence(builder, "outcomes", liveEvents.Outcomes);
        AppendPresence(builder, "terminalClassifications", liveEvents.TerminalClassifications);
        AppendLine(builder, string.Empty);
    }

    private static void AppendDispatcher(StringBuilder builder, ZellijSampleDiagnosticsDispatcherSnapshot dispatcher)
    {
        AppendLine(builder, "## Dispatcher Heartbeat");
        AppendPair(builder, "samples", dispatcher.SampleCount);
        AppendPair(builder, "maxDelayMs", dispatcher.MaxDelayMs);
        AppendPair(builder, "p50DelayMs", dispatcher.P50DelayMs);
        AppendPair(builder, "p95DelayMs", dispatcher.P95DelayMs);
        AppendPair(builder, "p99DelayMs", dispatcher.P99DelayMs);
        AppendPair(builder, "delayOver16Ms", dispatcher.DelayOver16Ms);
        AppendPair(builder, "delayOver50Ms", dispatcher.DelayOver50Ms);
        AppendPair(builder, "delayOver100Ms", dispatcher.DelayOver100Ms);
        AppendPair(builder, "delayOver500Ms", dispatcher.DelayOver500Ms);
        AppendPair(builder, "droppedSamples", dispatcher.DroppedSamples);
        AppendLine(builder, string.Empty);
    }

    private static void AppendProcess(StringBuilder builder, ZellijSampleDiagnosticsProcessSnapshot process)
    {
        AppendLine(builder, "## Process Summary");
        AppendPair(builder, "managedMemoryBytes", process.ManagedMemoryBytes);
        AppendPair(builder, "gcGen0", process.Gen0Collections);
        AppendPair(builder, "gcGen1", process.Gen1Collections);
        AppendPair(builder, "gcGen2", process.Gen2Collections);
        AppendPair(builder, "threadCount", process.ThreadCount);
        AppendPair(builder, "processUptimeSeconds", Math.Round(process.ProcessUptime.TotalSeconds, 1).ToString(CultureInfo.InvariantCulture));
        AppendLine(builder, string.Empty);
    }

    private static void AppendSlowEvents(StringBuilder builder, IReadOnlyList<ZellijSampleDiagnosticsSlowEvent> events, long droppedCount)
    {
        AppendLine(builder, "## Recent Slow Events");
        AppendPair(builder, "droppedSlowEvents", droppedCount);
        foreach (var item in events.TakeLast(64))
        {
            AppendLine(builder, $"- {item.Utc:O} kind={item.Kind}; category={item.Category}; durationMs={item.DurationMs.ToString(CultureInfo.InvariantCulture)}; itemCount={item.ItemCount.ToString(CultureInfo.InvariantCulture)}");
        }

        AppendLine(builder, string.Empty);
    }

    private static void AppendOmissions(StringBuilder builder, IReadOnlyList<string> omissions)
    {
        AppendLine(builder, "## Omitted Sections");
        var canonicalOmissions = ClassifyOmissions(omissions);
        if (canonicalOmissions.Count == 0)
        {
            AppendLine(builder, "- none");
        }
        else
        {
            foreach (var omission in canonicalOmissions)
            {
                AppendLine(builder, "- " + omission);
            }
        }

        AppendLine(builder, string.Empty);
    }

    private static IReadOnlyList<string> ClassifyOmissions(IReadOnlyList<string> omissions)
    {
        var result = new List<string>(capacity: Math.Min(omissions.Count + 1, 4));
        foreach (var omission in omissions)
        {
            var recognized = false;
            if (IsRuntimeSubscriberFanoutOmission(omission))
            {
                AddOmission(result, "runtime-subscriber-fanout-internals-omitted: runtime subscriber/fanout internals are omitted from sample-local diagnostics");
                recognized = true;
            }

            if (IsRuntimePollingWatchdogOmission(omission))
            {
                AddOmission(result, "runtime-polling-watchdog-internals-omitted: runtime polling/watchdog internals are omitted from sample-local diagnostics");
                recognized = true;
            }

            if (IsSensitiveContentOmission(omission))
            {
                AddOmission(result, "sensitive-content-redacted: prompts/transcripts/payloads/secrets/paths/provider identifiers/raw ids/raw status text are omitted");
                recognized = true;
            }

            if (!recognized)
            {
                AddOmission(result, "other-omission: omitted by diagnostics formatter allowlist");
            }
        }

        return result;
    }

    private static bool IsRuntimeSubscriberFanoutOmission(string omission)
    {
        return omission.Contains("subscriber", StringComparison.OrdinalIgnoreCase)
            || omission.Contains("fanout", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsRuntimePollingWatchdogOmission(string omission)
    {
        return omission.Contains("polling", StringComparison.OrdinalIgnoreCase)
            || omission.Contains("watchdog", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsSensitiveContentOmission(string omission)
    {
        return omission.Contains("raw", StringComparison.OrdinalIgnoreCase)
            || omission.Contains("prompt", StringComparison.OrdinalIgnoreCase)
            || omission.Contains("path", StringComparison.OrdinalIgnoreCase)
            || omission.Contains("provider", StringComparison.OrdinalIgnoreCase)
            || omission.Contains("secret", StringComparison.OrdinalIgnoreCase)
            || omission.Contains("payload", StringComparison.OrdinalIgnoreCase)
            || omission.Contains("transcript", StringComparison.OrdinalIgnoreCase)
            || omission.Contains("id", StringComparison.OrdinalIgnoreCase)
            || omission.Contains("status", StringComparison.OrdinalIgnoreCase)
            || omission.Contains("error", StringComparison.OrdinalIgnoreCase);
    }

    private static void AddOmission(List<string> result, string omission)
    {
        if (!result.Contains(omission, StringComparer.Ordinal))
        {
            result.Add(omission);
        }
    }

    private static void AppendPrivacyFooter(StringBuilder builder)
    {
        AppendLine(builder, "## Redaction Metadata");
        AppendLine(builder, "- clipboardOnly=true");
        AppendLine(builder, "- rawIds=false");
        AppendLine(builder, "- rawPaths=false");
        AppendLine(builder, "- promptsTranscriptsPayloadsSecrets=false");
        AppendLine(builder, "- providerAccountModelIdentifiers=false");
        AppendLine(builder, "- rawStatusErrorText=false");
    }

    private static void AppendMap(StringBuilder builder, string name, IReadOnlyDictionary<string, int> map)
    {
        AppendMap(builder, name, map.ToDictionary(static entry => entry.Key, static entry => (long)entry.Value, StringComparer.Ordinal));
    }

    private static void AppendMap(StringBuilder builder, string name, IReadOnlyDictionary<string, long> map)
    {
        if (map.Count == 0)
        {
            AppendPair(builder, name, "(empty)");
            return;
        }

        foreach (var entry in map.OrderBy(static entry => entry.Key, StringComparer.Ordinal).Take(64))
        {
            AppendPair(builder, name + "." + ZellijSampleLiveDiagnosticsRecorder.NormalizeLabel(entry.Key), entry.Value);
        }

        if (map.Count > 64)
        {
            AppendPair(builder, name + ".truncated", map.Count - 64);
        }
    }

    private static void AppendPresence(StringBuilder builder, string name, IReadOnlyList<string> values)
    {
        if (values.Count == 0)
        {
            AppendPair(builder, name, "(empty)");
            return;
        }

        foreach (var value in values.OrderBy(static value => value, StringComparer.Ordinal))
        {
            AppendPair(builder, name + "." + value, "present");
        }
    }

    private static void AppendPair(StringBuilder builder, string name, object value)
    {
        AppendLine(builder, "- " + name + ": " + Convert.ToString(value, CultureInfo.InvariantCulture));
    }

    private static void AppendLine(StringBuilder builder, string line)
    {
        builder.AppendLine(line);
    }
}

#endif
