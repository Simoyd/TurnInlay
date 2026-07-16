using System.Diagnostics;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace OpenCodeAvalonia.Runtime;

internal sealed class OpenCodeStreamingProtocolProbe : IAsyncDisposable
{
    private const int MaxEventsPerRoute = 120;
    private readonly object _sync = new();
    private readonly Uri _endpoint;
    private readonly string _sessionId;
    private readonly string _directory;
    private readonly OpenCodeSidecarConnectionCredentials? _credentials;
    private readonly Func<Uri, HttpClient>? _httpClientFactory;
    private readonly CancellationTokenSource _disposeCts = new();
    private readonly List<RouteState> _routes;
    private readonly List<Task> _tasks = [];
    private int _droppedEventCount;

    public OpenCodeStreamingProtocolProbe(
        Uri endpoint,
        string sessionId,
        string directory,
        OpenCodeSidecarConnectionCredentials? credentials,
        Func<Uri, HttpClient>? httpClientFactory = null)
    {
        _endpoint = endpoint;
        _sessionId = sessionId;
        _directory = directory;
        _credentials = credentials;
        _httpClientFactory = httpClientFactory;
        _routes =
        [
            new RouteState("managed-global-event", "/global/event"),
            new RouteState("instance-event-filtered", $"/event?sessionID={Uri.EscapeDataString(sessionId)}"),
            new RouteState("instance-event-unfiltered", "/event"),
        ];
    }

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        foreach (var route in _routes)
        {
            _tasks.Add(Task.Run(() => RunRouteAsync(route, _disposeCts.Token), CancellationToken.None));
        }

        try
        {
            await Task.WhenAll(_routes.Select(static route => route.Ready.Task)).WaitAsync(TimeSpan.FromSeconds(1), cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            // Late readiness is diagnostic evidence; prompt submission must not depend on the probe.
        }
    }

    public void MarkPromptPostStarted()
    {
        var now = DateTimeOffset.UtcNow;
        lock (_sync)
        {
            foreach (var route in _routes)
            {
                route.PromptPostStartedAtUtc ??= now;
                route.ReadyBeforePromptPost = route.ReadyAtUtc is not null && route.ReadyAtUtc <= now;
            }
        }
    }

    public OpenCodeStreamingProtocolProbeSnapshot CaptureSnapshot()
    {
        lock (_sync)
        {
            var routes = _routes.Select(static route => route.ToSnapshot()).ToArray();
            return new OpenCodeStreamingProtocolProbeSnapshot(
                routes.All(static route => route.ReadyBeforePromptPost),
                routes.Any(static route => route.PromptPostStartedAtUtc is not null && !route.ReadyBeforePromptPost),
                _droppedEventCount,
                routes,
                DroppedRequiredEvidenceCount: 0);
        }
    }

    private async Task RunRouteAsync(RouteState route, CancellationToken cancellationToken)
    {
        var started = Stopwatch.GetTimestamp();
        try
        {
            using var client = CreateHttpClient();
            var expectedUri = new Uri(client.BaseAddress!, route.Path);
            using var response = await client.GetAsync(route.Path, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
            OpenCodeSidecarConnectionSecurity.EnsureExactResponseUri(expectedUri, response);
            if (!response.IsSuccessStatusCode)
            {
                route.EndState = "faulted";
                route.ConnectState = "failed";
                route.Ready.TrySetResult();
                return;
            }

            route.ConnectState = "connected";
            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
            using var reader = new StreamReader(stream);
            var builder = new StringBuilder();
            while (!cancellationToken.IsCancellationRequested)
            {
                var line = await reader.ReadLineAsync(cancellationToken).ConfigureAwait(false);
                if (line is null)
                {
                    route.EndState = "ended";
                    route.Ready.TrySetResult();
                    return;
                }

                if (line.Length == 0)
                {
                    if (builder.Length > 0)
                    {
                        RecordEvent(route, builder.ToString(), started);
                        builder.Clear();
                    }

                    continue;
                }

                if (!line.StartsWith("data:", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (builder.Length > 0)
                {
                    builder.Append('\n');
                }

                builder.Append(line[5..].TrimStart());
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            route.EndState = "cancelled";
        }
        catch
        {
            route.EndState = "faulted";
            route.ConnectState = route.ConnectState == "unknown" ? "failed" : route.ConnectState;
        }
        finally
        {
            route.Ready.TrySetResult();
        }
    }

    private void RecordEvent(RouteState route, string data, long started)
    {
        var elapsedMs = Stopwatch.GetElapsedTime(started, Stopwatch.GetTimestamp()).TotalMilliseconds;
        string? eventType = null;
        var shape = "unknown";
        int? deltaLength = null;
        try
        {
            using var document = JsonDocument.Parse(data);
            var root = document.RootElement;
            if (root.ValueKind == JsonValueKind.Object && root.TryGetProperty("payload", out var payload) && payload.ValueKind == JsonValueKind.Object)
            {
                shape = "global-envelope";
                eventType = GetOptionalString(payload, "type");
                deltaLength = ExtractDeltaLength(payload);
            }
            else if (root.ValueKind == JsonValueKind.Object)
            {
                shape = root.TryGetProperty("properties", out _) ? "bus-payload" : "event-label";
                eventType = GetOptionalString(root, "type");
                deltaLength = ExtractDeltaLength(root);
            }
        }
        catch (JsonException)
        {
            route.MalformedCount++;
        }

        lock (_sync)
        {
            route.RawEventsRead++;
            if (eventType is not null)
            {
                route.ParsedEvents++;
                route.EventShapeCategory = shape;
                if (route.FirstEventAfterConnectMs is null)
                {
                    route.FirstEventAfterConnectMs = elapsedMs;
                }

                if (eventType == "server.connected")
                {
                    route.ReadyAtUtc ??= DateTimeOffset.UtcNow;
                    route.Ready.TrySetResult();
                }
                else if (eventType == "server.heartbeat")
                {
                    route.HeartbeatCount++;
                }
                else if (IsUsefulMessageEvent(eventType))
                {
                    route.RecordUsefulEvent(DateTimeOffset.UtcNow, eventType, deltaLength);
                }

                switch (eventType)
                {
                    case "message.part.delta":
                        route.MessagePartDeltaCount++;
                        break;
                    case "message.part.updated":
                        route.MessagePartUpdatedCount++;
                        break;
                    case "message.updated":
                        route.MessageUpdatedCount++;
                        break;
                    case "session.status":
                        route.SessionStatusCount++;
                        break;
                    case "session.error":
                        route.SessionErrorCount++;
                        break;
                }
            }

            if (route.RawEventsRead > MaxEventsPerRoute)
            {
                route.DroppedEventCount++;
                _droppedEventCount++;
            }
        }
    }

    private HttpClient CreateHttpClient()
    {
        var client = _httpClientFactory?.Invoke(_endpoint)
            ?? OpenCodeSidecarConnectionSecurity.CreateNoRedirectHttpClient(_endpoint);
        client.BaseAddress ??= _endpoint;
        client.Timeout = Timeout.InfiniteTimeSpan;
        OpenCodeSidecarConnectionSecurity.ApplyAuthorization(client, _credentials);
        client.DefaultRequestHeaders.Remove("x-opencode-directory");
        client.DefaultRequestHeaders.Add("x-opencode-directory", Uri.EscapeDataString(_directory));
        client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("text/event-stream"));
        return client;
    }

    private static bool IsUsefulMessageEvent(string eventType)
    {
        return eventType is "message.part.delta" or "message.part.updated" or "message.updated";
    }

    private static int? ExtractDeltaLength(JsonElement eventRoot)
    {
        if (!eventRoot.TryGetProperty("properties", out var properties) || properties.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        return properties.TryGetProperty("delta", out var delta) && delta.ValueKind == JsonValueKind.String
            ? delta.GetString()?.Length
            : null;
    }

    private static string? GetOptionalString(JsonElement element, string propertyName)
    {
        return element.TryGetProperty(propertyName, out var property) && property.ValueKind == JsonValueKind.String
            ? property.GetString()
            : null;
    }

    public async ValueTask DisposeAsync()
    {
        await _disposeCts.CancelAsync().ConfigureAwait(false);
        try
        {
            await Task.WhenAll(_tasks).WaitAsync(TimeSpan.FromSeconds(1)).ConfigureAwait(false);
        }
        catch
        {
        }

        _disposeCts.Dispose();
    }

    private sealed class RouteState(string routeMode, string path)
    {
        public string RouteMode { get; } = routeMode;

        public string Path { get; } = path;

        public TaskCompletionSource Ready { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public string ConnectState { get; set; } = "unknown";

        public DateTimeOffset? ReadyAtUtc { get; set; }

        public DateTimeOffset? PromptPostStartedAtUtc { get; set; }

        public bool ReadyBeforePromptPost { get; set; }

        public int RawEventsRead { get; set; }

        public int ParsedEvents { get; set; }

        public int MessagePartDeltaCount { get; set; }

        public int MessagePartUpdatedCount { get; set; }

        public int MessageUpdatedCount { get; set; }

        public int SessionStatusCount { get; set; }

        public int SessionErrorCount { get; set; }

        public int HeartbeatCount { get; set; }

        public int MalformedCount { get; set; }

        public int DroppedEventCount { get; set; }

        public double? FirstEventAfterConnectMs { get; set; }

        public double? FirstUsefulEventAfterPromptStartMs { get; set; }

        public double? LastUsefulEventAfterPromptStartMs { get; set; }

        public DateTimeOffset? LastUsefulEventAtUtc { get; set; }

        public int UsefulEventCount { get; set; }

        public double UsefulInterEventGapTotalMs { get; set; }

        public int UsefulInterEventGapCount { get; set; }

        public double? MaxUsefulInterEventGapMs { get; set; }

        public int UsefulGapOver250MsCount { get; set; }

        public int UsefulGapOver500MsCount { get; set; }

        public int UsefulGapOver1000MsCount { get; set; }

        public int UsefulGapOver1500MsCount { get; set; }

        public int BurstCount { get; set; }

        public int CurrentBurstUsefulEventCount { get; set; }

        public int MaxUsefulEventsPerBurst { get; set; }

        public int DeltaLengthMin { get; set; }

        public int DeltaLengthMax { get; set; }

        public int DeltaLengthTotal { get; set; }

        public string EndState { get; set; } = "active";

        public string EventShapeCategory { get; set; } = "unknown";

        public void RecordUsefulEvent(DateTimeOffset now, string eventType, int? deltaLength)
        {
            var afterPromptMs = PromptPostStartedAtUtc is null ? (double?)null : Math.Max(0, (now - PromptPostStartedAtUtc.Value).TotalMilliseconds);
            FirstUsefulEventAfterPromptStartMs ??= afterPromptMs;
            LastUsefulEventAfterPromptStartMs = afterPromptMs;
            UsefulEventCount++;

            if (LastUsefulEventAtUtc is { } previous)
            {
                var gapMs = Math.Max(0, (now - previous).TotalMilliseconds);
                UsefulInterEventGapTotalMs += gapMs;
                UsefulInterEventGapCount++;
                MaxUsefulInterEventGapMs = Math.Max(MaxUsefulInterEventGapMs.GetValueOrDefault(), gapMs);
                if (gapMs > 250)
                {
                    UsefulGapOver250MsCount++;
                }

                if (gapMs > 500)
                {
                    UsefulGapOver500MsCount++;
                    BurstCount++;
                    CurrentBurstUsefulEventCount = 1;
                }
                else
                {
                    CurrentBurstUsefulEventCount++;
                }

                if (gapMs > 1000)
                {
                    UsefulGapOver1000MsCount++;
                }

                if (gapMs > 1500)
                {
                    UsefulGapOver1500MsCount++;
                }
            }
            else
            {
                BurstCount = 1;
                CurrentBurstUsefulEventCount = 1;
            }

            MaxUsefulEventsPerBurst = Math.Max(MaxUsefulEventsPerBurst, CurrentBurstUsefulEventCount);
            LastUsefulEventAtUtc = now;

            if (eventType == "message.part.delta" && deltaLength.GetValueOrDefault() > 0)
            {
                var length = deltaLength.GetValueOrDefault();
                DeltaLengthMin = DeltaLengthMin == 0 ? length : Math.Min(DeltaLengthMin, length);
                DeltaLengthMax = Math.Max(DeltaLengthMax, length);
                DeltaLengthTotal += length;
            }
        }

        public OpenCodeStreamingProtocolProbeRouteSnapshot ToSnapshot()
        {
            return new OpenCodeStreamingProtocolProbeRouteSnapshot(
                RouteMode,
                ConnectState,
                ReadyBeforePromptPost,
                PromptPostStartedAtUtc,
                RawEventsRead,
                ParsedEvents,
                MessagePartDeltaCount,
                MessagePartUpdatedCount,
                MessageUpdatedCount,
                SessionStatusCount,
                SessionErrorCount,
                HeartbeatCount,
                MalformedCount,
                DroppedEventCount,
                FirstEventAfterConnectMs,
                FirstUsefulEventAfterPromptStartMs,
                EndState,
                EventShapeCategory,
                UsefulEventCount,
                LastUsefulEventAfterPromptStartMs,
                MaxUsefulInterEventGapMs,
                UsefulInterEventGapCount == 0 ? null : UsefulInterEventGapTotalMs / UsefulInterEventGapCount,
                UsefulGapOver250MsCount,
                UsefulGapOver500MsCount,
                UsefulGapOver1000MsCount,
                UsefulGapOver1500MsCount,
                BurstCount,
                MaxUsefulEventsPerBurst,
                DeltaLengthMin,
                DeltaLengthMax,
                DeltaLengthTotal);
        }
    }
}

internal sealed record OpenCodeStreamingProtocolProbeSnapshot(
    bool AllRoutesReadyBeforePromptPost,
    bool SubscriptionRaceSuspected,
    int DroppedEventCount,
    IReadOnlyList<OpenCodeStreamingProtocolProbeRouteSnapshot> Routes,
    int DroppedRequiredEvidenceCount = 0);

internal sealed record OpenCodeStreamingProtocolProbeRouteSnapshot(
    string RouteMode,
    string ConnectState,
    bool ReadyBeforePromptPost,
    DateTimeOffset? PromptPostStartedAtUtc,
    int RawEventsRead,
    int ParsedEvents,
    int MessagePartDeltaCount,
    int MessagePartUpdatedCount,
    int MessageUpdatedCount,
    int SessionStatusCount,
    int SessionErrorCount,
    int HeartbeatCount,
    int MalformedCount,
    int DroppedEventCount,
    double? FirstEventAfterConnectMs,
    double? FirstUsefulEventAfterPromptStartMs,
    string EndState,
    string EventShapeCategory,
    int UsefulEventCount = 0,
    double? LastUsefulEventAfterPromptStartMs = null,
    double? MaxUsefulInterEventGapMs = null,
    double? AverageUsefulInterEventGapMs = null,
    int UsefulGapOver250MsCount = 0,
    int UsefulGapOver500MsCount = 0,
    int UsefulGapOver1000MsCount = 0,
    int UsefulGapOver1500MsCount = 0,
    int BurstCount = 0,
    int MaxUsefulEventsPerBurst = 0,
    int DeltaLengthMin = 0,
    int DeltaLengthMax = 0,
    int DeltaLengthTotal = 0);
