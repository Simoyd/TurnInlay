using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace TurnInlay.Runtime.Tests;

public sealed partial class NativeArtifactTests
{
    [Fact, Trait("Speed", "Slow"), Trait("Risk", "RuntimeSidecar")]
    public async Task NativeArtifactDirectPermissionsFormsAndActionsUseNativeAuthority()
    {
        using var isolation = new NativeArtifactEnvironment();
        Assert.False(string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("TURNINLAY_RUNTIME_ASSET_ROOT")));
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        var root = Path.Combine(Path.GetTempPath(), "turninlay-native-direct-" + Guid.NewGuid().ToString("N"));
        var workspace = Directory.CreateDirectory(Path.Combine(root, "workspace")).FullName;
        var profile = Directory.CreateDirectory(Path.Combine(root, "profile")).FullName;
        try
        {
            var leases = new RecordingLeaseProvider();
            await using var session = new TurnInlayRuntimeSession(new()
            {
                WorkspacePath = workspace, PrivateSidecarStateRoot = profile, CreateSessionOnStart = true,
                RestoreLatestAutosaveOnStart = false, PureMode = true,
            }, null, sidecarLeaseProvider: leases);
            await session.InitializeAsync(deadline.Token);
            using var client = new HttpClient { BaseAddress = leases.Leases[0].Endpoint };
            TurnInlaySidecarConnectionSecurity.ApplyAuthorization(client, leases.Leases[0].Credentials);
            var path = "/api/session/" + session.SessionId;
            async Task<JsonNode?> Send(HttpMethod method, string route, object? body = null)
            {
                using var request = new HttpRequestMessage(method, route) { Content = body is null ? null : JsonContent.Create(body) };
                using var response = await client.SendAsync(request, deadline.Token);
                Assert.True(response.IsSuccessStatusCode, $"Native fixture request failed: {method} {route} ({(int)response.StatusCode})");
                return response.StatusCode == HttpStatusCode.NoContent ? null : JsonNode.Parse(await response.Content.ReadAsStringAsync(deadline.Token));
            }
            await Send(HttpMethod.Patch, path, new { permissions = new[] { new { action = "fixture_action", resource = "*", effect = "ask" },
                new { action = "fixture_host_policy", resource = "*", effect = "allow" } } });
            foreach (var reply in new[] { TurnInlayApprovalReply.Once, TurnInlayApprovalReply.Reject, TurnInlayApprovalReply.Always })
            {
                var id = "per_" + reply.ToString().ToLowerInvariant();
                await UntilAsync(session, () => session.PendingApproval?.RequestId == id, async () =>
                {
                    var created = await Send(HttpMethod.Post, path + "/permission", new { id, action = "fixture_action", resources = new[] { "fixture-resource" }, save = new[] { "fixture-resource" } });
                    Assert.Equal("ask", created!["data"]!["effect"]!.GetValue<string>());
                }, deadline.Token);
                await session.RespondToApprovalAsync(new(id, reply), deadline.Token);
                Assert.Null(session.PendingApproval);
                Assert.Equal(reply, session.ApprovalHistory.Single(record => record.RequestId == id).Reply);
                await Assert.ThrowsAsync<InvalidOperationException>(() => session.RespondToApprovalAsync(new(id, reply), deadline.Token));
            }
            var info = await Send(HttpMethod.Get, path);
            Assert.DoesNotContain(info!["data"]!["permissions"]!.AsArray(), rule => rule!["effect"]!.GetValue<string>() == "allow" && rule["resource"]!.GetValue<string>() == "fixture-resource");
            // A sibling at the same native project reuses Always without a session override.
            var siblingId = TurnInlayRuntimeSession.CreateId("ses_");
            await Send(HttpMethod.Post, "/api/session", new { id = siblingId, location = new { directory = workspace }, permissions = new[] { new { action = "fixture_action", resource = "*", effect = "ask" } } });
            var siblingPermission = await Send(HttpMethod.Post, "/api/session/" + siblingId + "/permission", new { id = "per_sibling", action = "fixture_action", resources = new[] { "fixture-resource" } });
            Assert.Equal("allow", siblingPermission!["data"]!["effect"]!.GetValue<string>());

            foreach (var cancel in new[] { false, true })
            {
                var id = cancel ? "frm_cancel" : "frm_answer";
                await UntilAsync(session, () => session.PendingQuestion?.RequestId == id, async () =>
                    await Send(HttpMethod.Post, path + "/form", new { id, title = "Fixture form", fields = new[] { new { key = "choice", type = "string", required = true,
                        options = new[] { new { value = "other-value", label = "Display value" }, new { value = "native-value", label = "Display value" },
                            new { value = "collision-value", label = "native-value" } } } } }), deadline.Token);
                if (cancel) await session.RejectQuestionAsync(id, deadline.Token);
                else
                {
                    var choices = Assert.Single(session.PendingQuestion!.Questions).Options;
                    Assert.Equal(new[] { "other-value", "native-value", "collision-value" }, choices.Select(option => option.Value));
                    await session.RespondToQuestionAsync(new(id, [[choices[1].Value]]), deadline.Token);
                }
                var detail = await Send(HttpMethod.Get, path + "/form/" + id);
                Assert.Equal(cancel ? "cancelled" : "answered", detail!["data"]!["state"]!["status"]!.GetValue<string>());
                if (!cancel) Assert.Equal("native-value", detail["data"]!["state"]!["answer"]!["choice"]!.GetValue<string>());
                Assert.Null(session.PendingQuestion);
            }
            await session.AppendVisibleContextAsync(new("source for actions"), deadline.Token);
            await using (var attached = new TurnInlayRuntimeSession(new()
            {
                WorkspacePath = workspace, PrivateSidecarStateRoot = profile, ExistingSessionId = session.SessionId,
                RestoreLatestAutosaveOnStart = false, PureMode = true,
            }))
            {
                await attached.InitializeAsync(deadline.Token);
                await AssertNativeProjectGrantAsync(client, attached.SessionId, "fixture_action", "fixture-resource", deadline.Token, true);
            }
            var source = session.Messages.Single(message => message.Role == TurnInlayMessageRole.User).Id;
            var fork = await session.ExecuteRuntimeActionAsync(new TurnInlayRuntimeActionInvocation(TurnInlayRuntimeActionKind.Fork) { SourceMessageId = source }, deadline.Token);
            Assert.NotNull(fork.SessionReference);
            Assert.NotEqual(session.SessionId, fork.SessionReference.SessionId);
            await UntilAsync(session, () => !Texts(session.Messages).Contains("source for actions"), async () =>
                await session.ExecuteRuntimeActionAsync(new TurnInlayRuntimeActionInvocation(TurnInlayRuntimeActionKind.Undo) { SourceMessageId = source }, deadline.Token), deadline.Token);
            await UntilAsync(session, () => Texts(session.Messages).Contains("source for actions"), async () =>
                await session.ExecuteRuntimeActionAsync(TurnInlayRuntimeActionKind.Redo, deadline.Token), deadline.Token);
            Assert.Contains("source for actions", Texts(session.Messages));
            await UntilAsync(session, () => session.Messages.SelectMany(message => message.Parts.OfType<TurnInlayToolMessagePart>()).Any(tool => tool.Summary?.Contains("native-shell-fixture", StringComparison.Ordinal) == true),
                () => session.ExecuteShellCommandAsync(new("printf native-shell-fixture"), deadline.Token), deadline.Token);
        }
        finally { Directory.Delete(root, true); }
    }

    [Fact, Trait("Speed", "Slow"), Trait("Risk", "RuntimeSidecar")]
    public async Task NativeArtifactHeldStopFollowupSuccessorAndLazyResetShareProcess()
    {
        using var isolation = new NativeArtifactEnvironment();
        Assert.False(string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("TURNINLAY_RUNTIME_ASSET_ROOT")));
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        var root = Path.Combine(Path.GetTempPath(), "turninlay-native-stop-" + Guid.NewGuid().ToString("N"));
        var workspace = Directory.CreateDirectory(Path.Combine(root, "workspace")).FullName;
        var otherWorkspace = Directory.CreateDirectory(Path.Combine(root, "other")).FullName;
        var profile = Directory.CreateDirectory(Path.Combine(root, "profile")).FullName;
        await using var provider = new ScriptedNativeProvider();
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var held = 0;
        provider.BeforeReply = async (body, token) =>
        {
            if (body.Contains("held fixture prompt", StringComparison.Ordinal) && !body.Contains("Reply with only the title.", StringComparison.Ordinal)
                && Interlocked.CompareExchange(ref held, 1, 0) == 0)
            {
                entered.TrySetResult();
                await release.Task.WaitAsync(token);
            }
        };
        try
        {
            Directory.CreateDirectory(Path.Combine(profile, "config"));
            await File.WriteAllTextAsync(Path.Combine(profile, "config", "opencode.json"), JsonSerializer.Serialize(new
            {
                model = "native-fixture/probe-model",
                providers = new Dictionary<string, object> { ["native-fixture"] = new
                {
                    name = "Native fixture", package = "@opencode/ai/providers/openai-compatible",
                    settings = new { apiKey = "fixture-only", baseURL = provider.Url + "v1" },
                    models = new Dictionary<string, object> { ["probe-model"] = new { name = "Probe", limit = new { context = 64000, output = 4096 } } },
                } },
            }), deadline.Token);
            var leases = new RecordingLeaseProvider();
            TurnInlayRuntimeSession Create(string directory) => new(new()
            {
                WorkspacePath = directory, PrivateSidecarStateRoot = profile, CreateSessionOnStart = false,
                RestoreLatestAutosaveOnStart = false, PureMode = true, PreferredModel = new("native-fixture", "probe-model"),
            }, null, sidecarLeaseProvider: leases);
            var starts = TurnInlaySharedSidecarLeaseManager.Shared.StartedProcessCount;
            await using var session = Create(workspace);
            await using var sibling = Create(workspace);
            await using var other = Create(otherWorkspace);
            await session.InitializeAsync(deadline.Token);
            await sibling.InitializeAsync(deadline.Token);
            await other.InitializeAsync(deadline.Token);
            Assert.Equal(starts + 1, TurnInlaySharedSidecarLeaseManager.Shared.StartedProcessCount);
            Assert.All(leases.Leases, lease => Assert.Same(leases.Leases[0].GlobalEventHub, lease.GlobalEventHub));
            Assert.Empty(session.SessionId);
            await session.SubmitAsync("held fixture prompt", deadline.Token);
            await entered.Task.WaitAsync(deadline.Token);
            await UntilAsync(session, () => session.PendingInputs.Count == 2, async () =>
            {
                await session.SubmitActiveRunPromptAsync(new("same followup", []) { Delivery = TurnInlayPromptDelivery.Queue }, deadline.Token);
                await session.SubmitActiveRunPromptAsync(new("same followup", []) { Delivery = TurnInlayPromptDelivery.Queue }, deadline.Token);
            }, deadline.Token);
            Assert.Equal(2, session.PendingInputs.Select(input => input.Id).Distinct().Count());
            await UntilAsync(session, () => session.State == TurnInlaySessionState.Ready && session.PendingInputs.Count == 2,
                () => session.CancelAsync(deadline.Token), deadline.Token);
            Assert.DoesNotContain("native fixture reply", Texts(session.Messages));
            Assert.Equal(2, session.Messages.Count(message => Texts([message]).Contains("same followup") && message.Metadata.PendingInput is not null));
            Assert.DoesNotContain(session.Messages, message => message.AvailableActions.HasFlag(TurnInlayMessageActionAvailability.Retry));
            release.TrySetResult();
            await UntilAsync(session, () => session.State == TurnInlaySessionState.Ready && Texts(session.Messages).Contains("native fixture reply"),
                () => session.SubmitAsync("independent successor", deadline.Token), deadline.Token);
            var oldId = session.SessionId;
            await session.StartNewConversationAsync(deadline.Token);
            Assert.Empty(session.SessionId);
            Assert.Empty(session.Messages);
            Assert.Single(await sibling.ListSessionsAsync(cancellationToken: deadline.Token));
            Assert.Empty(await other.ListSessionsAsync(cancellationToken: deadline.Token));
            await UntilAsync(session, () => session.State == TurnInlaySessionState.Ready && Texts(session.Messages).Contains("native fixture reply"),
                () => session.SubmitAsync("first actual submission after reset", deadline.Token), deadline.Token);
            Assert.NotEqual(oldId, session.SessionId);
            Assert.DoesNotContain(session.Messages, message => message.AvailableActions.HasFlag(TurnInlayMessageActionAvailability.Retry));
            Assert.Equal(2, (await sibling.ListSessionsAsync(cancellationToken: deadline.Token)).Count);
            await session.DisposeAsync();
            await UntilAsync(sibling, () => sibling.State == TurnInlaySessionState.Ready && Texts(sibling.Messages).Contains("native fixture reply"),
                () => sibling.SubmitAsync("sibling survives", deadline.Token), deadline.Token);
            Assert.NotEqual(oldId, sibling.SessionId);
            Assert.Equal(starts + 1, TurnInlaySharedSidecarLeaseManager.Shared.StartedProcessCount);
            Assert.Empty(other.Messages);
            Assert.Empty(other.SessionId);
        }
        finally { release.TrySetResult(); Directory.Delete(root, recursive: true); }
    }

    [Fact, Trait("Speed", "Slow"), Trait("Risk", "RuntimeSidecar")]
    public async Task NativeArtifactStopDrainsSteerAndControlButParksQueuedInput()
    {
        using var isolation = new NativeArtifactEnvironment();
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        var root = Path.Combine(Path.GetTempPath(), "turninlay-native-stop-steer-" + Guid.NewGuid().ToString("N"));
        var workspace = Directory.CreateDirectory(Path.Combine(root, "workspace")).FullName;
        var profile = Directory.CreateDirectory(Path.Combine(root, "profile")).FullName;
        await using var provider = new ScriptedNativeProvider();
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var held = 0;
        provider.BeforeReply = async (body, token) =>
        {
            if (IsPolicyModelCall(body) && Interlocked.CompareExchange(ref held, 1, 0) == 0)
            {
                entered.TrySetResult();
                await release.Task.WaitAsync(token);
            }
        };
        try
        {
            await WriteCompactionPolicyAsync(profile, provider, true, false, deadline.Token);
            var leases = new RecordingLeaseProvider();
            await using var session = new TurnInlayRuntimeSession(new()
            {
                WorkspacePath = workspace, PrivateSidecarStateRoot = profile, CreateSessionOnStart = true,
                RestoreLatestAutosaveOnStart = false, PureMode = true, PreferredModel = new("native-fixture", "probe-model"),
            }, null, sidecarLeaseProvider: leases);
            await session.InitializeAsync(deadline.Token);
            using var client = PolicyClient(leases);
            await session.SubmitAsync("held stop boundary", deadline.Token);
            await entered.Task.WaitAsync(deadline.Token);
            // Hold execution while work accumulates; Stop must resume only the eligible successor.
            using (var compact = await client.PostAsJsonAsync($"/api/session/{session.SessionId}/compact", new { delivery = "steer" }, deadline.Token))
                compact.EnsureSuccessStatusCode();
            using (var steer = await client.PostAsJsonAsync($"/api/session/{session.SessionId}/prompt", new { text = "eligible-steer", delivery = "steer", resume = false }, deadline.Token))
                steer.EnsureSuccessStatusCode();
            await session.SubmitActiveRunPromptAsync(new("parked-next-input", []) { Delivery = TurnInlayPromptDelivery.Queue }, deadline.Token);
            await UntilAsync(session, () => session.State == TurnInlaySessionState.Ready
                && session.TranscriptBaseline.Regions.Count == 1
                && Texts(session.Messages).Contains("native fixture reply") && session.PendingInputs.Count == 1, async () =>
            {
                await session.CancelAsync(deadline.Token);
                release.TrySetResult();
            }, deadline.Token);
            Assert.Contains("parked-next-input", Texts(session.Messages.Where(message => message.Metadata.PendingInput is not null)));
            var successor = provider.Bodies.Where(IsPolicyModelCall).Last();
            Assert.Contains("eligible-steer", successor);
            Assert.DoesNotContain("parked-next-input", successor);
        }
        finally { release.TrySetResult(); Directory.Delete(root, true); }
    }

    private static async Task AssertNativeProjectGrantAsync(HttpClient client, string owner, string action, string resource,
        CancellationToken token, bool hostPolicy = false)
    {
        async Task<JsonNode> Post(string path, object body)
        {
            using var response = await client.PostAsJsonAsync(path, body, token);
            Assert.True(response.IsSuccessStatusCode, $"Permission inheritance fixture failed: {path} ({(int)response.StatusCode})");
            return (await response.Content.ReadFromJsonAsync<JsonObject>(token))!["data"]!;
        }
        async Task Check(string id, string expected, string permission, string target)
        {
            var request = "per_" + Guid.NewGuid().ToString("N");
            var result = await Post($"/api/session/{id}/permission", new { id = request, action = permission, resources = new[] { target } });
            Assert.Equal(expected, result["effect"]!.GetValue<string>());
            if (expected == "ask")
            {
                using var reply = await client.PostAsJsonAsync($"/api/session/{id}/permission/{request}/reply", new { decision = "reject" }, token);
                Assert.True(reply.IsSuccessStatusCode);
            }
        }
        var info = (await client.GetFromJsonAsync<JsonObject>($"/api/session/{owner}", token))!["data"]!;
        Assert.DoesNotContain(info["permissions"]?.AsArray() ?? [], rule => rule?["action"]?.ToString() == action && rule?["effect"]?.ToString() == "allow");
        await Check(owner, "allow", action, resource);
        var childBody = new JsonObject { ["parentID"] = owner };
        if (info["agent"] is { } agent) childBody["agent"] = agent.DeepClone();
        var child = await Post("/api/session", childBody);
        var fork = await Post($"/api/session/{owner}/fork", new { });
        foreach (var derived in new[] { child, fork })
        {
            var id = derived["id"]!.GetValue<string>();
            await Check(id, "allow", action, resource);
            if (hostPolicy) await Check(id, "allow", "fixture_host_policy", "host-resource");
        }
        await Check(owner, "allow", action, resource);
    }

    private sealed class RecordingLeaseProvider : ITurnInlaySidecarLeaseProvider
    {
        public List<TurnInlaySidecarLease> Leases { get; } = [];
        public async Task<TurnInlaySidecarLease> AcquireAsync(TurnInlaySidecarLeaseRequest request, CancellationToken token)
        {
            var lease = await TurnInlaySharedSidecarLeaseManager.Shared.AcquireAsync(request, token);
            Leases.Add(lease);
            return lease;
        }
    }

    [Fact, Trait("Speed", "Slow"), Trait("Risk", "RuntimeSidecar")]
    public async Task NativeArtifactCreatesStreamsContextAndRecallsCompactedHistory()
    {
        using var isolation = new NativeArtifactEnvironment();
        // Fail closed on missing selected artifact; never substitute an ambient/source sidecar.
        Assert.False(string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("TURNINLAY_RUNTIME_ASSET_ROOT")));
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        var root = Path.Combine(Path.GetTempPath(), "turninlay-native-test-" + Guid.NewGuid().ToString("N"));
        var workspace = Directory.CreateDirectory(Path.Combine(root, "workspace")).FullName;
        var profile = Directory.CreateDirectory(Path.Combine(root, "profile")).FullName;
        await using var provider = new ScriptedNativeProvider();
        try
        {
            Directory.CreateDirectory(Path.Combine(profile, "config"));
            await File.WriteAllTextAsync(Path.Combine(profile, "config", "opencode.json"), JsonSerializer.Serialize(new
            {
                model = "native-fixture/probe-model",
                providers = new Dictionary<string, object>
                {
                    ["native-fixture"] = new
                    {
                        name = "Native fixture", package = "@opencode/ai/providers/openai-compatible",
                        settings = new { apiKey = "fixture-only", baseURL = provider.Url + "v1" },
                        models = new Dictionary<string, object>
                        {
                            ["probe-model"] = new { name = "Probe", limit = new { context = 64000, output = 4096 } },
                        },
                    },
                },
            }), deadline.Token);
            var leases = new RecordingLeaseProvider();
            await using var session = new TurnInlayRuntimeSession(new()
            {
                WorkspacePath = workspace, PrivateSidecarStateRoot = profile,
                CreateSessionOnStart = true, RestoreLatestAutosaveOnStart = false, PureMode = true,
                PreferredModel = new("native-fixture", "probe-model"),
            }, null, sidecarLeaseProvider: leases);
            await session.InitializeAsync(deadline.Token);
            Assert.Equal(TurnInlaySessionState.Ready, session.State);
            Assert.Contains(await session.ListSessionsAsync(cancellationToken: deadline.Token), s => s.Reference.SessionId == session.SessionId);
            await UntilAsync(session, () => session.Capabilities.AvailableModels.Any(m => m.ProviderId == "native-fixture" && m.ModelId == "probe-model")
                    && session.Capabilities.AvailableAgents.Count > 0,
                () => Task.CompletedTask, deadline.Token);
            Assert.Contains(session.Capabilities.AvailableModels, m => m.ProviderId == "native-fixture" && m.ModelId == "probe-model");
            Assert.NotEmpty(session.Capabilities.AvailableAgents);

            var before = provider.Bodies.Count;
            await session.AppendVisibleContextAsync(new("visible fixture context"), deadline.Token);
            Assert.Contains(Texts(session.Messages), t => t == "visible fixture context");
            Assert.Equal(before, provider.Bodies.Count);
            // Absent optional label must be omitted, not serialized as null (native schema rejects null).
            await session.StageContextAsync(new("private replaced fixture context") { Id = "replace" }, deadline.Token);
            await session.StageContextAsync(new("private replacement fixture context") { Id = "replace" }, deadline.Token);
            Assert.Equal(1, session.StagedContextStatus.Count);
            await session.StageContextAsync(new("private other fixture context") { Id = "other" }, deadline.Token);
            Assert.Equal(2, session.StagedContextStatus.Count);
            await session.ClearStagedContextAsync("replace", deadline.Token);
            Assert.Equal(1, session.StagedContextStatus.Count);
            await session.ClearStagedContextAsync(cancellationToken: deadline.Token);
            Assert.Equal(0, session.StagedContextStatus.Count);
            await session.StageContextAsync(new("private superseded fixture context") { Id = "fixture-stage" }, deadline.Token);
            await session.StageContextAsync(new("private staged fixture context") { Id = "fixture-stage" }, deadline.Token);
            Assert.Equal(1, session.StagedContextStatus.Count);
            Assert.DoesNotContain("private staged fixture context", JsonSerializer.Serialize(await session.ExportSnapshotAsync(deadline.Token)));
            Assert.DoesNotContain("private staged fixture context", JsonSerializer.Serialize(session.ExportDiagnosticSnapshot(includeRawPayload: true)));
            await UntilAsync(session, () => session.State == TurnInlaySessionState.Ready && Texts(session.Messages).Contains("native fixture reply"),
                () => session.SubmitAsync("native fixture prompt", deadline.Token), deadline.Token);
            AssertNoEmptySystemRows(session.Messages);
            AssertAssistantContextUsage(session.Messages);
            Assert.Contains(provider.Bodies, body => body.Contains("private staged fixture context", StringComparison.Ordinal));
            Assert.DoesNotContain(provider.Bodies, body => body.Contains("private superseded fixture context", StringComparison.Ordinal));
            Assert.DoesNotContain(Texts(session.Messages), t => t.Contains("private staged fixture context", StringComparison.Ordinal));
            Assert.Equal(0, session.StagedContextStatus.Count);

            var snapshot = await session.ExportSnapshotAsync(deadline.Token);
            Assert.Equal(3, snapshot.SchemaVersion);
            var serialized = JsonSerializer.Serialize(snapshot);
            Assert.DoesNotContain("private staged fixture context", serialized);
            Assert.DoesNotContain("native fixture reply", serialized);
            Assert.DoesNotContain("visible fixture context", serialized);

            await UntilAsync(session, () => session.State == TurnInlaySessionState.Ready && session.TranscriptBaseline.Regions.Count > 0,
                async () => await session.ExecuteRuntimeActionAsync(TurnInlayRuntimeActionKind.Compact, deadline.Token), deadline.Token);
            var firstSummary = Assert.Single(session.Messages.Where(m => m.Metadata.IsSummaryMessage));
            Assert.Equal(Assert.Single(session.TranscriptBaseline.Regions).SummaryMessageId, firstSummary.Id);
            Assert.NotEmpty(Texts([firstSummary]));
            Assert.DoesNotContain(firstSummary.Diagnostics, diagnostic => diagnostic.Key == "tokens.total");
            var owner = new object();
            session.AttachTranscriptPresentation(owner);
            Assert.Throws<InvalidOperationException>(() => session.AttachTranscriptPresentation(new object()));
            await session.SelectCompactionRegionAsync(Assert.Single(session.TranscriptBaseline.Regions), deadline.Token);
            Assert.Equal(TurnInlayCompactionRegionBodyStatus.Complete, session.SelectedCompactionRegion.Status);
            Assert.Contains("native fixture prompt", Texts(session.SelectedCompactionRegion.Messages));
            Assert.Contains("native fixture reply", Texts(session.SelectedCompactionRegion.Messages));
            AssertNoEmptySystemRows(session.SelectedCompactionRegion.Messages);
            AssertAssistantContextUsage(session.SelectedCompactionRegion.Messages);
            Assert.DoesNotContain(Texts(session.SelectedCompactionRegion.Messages), t => t.Contains("private staged fixture context", StringComparison.Ordinal));
            session.DetachTranscriptPresentation(owner);
            await session.DrainPresentationAsync(deadline.Token);
            Assert.Empty(session.SelectedCompactionRegion.Messages);

            // Native manual compaction rejects an unchanged checkpoint with "Nothing to compact yet".
            await session.AppendVisibleContextAsync(new("new context between consecutive checkpoints"), deadline.Token);
            var between = session.Messages.Single(m => m.Role == TurnInlayMessageRole.User).Id;
            await UntilAsync(session, () => session.State == TurnInlaySessionState.Faulted
                || session.ExportDiagnosticSnapshot().Events.Count(e => e.EventType is "session.compaction.ended" or "session.compaction.failed") >= 2,
                () => session.ExecuteRuntimeActionAsync(TurnInlayRuntimeActionKind.Compact, deadline.Token), deadline.Token);
            Assert.True(session.State != TurnInlaySessionState.Faulted, session.LastError);
            Assert.True(session.TranscriptBaseline.Regions.Count == 2,
                string.Join("; ", session.Messages.Select(m => $"{m.Metadata.IsSummaryMessage}:{m.Metadata.Failure?.Reason}")));
            var latestSummary = Assert.Single(session.Messages.Where(m => m.Metadata.IsSummaryMessage));
            Assert.NotEqual(firstSummary.Id, latestSummary.Id);
            Assert.Equal(session.TranscriptBaseline.Regions[1].SummaryMessageId, latestSummary.Id);
            session.AttachTranscriptPresentation(owner);
            await session.SelectCompactionRegionAsync(session.TranscriptBaseline.Regions[1], deadline.Token);
            Assert.Equal(firstSummary.Id, session.SelectedCompactionRegion.PrecedingSummaryRow!.Message.Id);
            Assert.Equal(Texts([latestSummary]), Texts(session.SelectedCompactionRegion.Messages.Where(m => m.Id == latestSummary.Id)));
            await session.SelectCompactionRegionAsync(session.TranscriptBaseline.Regions[0], deadline.Token);
            Assert.Null(session.SelectedCompactionRegion.PrecedingSummaryRow);
            Assert.Single(session.SelectedCompactionRegion.Messages.Where(m => m.Id == firstSummary.Id));
            await session.SelectCompactionRegionAsync(null, deadline.Token);
            Assert.Equal(latestSummary.Id, Assert.Single(session.Messages.Where(m => m.Metadata.IsSummaryMessage)).Id);
            session.DetachTranscriptPresentation(owner);

            // A second provider attempt must not receive the consumed private item again.
            var requests = provider.Bodies.Count;
            var replies = Texts(session.Messages).Count(t => t == "native fixture reply");
            await UntilAsync(session, () => session.State == TurnInlaySessionState.Ready && Texts(session.Messages).Count(t => t == "native fixture reply") > replies,
                () => session.SubmitAsync("second native fixture prompt", deadline.Token), deadline.Token);
            Assert.DoesNotContain(provider.Bodies.Skip(requests), body => body.Contains("private staged fixture context", StringComparison.Ordinal));

            await using var attached = new TurnInlayRuntimeSession(new()
            {
                WorkspacePath = workspace, PrivateSidecarStateRoot = profile, ExistingSessionId = session.SessionId,
                RestoreLatestAutosaveOnStart = false, PureMode = true,
            });
            await attached.InitializeAsync(deadline.Token);
            await attached.ImportSnapshotAsync(snapshot, deadline.Token);
            Assert.Equal(session.SessionId, attached.SessionId);
            Assert.Contains("second native fixture prompt", Texts(attached.Messages));
            AssertNoEmptySystemRows(attached.Messages);
            AssertAssistantContextUsage(attached.Messages);
            Assert.Equal(session.TranscriptBaseline.Regions, attached.TranscriptBaseline.Regions);
            Assert.Equal(Texts([latestSummary]), Texts(attached.Messages.Where(m => m.Id == latestSummary.Id)));
            var currentPrompt = attached.Messages.Single(m => m.Role == TurnInlayMessageRole.User).Id;
            await UntilAsync(attached, () => attached.Messages.All(m => m.Id != currentPrompt),
                () => attached.ExecuteRuntimeActionAsync(new TurnInlayRuntimeActionInvocation(TurnInlayRuntimeActionKind.Undo) { SourceMessageId = currentPrompt }, deadline.Token), deadline.Token);
            Assert.Equal(latestSummary.Id, Assert.Single(attached.Messages.Where(m => m.Metadata.IsSummaryMessage)).Id);
            await UntilAsync(attached, () => attached.Messages.Any(m => m.Id == currentPrompt),
                () => attached.ExecuteRuntimeActionAsync(TurnInlayRuntimeActionKind.Redo, deadline.Token), deadline.Token);
            Assert.Single(attached.Messages.Where(m => m.Id == latestSummary.Id));
            using var client = new HttpClient { BaseAddress = leases.Leases[0].Endpoint };
            TurnInlaySidecarConnectionSecurity.ApplyAuthorization(client, leases.Leases[0].Credentials);
            // An archived user boundary must also hide the newer descriptor and restore the older summary seam.
            await UntilAsync(attached, () => attached.TranscriptBaseline.Regions.Count == 1, async () =>
            {
                using var stage = await client.PostAsJsonAsync($"/api/session/{session.SessionId}/revert/stage", new { messageID = between, files = true }, deadline.Token);
                Assert.True(stage.IsSuccessStatusCode);
            }, deadline.Token);
            Assert.Equal(firstSummary.Id, Assert.Single(attached.Messages.Where(m => m.Metadata.IsSummaryMessage)).Id);
            await UntilAsync(attached, () => attached.TranscriptBaseline.Regions.Count == 2,
                () => attached.ExecuteRuntimeActionAsync(TurnInlayRuntimeActionKind.Redo, deadline.Token), deadline.Token);
            Assert.Equal(latestSummary.Id, Assert.Single(attached.Messages.Where(m => m.Metadata.IsSummaryMessage)).Id);
        }
        finally { Directory.Delete(root, recursive: true); }
    }

    internal static IEnumerable<string> Texts(IEnumerable<TurnInlayMessage> messages) =>
        messages.SelectMany(m => m.Parts.OfType<TurnInlayTextMessagePart>()).Select(p => p.Text);

    private static void AssertNoEmptySystemRows(IEnumerable<TurnInlayMessage> messages) =>
        Assert.DoesNotContain(messages, message => message.Role == TurnInlayMessageRole.System
            && message.Parts.Count == 0 && message.Metadata.Failure is null);

    private static void AssertAssistantContextUsage(IEnumerable<TurnInlayMessage> messages)
    {
        var assistants = messages.Where(message => message.Role == TurnInlayMessageRole.Assistant).ToArray();
        Assert.NotEmpty(assistants);
        Assert.All(assistants, message => Assert.Contains(new TurnInlayDiagnosticItem("tokens.total", "13"), message.Diagnostics));
    }

    internal static async Task UntilAsync(TurnInlayRuntimeSession session, Func<bool> predicate, Func<Task> action, CancellationToken token)
    {
        var complete = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        void Changed(object? sender, TurnInlaySessionChangedEventArgs args)
        {
            if (session.State == TurnInlaySessionState.Faulted) complete.TrySetException(new InvalidOperationException(session.LastError));
            else if (predicate()) complete.TrySetResult();
        }
        session.Changed += Changed;
        try
        {
            await action();
            Changed(null, new(TurnInlaySessionChangeKind.All));
            await complete.Task.WaitAsync(token);
        }
        finally { session.Changed -= Changed; }
    }
}

// Runtime.Tests serializes process-global fixtures. Profiles are isolated separately;
// disable native ancestor project-config discovery as these workspaces live inside the
// task repository and must not activate its real MCP integrations.
internal sealed class NativeArtifactEnvironment : IDisposable
{
    private const string Key = "OPENCODE_CONFIG_PROJECT_DISABLE";
    private readonly string? _previous = Environment.GetEnvironmentVariable(Key);
    public NativeArtifactEnvironment() => Environment.SetEnvironmentVariable(Key, "true");
    public void Dispose() => Environment.SetEnvironmentVariable(Key, _previous);
}

// Local OpenAI-compatible scripted transport, not a provider/model-response evaluation.
// Package/config shape and summary headings are from the selected native probe/compactor.
internal sealed class ScriptedNativeProvider : IAsyncDisposable
{
    private readonly HttpListener _listener = new();
    private readonly CancellationTokenSource _lifetime = new();
    private readonly Task _loop;
    public string Url { get; }
    public ConcurrentQueue<string> Bodies { get; } = new();
    public Func<string, CancellationToken, Task>? BeforeReply { get; set; }
    public Func<JsonObject, (string? Text, string? Tool, object? Arguments)>? Reply { get; set; }
    public Func<HttpListenerResponse, string, CancellationToken, Task<bool>>? Respond { get; set; }
    public ScriptedNativeProvider()
    {
        using var port = new TcpListener(IPAddress.Loopback, 0);
        port.Start();
        Url = $"http://127.0.0.1:{((IPEndPoint)port.LocalEndpoint).Port}/";
        port.Stop();
        _listener.Prefixes.Add(Url);
        _listener.Start();
        _loop = RunAsync();
    }
    private async Task RunAsync()
    {
        try
        {
            while (!_lifetime.IsCancellationRequested)
            {
                var context = await _listener.GetContextAsync().WaitAsync(_lifetime.Token);
                try
                {
                    using var reader = new StreamReader(context.Request.InputStream);
                    var body = await reader.ReadToEndAsync(_lifetime.Token);
                    Bodies.Enqueue(body);
                    if (BeforeReply is { } beforeReply) await beforeReply(body, _lifetime.Token);
                    if (Respond is { } respond && await respond(context.Response, body, _lifetime.Token)) continue;
                    using var document = JsonDocument.Parse(body);
                    var streaming = document.RootElement.TryGetProperty("stream", out var stream) && stream.GetBoolean();
                    var text = body.Contains("You MUST use this format for your response", StringComparison.Ordinal)
                        ? "## Objective\n- Verify native fixture behavior.\n\n## Requirements\n- Scripted fixture data only.\n\n## Decisions\n- Native protocol.\n\n## Work State\n### Completed\n- Fixture prompt.\n### Active\n- Recall.\n### Blocked\n- (none)\n\n## Next Move\n1. Verify recall.\n\n## Relevant Files\n- (none)\n\n## Important Context\n- Fixture only."
                        : body.Contains("Reply with only the title.", StringComparison.Ordinal) ? "fixture session title" : "native fixture reply";
                    var encoded = JsonSerializer.Serialize(text);
                    var scripted = Reply?.Invoke(JsonNode.Parse(body)!.AsObject());
                    if (scripted?.Text is { } scriptedText) encoded = JsonSerializer.Serialize(scriptedText);
                    // Native usage splits these into input=2, output=2, reasoning=1 and cache.read=8.
                    const string usage = """{"prompt_tokens":10,"completion_tokens":3,"total_tokens":13,"prompt_tokens_details":{"cached_tokens":8},"completion_tokens_details":{"reasoning_tokens":1}}""";
                    var data = streaming
                        ? $"data: {{\"id\":\"fixture\",\"object\":\"chat.completion.chunk\",\"created\":1,\"model\":\"probe-model\",\"choices\":[{{\"index\":0,\"delta\":{{\"role\":\"assistant\",\"content\":{encoded}}},\"finish_reason\":null}}]}}\n\ndata: {{\"id\":\"fixture\",\"object\":\"chat.completion.chunk\",\"created\":1,\"model\":\"probe-model\",\"choices\":[{{\"index\":0,\"delta\":{{}},\"finish_reason\":\"stop\"}}],\"usage\":{usage}}}\n\ndata: [DONE]\n\n"
                        : $"{{\"id\":\"fixture\",\"object\":\"chat.completion\",\"created\":1,\"model\":\"probe-model\",\"choices\":[{{\"index\":0,\"message\":{{\"role\":\"assistant\",\"content\":{encoded}}},\"finish_reason\":\"stop\"}}],\"usage\":{usage}}}";
                    if (scripted?.Tool is { } tool)
                    {
                        var call = new { index = 0, id = "call_" + Guid.NewGuid().ToString("N"), type = "function",
                            function = new { name = tool, arguments = JsonSerializer.Serialize(scripted.Value.Arguments) } };
                        Assert.True(streaming);
                        data = "data: " + JsonSerializer.Serialize(new { id = "fixture", @object = "chat.completion.chunk", created = 1, model = "probe-model",
                            choices = new[] { new { index = 0, delta = new { role = "assistant", tool_calls = new[] { call } }, finish_reason = (string?)null } } })
                            + "\n\ndata: " + JsonSerializer.Serialize(new { id = "fixture", @object = "chat.completion.chunk", created = 1, model = "probe-model",
                                choices = new[] { new { index = 0, delta = new { }, finish_reason = "tool_calls" } } }) + "\n\ndata: [DONE]\n\n";
                    }
                    context.Response.ContentType = streaming ? "text/event-stream" : "application/json";
                    await context.Response.OutputStream.WriteAsync(Encoding.UTF8.GetBytes(data), _lifetime.Token);
                }
                catch (Exception error) when (error is HttpListenerException or IOException) { /* A cancelled provider request closes its response. */ }
                finally { context.Response.Close(); }
            }
        }
        catch (Exception error) when (_lifetime.IsCancellationRequested && error is OperationCanceledException or HttpListenerException or ObjectDisposedException) { }
    }
    public async ValueTask DisposeAsync()
    {
        await _lifetime.CancelAsync();
        _listener.Close();
        await _loop.WaitAsync(TimeSpan.FromSeconds(5));
        _lifetime.Dispose();
    }
}
