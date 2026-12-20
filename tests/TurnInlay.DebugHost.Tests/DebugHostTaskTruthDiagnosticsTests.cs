using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using TurnInlay.Controls;
using TurnInlay.Core;
using TurnInlay.Runtime;
using TurnInlay.Testing;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;

namespace TurnInlay.DebugHost.Tests;

[Collection(DebugHostHeadlessCollection.Name)]
public sealed class DebugHostTaskTruthDiagnosticsTests
{
    private readonly SharedHeadlessTestSession _session;

    public DebugHostTaskTruthDiagnosticsTests(DebugHostHeadlessFixture fixture)
    {
        _session = fixture.Headless;
    }

    [Fact]
    public async Task DebugLogHeaderContainsTaskTruthCopyActionWithRequiredAccessibilityText()
    {
        using var workspace = TemporaryDirectory.Create();
        using var storage = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var window = new MainWindow(new DebugHostSettings(workspace.Path, storage.Path, AutosaveEnabled: false) { AutoStartEnabled = false });
            window.Show();
            await Task.Delay(50);

            var buttons = window.GetVisualDescendants().OfType<Button>().ToArray();
            var copyJson = buttons.Single(button => button.Name == "CopyDiagnosticsButton");
            var taskTruth = buttons.Single(button => button.Name == "CopyTaskTruthJsonButton");
            var clear = buttons.Single(button => button.Name == "ClearLogButton");

            Assert.Equal("Copy Task Truth JSON", taskTruth.Content);
            Assert.Equal("Copy redacted task-truth diagnostic JSON", AutomationProperties.GetName(taskTruth));
            Assert.Equal("Copy no-text task-truth diagnostics. Excludes prompts, outputs, paths, raw IDs, secrets, tool inputs, and raw payloads.", ToolTip.GetTip(taskTruth));
            Assert.False(taskTruth.IsEnabled);
            Assert.Same(copyJson.Parent, taskTruth.Parent);
            Assert.Same(clear.Parent, taskTruth.Parent);

            var enabledWindow = new MainWindow(new DebugHostSettings(workspace.Path, storage.Path, AutosaveEnabled: false)
            {
                AutoStartEnabled = false,
                Diagnostics = new DebugHostDiagnosticsSettings(true, 0, "test-token"),
            });
            var enabledTaskTruth = enabledWindow.FindControl<Button>("CopyTaskTruthJsonButton") ?? throw new InvalidOperationException("CopyTaskTruthJsonButton was not found.");
            Assert.True(enabledTaskTruth.IsEnabled);

            enabledWindow.Close();
            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task TaskTruthEndpointsRequireBearerTokenAreGetOnlyNoStoreAndDoNotCaptureGeneralSnapshot()
    {
        using var locatorDirectory = TemporaryDirectory.Create();
        var generalSnapshotCaptureCount = 0;
        var taskTruthCaptureCount = 0;
        await using var server = new DebugHostDiagnosticsServer(
            new DebugHostDiagnosticsSettings(true, 0, "test-token"),
            (request, _) =>
            {
                generalSnapshotCaptureCount++;
                return Task.FromResult(CreateDiagnosticSnapshot(request));
            },
            _ => { },
            captureTaskTruthAsync: (trigger, historyLimit, _) =>
            {
                taskTruthCaptureCount++;
                return Task.FromResult(CreateTaskTruthSnapshot(trigger, historyLimit));
            },
            locatorPath: Path.Combine(locatorDirectory.Path, "debug-host-diagnostics.json"));
        await server.StartAsync();
        using var client = new HttpClient();

        var unauthorized = await client.GetAsync(new Uri(server.Endpoint!, "debug/task-truth/latest"));
        Assert.Equal(HttpStatusCode.Unauthorized, unauthorized.StatusCode);
        Assert.Equal("no-store", unauthorized.Headers.CacheControl?.ToString());

        var post = new HttpRequestMessage(HttpMethod.Post, new Uri(server.Endpoint!, "debug/task-truth/latest"));
        post.Headers.Authorization = new AuthenticationHeaderValue("Bearer", "test-token");
        var methodRejected = await client.SendAsync(post);
        Assert.Equal(HttpStatusCode.MethodNotAllowed, methodRejected.StatusCode);
        Assert.Equal("no-store", methodRejected.Headers.CacheControl?.ToString());

        var latest = await SendAuthorizedAsync(client, server.Endpoint!, "debug/task-truth/latest?includeText=true&includeRawPayload=true&historyLimit=1");
        var export = await SendAuthorizedAsync(client, server.Endpoint!, "debug/task-truth/export");

        Assert.Equal(HttpStatusCode.OK, latest.StatusCode);
        Assert.Equal(HttpStatusCode.OK, export.StatusCode);
        Assert.Equal("no-store", latest.Headers.CacheControl?.ToString());
        Assert.Equal("no-store", export.Headers.CacheControl?.ToString());
        Assert.Equal(0, generalSnapshotCaptureCount);
        Assert.Equal(2, taskTruthCaptureCount);
        using var latestJson = JsonDocument.Parse(await latest.Content.ReadAsStringAsync());
        using var exportJson = JsonDocument.Parse(await export.Content.ReadAsStringAsync());
        Assert.False(latestJson.RootElement.GetProperty("envelope").GetProperty("redaction").GetProperty("includeText").GetBoolean());
        Assert.False(latestJson.RootElement.GetProperty("envelope").GetProperty("redaction").GetProperty("includeRawPayload").GetBoolean());
        Assert.Equal(1, latestJson.RootElement.GetProperty("envelope").GetProperty("historyLimit").GetInt32());
        Assert.Equal("latest", latestJson.RootElement.GetProperty("envelope").GetProperty("trigger").GetString());
        Assert.Equal("export", exportJson.RootElement.GetProperty("envelope").GetProperty("trigger").GetString());
    }

    [Fact]
    public async Task TaskTruthEndpointFailuresDoNotEmitExceptionText()
    {
        using var locatorDirectory = TemporaryDirectory.Create();
        var logEntries = new List<string>();
        await using var server = new DebugHostDiagnosticsServer(
            new DebugHostDiagnosticsSettings(true, 0, "test-token"),
            (request, _) => Task.FromResult(CreateDiagnosticSnapshot(request)),
            logEntries.Add,
            captureTaskTruthAsync: (_, _, _) => throw new InvalidOperationException("SECRET_EXCEPTION_TEXT_TASK_TRUTH_CANARY"),
            locatorPath: Path.Combine(locatorDirectory.Path, "debug-host-diagnostics.json"));
        await server.StartAsync();
        using var client = new HttpClient();

        var response = await SendAuthorizedAsync(client, server.Endpoint!, "debug/task-truth/latest");
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Equal("no-store", response.Headers.CacheControl?.ToString());
        Assert.Contains("task-truth diagnostic capture failed", body, StringComparison.Ordinal);
        Assert.DoesNotContain("SECRET_EXCEPTION_TEXT_TASK_TRUTH_CANARY", body, StringComparison.Ordinal);
        Assert.DoesNotContain("SECRET_EXCEPTION_TEXT_TASK_TRUTH_CANARY", string.Join("\n", logEntries), StringComparison.Ordinal);
    }

    [Fact]
    public async Task TaskTruthCaptureUsesStablePassScopedTokensAndJoinDropReasons()
    {
        using var workspace = TemporaryDirectory.Create();
        using var storage = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var diagnosticSession = new TaskTruthDiagnosticTestSession();
            var window = new TaskTruthDiagnosticTestWindow(new DebugHostSettings(workspace.Path, storage.Path, AutosaveEnabled: false) { AutoStartEnabled = false }, diagnosticSession);
            window.Show();
            await Task.Delay(50);
            await window.StartControlForDiagnosticsAsync();
            await Task.Delay(50);

            var first = await window.CaptureTaskTruthDiagnosticsAsync("latest", 300, CancellationToken.None);
            var second = await window.CaptureTaskTruthDiagnosticsAsync("export", 300, CancellationToken.None);

            Assert.Equal("turninlay.task-truth.v1", first.Envelope.SchemaVersion);
            Assert.False(first.Envelope.Redaction.IncludeText);
            Assert.False(first.Envelope.Redaction.IncludeToolInputs);
            Assert.False(first.Envelope.Redaction.IncludePaths);
            Assert.False(first.Envelope.Redaction.IncludeRawPayload);
            Assert.False(first.Envelope.Redaction.TokenMapSerialized);
            Assert.Equal("pass-scoped-opaque-tokens", first.Envelope.Redaction.IdentifierMode);
            Assert.Equal(first.HostSession.ActiveSessionToken, second.HostSession.ActiveSessionToken);
            Assert.Equal(first.RuntimeSources.TaskToolParts[0].MessageToken, second.RuntimeSources.TaskToolParts[0].MessageToken);
            Assert.Equal(first.RuntimeSources.TaskToolParts[0].ToolCallToken, second.RuntimeSources.TaskToolParts[0].ToolCallToken);
            Assert.Contains(first.ControlProjection.ProjectSessionBoundTaskDecisions, decision => decision.Accepted && decision.TerminalReason == "control.published");
            Assert.All(first.ControlProjection.ProjectSessionBoundTaskDecisions, decision => Assert.True(decision.Accepted));
            Assert.Contains(first.ViewProjection.ActiveChips, chip => chip.Origin == "transcript-tool" && chip.CanOpenChildSession && chip.TerminalReason == "chip.target-found");
            Assert.Contains(first.ViewProjection.ActiveChips, chip => chip.Origin == "tool-activities-fallback" && chip.TerminalReason == "chip.fallback-no-source-message");
            Assert.Contains(first.ViewProjection.TranscriptTaskDetails, detail => detail.CanOpenChildSession && detail.TerminalReason == "decoration.target-set");
            Assert.Contains(first.ViewProjection.TranscriptTaskDetails, detail => detail.Status == nameof(TurnInlayToolStatus.Running));
            Assert.Empty(first.TransitionLog);
            var acceptedTool = first.RuntimeSources.TaskToolParts.Single(row => row.TerminalReason == "raw.accepted-task-tool" && row.IsActive && first.RuntimeSources.ToolActivities.Any(activity => activity.ToolCallToken == row.ToolCallToken));
            var acceptedJoin = first.JoinMatrix.Single(row => row.SourceMessageToken == acceptedTool.MessageToken && row.SourceToolCallToken == acceptedTool.ToolCallToken);
            Assert.Equal("none", acceptedJoin.FirstDropLayer);
            Assert.DoesNotContain("chip.fallback-no-source-message", acceptedJoin.DropReasons);
            Assert.DoesNotContain(first.JoinMatrix, row => row.DropReasons.Contains("control.status-mismatch"));
            Assert.Contains(first.JoinMatrix, row => row.RowKind == "orphan-capability-child" && row.DropReasons.Contains("capability.reference-missing-source-message"));
            Assert.Contains(first.JoinMatrix, row => row.RowKind == "orphan-tool-activity" && row.DropReasons.Contains("chip.fallback-no-source-message"));
            Assert.All(first.ControlProjection.ProjectSessionBoundTaskDecisions, decision => Assert.False(string.IsNullOrWhiteSpace(decision.TerminalReason)));
            Assert.All(first.RuntimeLifecycle.LifecycleCandidates, candidate => Assert.False(string.IsNullOrWhiteSpace(candidate.TerminalReason)));

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Theory]
    [InlineData(TurnInlayToolStatus.Pending, "Pending")]
    [InlineData(TurnInlayToolStatus.Running, "Running")]
    [InlineData(TurnInlayToolStatus.Completed, "Completed")]
    [InlineData(TurnInlayToolStatus.Error, "Error")]
    public void TaskTruthDiagnosticsNormalizeAuthoritativeToolStatusEnum(TurnInlayToolStatus status, string expected)
    {
        Assert.Equal(expected, TurnInlayTaskTruthDiagnosticSnapshotBuilder.NormalizeToolStatus(status));
    }

    [Fact]
    public async Task TaskTruthCaptureSurfacesAmbiguousNormalizationDropReasonInJoinRows()
    {
        using var workspace = TemporaryDirectory.Create();
        using var storage = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var diagnosticSession = new TaskTruthDiagnosticTestSession(includeAmbiguousAcceptedChild: true);
            var window = new TaskTruthDiagnosticTestWindow(new DebugHostSettings(workspace.Path, storage.Path, AutosaveEnabled: false) { AutoStartEnabled = false }, diagnosticSession);
            window.Show();
            await Task.Delay(50);
            await window.StartControlForDiagnosticsAsync();
            await Task.Delay(50);

            var snapshot = await window.CaptureTaskTruthDiagnosticsAsync("latest", 300, CancellationToken.None);

            Assert.Contains(snapshot.ControlProjection.NormalizationGroups, group => !group.Accepted && group.TerminalReason == "control.normalized-ambiguous-child");
            var ambiguousJoin = snapshot.JoinMatrix.Single(row => row.DropReasons.Contains("control.normalized-ambiguous-child"));
            Assert.Equal("control", ambiguousJoin.FirstDropLayer);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public void TaskTruthDiagnosticsUseCanonicalProductionEligibilityReasons()
    {
        var cases = new[]
        {
            (Mode: "inferred", Duplicate: false, Reason: "control.binding-authority-rejected"),
            (Mode: "origin-malformed", Duplicate: false, Reason: "control.origin-agent-provenance-malformed"),
            (Mode: "input-malformed", Duplicate: false, Reason: "control.input-agent-provenance-malformed"),
            (Mode: "input-provenance-mismatch", Duplicate: false, Reason: "control.input-agent-provenance-mismatch"),
            (Mode: "classification-conflict", Duplicate: false, Reason: "control.input-classification-conflict"),
            (Mode: "default", Duplicate: true, Reason: "control.transcript-task-tool-ambiguous"),
        };

        foreach (var item in cases)
        {
            var tokens = new TurnInlayTaskTruthDiagnosticTokenMap();
            var context = new TurnInlayTaskTruthDiagnosticCaptureContext("latest", "test.task-truth", 100, tokens);
            var session = new TaskTruthDiagnosticTestSession(projectionMode: item.Mode, duplicateTaskSource: item.Duplicate);
            var snapshot = TurnInlayTaskTruthDiagnosticSnapshotBuilder.Build(
                session,
                session.ChildTaskLifecycles,
                Array.Empty<TurnInlaySessionBoundTask>(),
                new TurnInlayTaskTruthViewProjectionFacts([], []),
                context,
                1);

            var decision = snapshot.ControlProjection.ProjectSessionBoundTaskDecisions[0];
            Assert.False(decision.Accepted);
            Assert.Equal(item.Reason, decision.TerminalReason);
        }
    }

    [Fact]
    public void TaskTruthDiagnosticsTreatBlankChildVerifiedReceiptAsValidAndDoNotInventChildToken()
    {
        var tokens = new TurnInlayTaskTruthDiagnosticTokenMap();
        var context = new TurnInlayTaskTruthDiagnosticCaptureContext("latest", "test.task-truth", 100, tokens);
        var session = new TaskTruthDiagnosticTestSession(verifiedReceiptOnly: true);
        var view = new TurnInlayTaskTruthViewProjectionFacts([], []);

        var snapshot = TurnInlayTaskTruthDiagnosticSnapshotBuilder.Build(
            session,
            session.ChildTaskLifecycles,
            Array.Empty<TurnInlaySessionBoundTask>(),
            view,
            context,
            1);

        var lifecycle = Assert.Single(snapshot.RuntimeLifecycle.LifecycleCandidates);
        Assert.True(lifecycle.Accepted);
        Assert.Equal("lifecycle.accepted-verified-receipt", lifecycle.TerminalReason);
        Assert.Null(lifecycle.ChildSessionToken);
        var decision = Assert.Single(snapshot.ControlProjection.ProjectSessionBoundTaskDecisions);
        Assert.True(decision.Accepted);
        Assert.Equal("control.published", decision.TerminalReason);
        Assert.DoesNotContain("raw.child-reference-missing-id", JsonSerializer.Serialize(snapshot), StringComparison.Ordinal);
    }

    [Fact]
    public void TaskTruthCaptureAppliesHistoryLimitToDiagnosticRowCollectionsWithoutLimitingWatermarks()
    {
        var tokens = new TurnInlayTaskTruthDiagnosticTokenMap();
        var context = new TurnInlayTaskTruthDiagnosticCaptureContext("latest", "test.task-truth", 1, tokens);
        var session = new TaskTruthDiagnosticTestSession(includeAmbiguousAcceptedChild: true);
        var view = new TurnInlayTaskTruthViewProjectionFacts(
            [
                new TurnInlayTaskTruthActiveChipFact(0, "transcript-tool", tokens.Get("message", "raw-message-task-truth-secret"), tokens.Get("toolCall", "raw-call-task-truth-secret"), "task", "Running", true, tokens.Get("childSession", "raw-child-task-truth-secret"), "chip.target-found"),
                new TurnInlayTaskTruthActiveChipFact(1, "tool-activities-fallback", null, tokens.Get("toolCall", "raw-call-fallback-secret"), "task", "Running", false, null, "chip.fallback-no-source-message"),
            ],
            [
                new TurnInlayTaskTruthTaskDetailFact(0, tokens.Get("message", "raw-message-task-truth-secret"), tokens.Get("toolCall", "raw-call-task-truth-secret"), "task", "Running", true, true, tokens.Get("childSession", "raw-child-task-truth-secret"), "decoration.target-set"),
                new TurnInlayTaskTruthTaskDetailFact(1, tokens.Get("message", "raw-message-status-secret"), tokens.Get("toolCall", "raw-call-status-secret"), "task", "Running", true, false, null, "decoration.no-session-bound-task"),
            ]);

        var snapshot = TurnInlayTaskTruthDiagnosticSnapshotBuilder.Build(session, session.ChildTaskLifecycles, Array.Empty<TurnInlaySessionBoundTask>(), view, context, 1);

        Assert.Equal(1, snapshot.Envelope.HistoryLimit);
        Assert.Equal(3, snapshot.Envelope.Watermarks.MessageCount);
        Assert.Equal(2, snapshot.Envelope.Watermarks.ToolActivityCount);
        Assert.Equal(4, snapshot.Envelope.Watermarks.CapabilityChildSessionCount);
        Assert.Equal(3, snapshot.Envelope.Watermarks.ChildTaskLifecycleCount);
        Assert.Equal(0, snapshot.Envelope.Watermarks.PublishedSessionBoundTaskCount);
        Assert.Equal(2, snapshot.Envelope.Watermarks.ActiveChipCount);
        Assert.Equal(2, snapshot.Envelope.Watermarks.TranscriptTaskDetailCount);
        Assert.Equal(snapshot.Envelope.Watermarks.ActiveChipCount, snapshot.HostSession.ActiveChipCount);
        Assert.Equal(snapshot.Envelope.Watermarks.TranscriptTaskDetailCount, snapshot.HostSession.TranscriptTaskDetailCount);
        Assert.True(snapshot.RuntimeSources.TaskToolParts.Count <= 1);
        Assert.True(snapshot.RuntimeSources.ToolActivities.Count <= 1);
        Assert.True(snapshot.RuntimeSources.CapabilityChildSessions.Count <= 1);
        Assert.True(snapshot.RuntimeLifecycle.LifecycleCandidates.Count <= 1);
        Assert.True(snapshot.RuntimeLifecycle.CandidateGroups.Count <= 1);
        Assert.True(snapshot.ControlProjection.ProjectSessionBoundTaskDecisions.Count <= 1);
        Assert.True(snapshot.ControlProjection.NormalizationGroups.Count <= 1);
        Assert.True(snapshot.ControlProjection.PublishedSessionBoundTasks.Count <= 1);
        Assert.True(snapshot.ViewProjection.ActiveChips.Count <= 1);
        Assert.True(snapshot.ViewProjection.TranscriptTaskDetails.Count <= 1);
        Assert.True(snapshot.JoinMatrix.Count <= 1);
        Assert.True(snapshot.TransitionLog.Count <= 1);
        Assert.Contains(snapshot.Limitations, limitation => limitation.StartsWith("historyLimit applied to ", StringComparison.Ordinal));
    }

    [Fact]
    public void TaskTruthTokenMapReturnsStableTokensUnderConcurrentCapture()
    {
        var tokens = new TurnInlayTaskTruthDiagnosticTokenMap();
        var values = Enumerable.Range(0, 64).Select(index => $"raw-{index % 8}").ToArray();

        Parallel.For(0, 500, index =>
        {
            var token = tokens.Get("session", values[index % values.Length]);
            Assert.False(string.IsNullOrWhiteSpace(token));
        });

        foreach (var value in values.Distinct(StringComparer.Ordinal))
        {
            Assert.Equal(tokens.Get("session", value), tokens.Get("session", value));
        }
    }

    [Fact]
    public async Task TaskTruthCaptureRedactsSensitiveCanariesAndDoesNotEmbedGeneralDiagnosticsSnapshot()
    {
        using var workspace = TemporaryDirectory.Create();
        using var storage = TemporaryDirectory.Create();

        await _session.Dispatch(async () =>
        {
            var diagnosticSession = new TaskTruthDiagnosticTestSession();
            var window = new TaskTruthDiagnosticTestWindow(new DebugHostSettings(workspace.Path, storage.Path, AutosaveEnabled: false) { AutoStartEnabled = false }, diagnosticSession);
            window.Show();
            await Task.Delay(50);
            await window.StartControlForDiagnosticsAsync();
            await Task.Delay(50);

            var snapshot = await window.CaptureTaskTruthDiagnosticsAsync("copy", 300, CancellationToken.None);
            var json = JsonSerializer.Serialize(snapshot, new JsonSerializerOptions(JsonSerializerDefaults.Web) { WriteIndented = true });

            Assert.DoesNotContain("SECRET_PROMPT_TASK_TRUTH_CANARY", json, StringComparison.Ordinal);
            Assert.DoesNotContain("SECRET_OUTPUT_TASK_TRUTH_CANARY", json, StringComparison.Ordinal);
            Assert.DoesNotContain("SECRET_TOOL_INPUT_TASK_TRUTH_CANARY", json, StringComparison.Ordinal);
            Assert.DoesNotContain("C:\\repo\\secret-task-truth.txt", json, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("secret-task-truth.txt", json, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("raw-session-task-truth-secret", json, StringComparison.Ordinal);
            Assert.DoesNotContain("raw-message-task-truth-secret", json, StringComparison.Ordinal);
            Assert.DoesNotContain("raw-call-task-truth-secret", json, StringComparison.Ordinal);
            Assert.DoesNotContain("raw-child-task-truth-secret", json, StringComparison.Ordinal);
            Assert.DoesNotContain("SECRET_TITLE_TASK_TRUTH_CANARY", json, StringComparison.Ordinal);
            Assert.DoesNotContain("SECRET_SUMMARY_TASK_TRUTH_CANARY", json, StringComparison.Ordinal);
            Assert.DoesNotContain("SECRET_STATUS_TEXT_TASK_TRUTH_CANARY", json, StringComparison.Ordinal);
            Assert.DoesNotContain("SECRET_EXCEPTION_TEXT_TASK_TRUTH_CANARY", json, StringComparison.Ordinal);
            Assert.DoesNotContain("SECRET_DIAGNOSTIC_KEY_TASK_TRUTH_CANARY", json, StringComparison.Ordinal);
            Assert.DoesNotContain("SECRET_DIAGNOSTIC_VALUE_TASK_TRUTH_CANARY", json, StringComparison.Ordinal);
            Assert.DoesNotContain("SECRET_PROVIDER_TASK_TRUTH_CANARY", json, StringComparison.Ordinal);
            Assert.DoesNotContain("SECRET_MODEL_TASK_TRUTH_CANARY", json, StringComparison.Ordinal);
            Assert.DoesNotContain("SECRET_AGENT_TASK_TRUTH_CANARY", json, StringComparison.Ordinal);
            Assert.DoesNotContain("AgentSessionViewDiagnosticSnapshot", json, StringComparison.Ordinal);
            Assert.DoesNotContain("DebugHostDiagnosticSnapshot", json, StringComparison.Ordinal);
            Assert.Contains("message:", json, StringComparison.Ordinal);
            Assert.Contains("toolCall:", json, StringComparison.Ordinal);
            Assert.Contains("childSession:", json, StringComparison.Ordinal);

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    private static DebugHostDiagnosticSnapshot CreateDiagnosticSnapshot(DebugHostDiagnosticsRequest request)
    {
        var redaction = new DebugHostDiagnosticsRedaction(request.IncludeText, request.MaxTextChars, request.IncludeToolInputs, request.IncludePaths, request.IncludeRawPayload);
        return new DebugHostDiagnosticSnapshot(
            new DebugHostDiagnosticsHealth("TurnInlay.DebugHost.Diagnostics", "test", DateTimeOffset.UtcNow, "ses-test", Environment.ProcessId, true),
            new DebugHostDiagnosticsConfig(true, "127.0.0.1", 0, "provided", ["/debug/health"], redaction),
            new DebugHostDiagnosticsState("ses-test", "ses-test", null, true, null, true, false, false, 0, 0, "Ready", "Navigation", Array.Empty<string>()),
            new AgentSessionViewDiagnosticSnapshot(DateTimeOffset.UtcNow, new TurnInlaySessionDiagnosticSummary("ses-test", null, TurnInlaySessionState.Ready, "Ready", false, false, null, 0, 0, false, false, false, null, null, null, null, null), Array.Empty<TurnInlayMessageDiagnosticView>(), TurnInlayProjectionDiagnosticSnapshot.Empty, TurnInlayRuntimeDiagnosticView.Empty, Array.Empty<AgentSessionViewSyncDiagnosticEvent>(), Array.Empty<AgentSessionViewPresentationDiagnosticEvent>(), Array.Empty<AgentSessionViewTranscriptScrollDiagnosticEvent>()),
            redaction);
    }

    private static TurnInlayTaskTruthDiagnosticSnapshot CreateTaskTruthSnapshot(string trigger, int historyLimit = 300)
    {
        var tokens = new TurnInlayTaskTruthDiagnosticTokenMap();
        var context = new TurnInlayTaskTruthDiagnosticCaptureContext(trigger, "test.task-truth", historyLimit, tokens);
        var session = new TaskTruthDiagnosticTestSession();
        var view = new TurnInlayTaskTruthViewProjectionFacts(Array.Empty<TurnInlayTaskTruthActiveChipFact>(), Array.Empty<TurnInlayTaskTruthTaskDetailFact>());
        return TurnInlayTaskTruthDiagnosticSnapshotBuilder.Build(session, session.ChildTaskLifecycles, Array.Empty<TurnInlaySessionBoundTask>(), view, context, 1);
    }

    private static Task<HttpResponseMessage> SendAuthorizedAsync(HttpClient client, Uri endpoint, string relativePath)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, new Uri(endpoint, relativePath));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", "test-token");
        return client.SendAsync(request);
    }

    private sealed class TemporaryDirectory : IDisposable
    {
        public string Path { get; } = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"turninlay-debug-task-truth-{Guid.NewGuid():N}");

        private TemporaryDirectory()
        {
            Directory.CreateDirectory(Path);
        }

        public static TemporaryDirectory Create()
        {
            return new TemporaryDirectory();
        }

        public void Dispose()
        {
            try
            {
                if (Directory.Exists(Path))
                {
                    Directory.Delete(Path, recursive: true);
                }
            }
            catch
            {
            }
        }
    }

    private sealed class TaskTruthDiagnosticTestWindow : MainWindow
    {
        private readonly TaskTruthDiagnosticTestSession _session;

        public TaskTruthDiagnosticTestWindow(DebugHostSettings settings, TaskTruthDiagnosticTestSession session)
            : base(settings)
        {
            _session = session;
        }

        public async Task StartControlForDiagnosticsAsync()
        {
            await StartControlAsync();
            await Dispatcher.UIThread.InvokeAsync(static () => { }, DispatcherPriority.SystemIdle);
            await Assert.IsType<AgentSessionViewViewModel>(ControlSurface.DataContext).DrainRenderOperationsAsync();
            await Dispatcher.UIThread.InvokeAsync(static () => { }, DispatcherPriority.Background);
        }

        protected override Task StartControlAsync()
        {
            ControlSurface.Session = _session;
            return Task.CompletedTask;
        }
    }

    private sealed class TaskTruthDiagnosticTestSession : ITurnInlaySession, ITurnInlayChildTaskLifecycleSession
    {
        public TurnInlayTranscriptInput CaptureTranscriptInput() => new(SessionId, Messages, State, Capabilities) { ChildTasks = ChildTaskLifecycles };
        public string? ExecutionDirectory => null;

        private static readonly DateTimeOffset Now = DateTimeOffset.UtcNow;
        private readonly bool _includeAmbiguousAcceptedChild;
        private readonly bool _verifiedReceiptOnly;
        private readonly string _projectionMode;
        private readonly bool _duplicateTaskSource;
        private readonly TurnInlaySessionReference _acceptedChild = new(
            "raw-child-task-truth-secret",
            "raw-session-task-truth-secret",
            "SECRET_TITLE_TASK_TRUTH_CANARY",
            "SECRET_SUMMARY_TASK_TRUTH_CANARY",
            "SECRET_AGENT_TASK_TRUTH_CANARY",
            new TurnInlayModelSelection("SECRET_PROVIDER_TASK_TRUTH_CANARY", "SECRET_MODEL_TASK_TRUTH_CANARY", "low"),
            "raw-message-task-truth-secret",
            "raw-call-task-truth-secret");
        private readonly TurnInlaySessionReference _statusMismatchChild = new(
            "raw-child-status-secret",
            "raw-session-task-truth-secret",
            "SECRET_TITLE_TASK_TRUTH_CANARY",
            "SECRET_SUMMARY_TASK_TRUTH_CANARY",
            "SECRET_AGENT_TASK_TRUTH_CANARY",
            null,
            "raw-message-status-secret",
            "raw-call-status-secret");
        private readonly TurnInlaySessionReference _orphanChild = new(
            "raw-child-orphan-secret",
            "raw-session-task-truth-secret",
            "SECRET_TITLE_TASK_TRUTH_CANARY",
            "SECRET_SUMMARY_TASK_TRUTH_CANARY",
            "SECRET_AGENT_TASK_TRUTH_CANARY",
            null,
            null,
            null);
        private readonly TurnInlaySessionReference _ambiguousAcceptedChild = new(
            "raw-child-ambiguous-secret",
            "raw-session-task-truth-secret",
            "SECRET_TITLE_TASK_TRUTH_CANARY",
            "SECRET_SUMMARY_TASK_TRUTH_CANARY",
            "SECRET_AGENT_TASK_TRUTH_CANARY",
            null,
            "raw-message-task-truth-secret",
            "raw-call-task-truth-secret");

        public TaskTruthDiagnosticTestSession(
            bool includeAmbiguousAcceptedChild = false,
            bool verifiedReceiptOnly = false,
            string projectionMode = "default",
            bool duplicateTaskSource = false)
        {
            _includeAmbiguousAcceptedChild = includeAmbiguousAcceptedChild;
            _verifiedReceiptOnly = verifiedReceiptOnly;
            _projectionMode = projectionMode;
            _duplicateTaskSource = duplicateTaskSource;
        }

        public string SessionId => "raw-session-task-truth-secret";

        public string? Title => "SECRET_TITLE_TASK_TRUTH_CANARY";

        public TurnInlaySessionState State => TurnInlaySessionState.Ready;

        public string StatusText => "SECRET_STATUS_TEXT_TASK_TRUTH_CANARY";

        public bool IsBusy => true;

        public bool CanCancel => true;

        public string? LastError => "SECRET_EXCEPTION_TEXT_TASK_TRUTH_CANARY";

        public IReadOnlyList<TurnInlayMessage> Messages =>
        [
            new TurnInlayMessage(
                "raw-message-user-task-truth-secret",
                TurnInlayMessageRole.User,
                Now,
                [new TurnInlayTextMessagePart("SECRET_PROMPT_TASK_TRUTH_CANARY"), new TurnInlayFileMessagePart("C:\\repo\\secret-task-truth.txt", "text/plain", "secret-task-truth.txt")],
                new TurnInlayMessageMetadata(null, null),
                [new TurnInlayDiagnosticItem("SECRET_DIAGNOSTIC_KEY_TASK_TRUTH_CANARY", "SECRET_DIAGNOSTIC_VALUE_TASK_TRUTH_CANARY")],
                TurnInlayMessageActionAvailability.None),
            new TurnInlayMessage(
                "raw-message-task-truth-secret",
                TurnInlayMessageRole.Assistant,
                Now.AddSeconds(1),
                CreatePrimaryTaskParts(),
                new TurnInlayMessageMetadata(null, "SECRET_AGENT_TASK_TRUTH_CANARY"),
                Array.Empty<TurnInlayDiagnosticItem>(),
                TurnInlayMessageActionAvailability.None),
            new TurnInlayMessage(
                "raw-message-status-secret",
                TurnInlayMessageRole.Assistant,
                Now.AddSeconds(2),
                [new TurnInlayToolMessagePart("raw-call-status-secret", "task", TurnInlayToolStatus.Running, "SECRET_TITLE_TASK_TRUTH_CANARY", "SECRET_OUTPUT_TASK_TRUTH_CANARY", null)],
                new TurnInlayMessageMetadata(null, null),
                Array.Empty<TurnInlayDiagnosticItem>(),
                TurnInlayMessageActionAvailability.None),
        ];

        private IReadOnlyList<TurnInlayMessagePart> CreatePrimaryTaskParts()
        {
            var part = new TurnInlayToolMessagePart(
                "raw-call-task-truth-secret",
                "task",
                _verifiedReceiptOnly ? TurnInlayToolStatus.Completed : TurnInlayToolStatus.Running,
                "SECRET_TITLE_TASK_TRUTH_CANARY",
                "SECRET_OUTPUT_TASK_TRUTH_CANARY",
                null)
            {
                Input = "SECRET_TOOL_INPUT_TASK_TRUTH_CANARY",
                PresentationFacts = new TurnInlayToolPresentationFacts
                {
                    TaskInputClassification = TurnInlayTaskInputClassification.Fresh,
                },
            };
            return _duplicateTaskSource
                ? [part, part with { Title = "duplicate" }]
                : [part];
        }

        public IReadOnlyList<TurnInlayToolActivity> ToolActivities =>
        [
            new TurnInlayToolActivity("raw-call-task-truth-secret", "task", TurnInlayToolStatus.Running, "SECRET_TITLE_TASK_TRUTH_CANARY", "SECRET_SUMMARY_TASK_TRUTH_CANARY", Now.AddSeconds(1)),
            new TurnInlayToolActivity("raw-call-fallback-secret", "task", TurnInlayToolStatus.Running, "SECRET_TITLE_TASK_TRUTH_CANARY", "SECRET_SUMMARY_TASK_TRUTH_CANARY", Now.AddSeconds(3)),
        ];

        public TurnInlayApprovalRequest? PendingApproval => null;

        public TurnInlayQuestionRequest? PendingQuestion => null;

        public TurnInlaySessionCapabilities Capabilities => new()
        {
            SupportsChildSessions = true,
            SupportsTaskProgress = true,
            CurrentModel = new TurnInlayModelSelection("SECRET_PROVIDER_TASK_TRUTH_CANARY", "SECRET_MODEL_TASK_TRUTH_CANARY", "low"),
            CurrentAgent = "SECRET_AGENT_TASK_TRUTH_CANARY",
            ChildSessions = _verifiedReceiptOnly
                ? []
                : _includeAmbiguousAcceptedChild
                    ? [_acceptedChild, _statusMismatchChild, _orphanChild, _ambiguousAcceptedChild]
                    : [_acceptedChild, _statusMismatchChild, _orphanChild],
        };

        public IReadOnlyList<TurnInlayChildTaskLifecycle> ChildTaskLifecycles =>
            _verifiedReceiptOnly
                ?
                [
                    new TurnInlayChildTaskLifecycle(
                        new TurnInlaySessionReference(string.Empty, SessionId, null, null, null, null, "raw-message-task-truth-secret", "raw-call-task-truth-secret"),
                        SessionId,
                        "raw-message-task-truth-secret",
                        "raw-call-task-truth-secret",
                        TurnInlayToolStatus.Completed,
                        Now.AddSeconds(1))
                    {
                        Authority = TurnInlayTaskBindingAuthority.VerifiedCompletedReceipt,
                        OriginAgent = "general",
                        OriginAgentProvenance = TurnInlayTaskOriginAgentProvenance.Valid,
                        OriginBackground = false,
                        InputClassification = TurnInlayTaskInputClassification.Fresh,
                    },
                ]
                : _includeAmbiguousAcceptedChild
                ? [
                    CreateExactLifecycle(_acceptedChild, "raw-message-task-truth-secret", "raw-call-task-truth-secret", TurnInlayToolStatus.Running, Now.AddSeconds(1)),
                    CreateExactLifecycle(_ambiguousAcceptedChild, "raw-message-task-truth-secret", "raw-call-task-truth-secret", TurnInlayToolStatus.Running, Now.AddSeconds(2)),
                    CreateExactLifecycle(_statusMismatchChild, "raw-message-status-secret", "raw-call-status-secret", TurnInlayToolStatus.Completed, Now.AddSeconds(3)),
                ]
                : [
                    CreateExactLifecycle(_acceptedChild, "raw-message-task-truth-secret", "raw-call-task-truth-secret", TurnInlayToolStatus.Running, Now.AddSeconds(1)),
                    CreateExactLifecycle(_statusMismatchChild, "raw-message-status-secret", "raw-call-status-secret", TurnInlayToolStatus.Completed, Now.AddSeconds(2)),
                ];

        private TurnInlayChildTaskLifecycle CreateExactLifecycle(
            TurnInlaySessionReference child,
            string sourceMessageId,
            string toolCallId,
            TurnInlayToolStatus status,
            DateTimeOffset timestamp)
        {
            var lifecycle = new TurnInlayChildTaskLifecycle(child, SessionId, sourceMessageId, toolCallId, status, timestamp)
            {
                Authority = TurnInlayTaskBindingAuthority.ExactLiveOrigin,
                OriginAgent = "general",
                OriginBackground = false,
                InputClassification = TurnInlayTaskInputClassification.Fresh,
            };
            return _projectionMode switch
            {
                "inferred" => lifecycle with { Authority = TurnInlayTaskBindingAuthority.Inferred },
                "background" => lifecycle with { OriginBackground = true },
                "origin-malformed" => lifecycle with { OriginAgentProvenance = TurnInlayTaskOriginAgentProvenance.Malformed },
                "input-malformed" => lifecycle with { InputAgentProvenance = TurnInlayTaskInputAgentProvenance.Malformed },
                "input-provenance-mismatch" => lifecycle with { InputAgentProvenance = TurnInlayTaskInputAgentProvenance.Valid },
                "classification-conflict" => lifecycle with { InputClassification = TurnInlayTaskInputClassification.Supplied },
                _ => lifecycle,
            };
        }

        public event EventHandler<TurnInlaySessionChangedEventArgs>? Changed
        {
            add { }
            remove { }
        }

        public Task InitializeAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task SubmitAsync(string text, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task CancelAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task RetryLastTurnAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task SetModelAsync(TurnInlayModelSelection selection, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task SetVariantAsync(string? variant, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task RespondToApprovalAsync(TurnInlayApprovalDecision decision, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task RespondToQuestionAsync(TurnInlayQuestionResponse response, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task RejectQuestionAsync(string requestId, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
