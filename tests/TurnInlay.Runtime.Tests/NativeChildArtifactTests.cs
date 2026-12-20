using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace TurnInlay.Runtime.Tests;

public sealed partial class NativeArtifactTests
{
    [Theory, Trait("Speed", "Slow"), Trait("Risk", "RuntimeSidecar")]
    [InlineData(TurnInlayApprovalReply.Once, false, false)]
    [InlineData(TurnInlayApprovalReply.Always, false, false)]
    [InlineData(TurnInlayApprovalReply.Reject, false, false)]
    [InlineData(TurnInlayApprovalReply.Once, true, false)]
    [InlineData(TurnInlayApprovalReply.Once, false, true)]
    [InlineData(TurnInlayApprovalReply.Always, false, true)]
    [InlineData(TurnInlayApprovalReply.Reject, false, true)]
    [InlineData(TurnInlayApprovalReply.Reject, false, false, true, false)]
    [InlineData(TurnInlayApprovalReply.Reject, false, false, true, true)]
    [InlineData(TurnInlayApprovalReply.Reject, false, false, false, true)]
    public async Task NativeArtifactChildPermissionsAndBackgroundOwnership(TurnInlayApprovalReply reply, bool resumeBackground, bool movedParent, bool correction = false, bool direct = false)
    {
        using var isolation = new NativeArtifactEnvironment();
        Assert.False(string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("TURNINLAY_RUNTIME_ASSET_ROOT")));
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        var root = Path.Combine(Path.GetTempPath(), "turninlay-native-child-permission-" + Guid.NewGuid().ToString("N"));
        var workspace = Directory.CreateDirectory(Path.Combine(root, "workspace")).FullName;
        var profile = Directory.CreateDirectory(Path.Combine(root, "profile")).FullName;
        await using var provider = new ScriptedNativeProvider();
        string? backgroundChild = null;
        string? existingChild = null;
        provider.Reply = body =>
        {
            var last = body["messages"]!.AsArray().Last()!;
            if (body.ToJsonString().Contains("Reply with only the title.", StringComparison.Ordinal)) return (null, null, null);
            if (last["role"]!.ToString() == "tool") return ("child permission result", null, null);
            if (last["content"]!.ToString().Contains("child-shell-fixture", StringComparison.Ordinal))
                return (null, "shell", new { command = "printf native-child-permission" });
            if (last["content"]!.ToString() == "parent-permission-fixture")
                return existingChild is null
                    ? (null, "subagent", new { agent = "fixture-child", description = "Child permission fixture", prompt = "child-shell-fixture" })
                    : (null, "subagent", new { agent = "fixture-child", description = "Child permission fixture", prompt = "child-shell-fixture", sessionID = existingChild });
            if (last["content"]!.ToString() == "parent-background-followup")
                return (null, "subagent", new { agent = "fixture-child", description = "Background child followup", prompt = "child-background-followup", sessionID = backgroundChild });
            return ("background notification received", null, null);
        };
        try
        {
            Directory.CreateDirectory(Path.Combine(profile, "config"));
            await File.WriteAllTextAsync(Path.Combine(profile, "config", "opencode.json"), JsonSerializer.Serialize(new
            {
                model = "native-fixture/probe-model",
                agents = new Dictionary<string, object> { ["fixture-child"] = new { mode = "subagent",
                    permissions = new[] { new { action = "shell", resource = "*", effect = "ask" } } } },
                providers = new Dictionary<string, object> { ["native-fixture"] = new
                {
                    name = "Native fixture", package = "@opencode/ai/providers/openai-compatible",
                    settings = new { apiKey = "fixture-only", baseURL = provider.Url + "v1" },
                    models = new Dictionary<string, object> { ["probe-model"] = new { name = "Probe", limit = new { context = 64000, output = 4096 } } },
                } },
            }), deadline.Token);
            var leases = new RecordingLeaseProvider();
            await using var session = new TurnInlayRuntimeSession(new()
            {
                WorkspacePath = workspace, PrivateSidecarStateRoot = profile, CreateSessionOnStart = true,
                RestoreLatestAutosaveOnStart = false, PureMode = true, PreferredModel = new("native-fixture", "probe-model"),
            }, null, sidecarLeaseProvider: leases);
            await session.InitializeAsync(deadline.Token);
            using var client = new HttpClient { BaseAddress = leases.Leases[0].Endpoint };
            TurnInlaySidecarConnectionSecurity.ApplyAuthorization(client, leases.Leases[0].Credentials);
            if (movedParent)
            {
                using var created = await client.PostAsJsonAsync("/api/session", new { parentID = session.SessionId, agent = "fixture-child" }, deadline.Token);
                created.EnsureSuccessStatusCode();
                existingChild = (await created.Content.ReadFromJsonAsync<JsonObject>(deadline.Token))!["data"]!["id"]!.ToString();
                await MoveNativeSessionAsync(session, client, Directory.CreateDirectory(Path.Combine(root, "parent-worktree")).FullName, deadline.Token);
            }
            await UntilAsync(session, () => session.RoutedPendingApproval is not null
                    && session.ChildTaskLifecycles.Any(child => child.OriginBackground == true)
                    && session.ChildTaskActivitySummaries.Values.Any(summary => summary.ToolCallCount == 1),
                () => session.SubmitAsync("parent-permission-fixture", deadline.Token), deadline.Token);
            var child = Assert.Single(session.ChildTaskLifecycles);
            Assert.True(child.OriginBackground);
            Assert.False(child.IsFinished); // The completed launch tool is not the child result.
            Assert.Equal(TurnInlayTranscriptSemanticRowKind.Ordinary,
                session.TranscriptBaseline.CurrentRows.Single(row => row.Message.Id == child.SourceMessageId).Kind);
            var route = $"/api/experimental/session/{session.SessionId}/subagent/{child.SourceMessageId}/{child.ToolCallId}";
            var receipt = (await client.GetFromJsonAsync<JsonObject>(route, deadline.Token))!["data"]!;
            await using var childSession = new TurnInlayRuntimeSession(new()
            {
                WorkspacePath = workspace, PrivateSidecarStateRoot = profile, ExistingSessionId = child.ChildSession.SessionId,
                RestoreLatestAutosaveOnStart = false, PureMode = true,
            });
            await childSession.InitializeAsync(deadline.Token);
            await UntilAsync(childSession, () => childSession.PendingApproval is not null, () => Task.CompletedTask, deadline.Token);
            var pending = childSession.PendingApproval!;
            Assert.True(pending.IsChildOwned);
            Assert.Equal(TurnInlayTranscriptSemanticRowKind.Ordinary,
                childSession.TranscriptBaseline.CurrentRows.Single(row => row.Message.Parts.OfType<TurnInlayToolMessagePart>()
                    .Any(tool => tool.CallId == pending.ToolCallId)).Kind);
            var request = (await client.GetFromJsonAsync<JsonObject>($"/api/session/{pending.SessionId}/permission", deadline.Token))!["data"]![0]!;
            var incorrect = request.DeepClone(); incorrect["resources"] = new JsonArray("different displayed command");
            using (var rejected = await client.PostAsJsonAsync(route + "/interaction", new
            {
                promptID = receipt["origin"]!["promptID"]!.ToString(),
                interaction = new { kind = "permission", id = pending.RequestId, request = incorrect, decision = "always" },
            }, deadline.Token)) Assert.Equal(System.Net.HttpStatusCode.Conflict, rejected.StatusCode);
            var before = (await client.GetFromJsonAsync<JsonObject>($"/api/session/{pending.SessionId}", deadline.Token))!["data"]!;
            Assert.DoesNotContain(before["permissions"]?.AsArray() ?? [], rule => rule?["effect"]?.ToString() == "allow" && rule?["action"]?.ToString() == "shell");
            {
                await UntilAsync(session, () => session.State == TurnInlaySessionState.Ready && session.RoutedPendingApproval is not null,
                    () => Task.CompletedTask, deadline.Token);
                Assert.True(receipt["routing"]!.GetValue<bool>());
                Assert.Equal(TurnInlayBackgroundActivityState.WaitingForApproval, Assert.Single(session.BackgroundActivities).State);
                if (resumeBackground)
                {
                    backgroundChild = pending.SessionId;
                    await UntilAsync(session, () => session.State == TurnInlaySessionState.Ready, () => Task.CompletedTask, deadline.Token);
                    await UntilAsync(session, () => session.ChildTaskLifecycles.Count == 2,
                        () => session.SubmitAsync("parent-background-followup", deadline.Token), deadline.Token);
                    Assert.All(session.ChildTaskLifecycles, lifecycle => Assert.True(lifecycle.OriginBackground));
                    Assert.Equal(pending.RequestId, session.RoutedPendingApproval?.RequestId);
                    var resumed = session.ChildTaskLifecycles.Single(lifecycle => lifecycle.ToolCallId != child.ToolCallId);
                    var resumedReceipt = (await client.GetFromJsonAsync<JsonObject>(
                        $"/api/experimental/session/{session.SessionId}/subagent/{resumed.SourceMessageId}/{resumed.ToolCallId}", deadline.Token))!["data"]!;
                    Assert.True(resumedReceipt["origin"]!["resumed"]!.GetValue<bool>());
                    Assert.True(resumedReceipt["origin"]!["background"]!.GetValue<bool>());
                    Assert.NotEqual(receipt["origin"]!["promptID"]!.ToString(), resumedReceipt["origin"]!["promptID"]!.ToString());
                    Assert.False(resumedReceipt["routing"]!.GetValue<bool>());
                }
            }
            var feedback = correction ? "Use a narrower fixture command instead." : null;
            if (correction || direct)
            {
                await UntilAsync(childSession, () => childSession.ApprovalHistory.Any(record => record.RequestId == "per_parallel_fixture"), async () =>
                {
                    using var parallel = await client.PostAsJsonAsync($"/api/session/{pending.SessionId}/permission", new
                    { id = "per_parallel_fixture", action = "shell", resources = new[] { "parallel fixture command" },
                        source = new { type = "tool", messageID = request["source"]!["messageID"]!.ToString(), id = "call_parallel_fixture" } }, deadline.Token);
                    parallel.EnsureSuccessStatusCode();
                    using var unrelated = await client.PostAsJsonAsync($"/api/session/{pending.SessionId}/permission", new
                    { id = "per_unrelated_fixture", action = "shell", resources = new[] { "unrelated standalone command" } }, deadline.Token);
                    unrelated.EnsureSuccessStatusCode();
                }, deadline.Token);
            }
            if (direct)
            {
                await childSession.RespondToApprovalAsync(new(pending.RequestId, reply, feedback), deadline.Token);
                await Assert.ThrowsAsync<InvalidOperationException>(() => childSession.RespondToApprovalAsync(new(pending.RequestId, reply, feedback), deadline.Token));
            }
            else
            {
                var displayed = Assert.IsType<TurnInlayApprovalRequest>(session.RoutedPendingApproval);
                Assert.True(displayed.IsChildOwned);
                await session.RespondToRoutedApprovalAsync(displayed, new(displayed.RequestId, reply, feedback), deadline.Token);
                await Assert.ThrowsAsync<InvalidOperationException>(() => session.RespondToRoutedApprovalAsync(displayed, new(displayed.RequestId, reply), deadline.Token));
            }
            TurnInlayTaskActivitySummary? settledSummary = null;
            try
            {
                await UntilAsync(session, () =>
                {
                    if (!session.ChildTaskLifecycles.All(item => item.IsFinished) || session.State != TurnInlaySessionState.Ready) return false;
                    if (reply == TurnInlayApprovalReply.Reject || resumeBackground) return true;
                    // Lifecycle and activity are separately published snapshots. Wait for
                    // the final summary this case asserts, then retain that immutable value.
                    var summaries = session.ChildTaskActivitySummaries;
                    if (summaries.Count != 1 || !summaries.TryGetValue(new(child.ParentSessionId, child.SourceMessageId, child.ToolCallId), out var summary)
                        || summary.Kind != TurnInlayTaskActivitySummaryKind.FinalSummary) return false;
                    settledSummary = summary;
                    return true;
                },
                    () => Task.CompletedTask, deadline.Token);
            }
            catch (OperationCanceledException)
            {
                using var diagnosticDeadline = new CancellationTokenSource(TimeSpan.FromSeconds(5));
                var finalReceipt = (await client.GetFromJsonAsync<JsonObject>(route, diagnosticDeadline.Token))!["data"]!;
                throw new InvalidOperationException("Child permission settlement failed: " + JsonSerializer.Serialize(new
                {
                    session.State, ChildState = childSession.State,
                    Children = session.ChildTaskLifecycles.Select(item => new { item.Status, item.IsFinished, item.IsCompacted }),
                    ReceiptStatus = finalReceipt["status"]?.ToString(),
                    ReceiptCurrent = finalReceipt["current"]?.ToString(),
                    ReceiptRouting = finalReceipt["routing"]?.ToString(),
                    ReceiptStarted = finalReceipt["started"]?.ToString(),
                    ReceiptCompleted = finalReceipt["completed"]?.ToString(),
                    ReceiptToolCount = finalReceipt["toolCount"]?.ToString(),
                    Summaries = session.ChildTaskActivitySummaries.Values.Select(item => new { item.Kind, item.ToolCallCount, item.Duration }),
                    ReceiptKeys = finalReceipt.AsObject().Select(item => item.Key),
                    ProviderRequests = provider.Bodies.Count,
                }));
            }
            Assert.Equal(TurnInlayTranscriptSemanticRowKind.Working,
                session.TranscriptBaseline.CurrentRows.Single(row => row.Message.Id == child.SourceMessageId).Kind);
            if (correction)
            {
                Assert.Contains(provider.Bodies, body => body.Contains(feedback!, StringComparison.Ordinal));
                Assert.Contains("child permission result", Texts(childSession.Messages));
                var ownerHistory = direct ? childSession.ApprovalHistory : session.ApprovalHistory;
                Assert.Equal(feedback, ownerHistory.Single(record => record.RequestId == pending.RequestId).DecisionMessage);
            }
            if (correction || direct)
            {
                var sibling = childSession.ApprovalHistory.Single(record => record.RequestId == "per_parallel_fixture");
                Assert.Equal(TurnInlayApprovalRecordStatus.Rejected, sibling.Status);
                Assert.Null(sibling.DecisionMessage);
                await UntilAsync(childSession, () => childSession.ApprovalHistory.Any(record => record.RequestId == "per_unrelated_fixture"),
                    () => Task.CompletedTask, deadline.Token);
                Assert.Equal(TurnInlayApprovalRecordStatus.Pending,
                    childSession.ApprovalHistory.Single(record => record.RequestId == "per_unrelated_fixture").Status);
            }
            if (reply != TurnInlayApprovalReply.Reject && !resumeBackground)
            {
                var summary = Assert.IsType<TurnInlayTaskActivitySummary>(settledSummary);
                Assert.Equal(1, summary.ToolCallCount);
                var completionReceipt = (await client.GetFromJsonAsync<JsonObject>(route, deadline.Token))!["data"]!;
                var started = completionReceipt["started"]?.GetValue<long>();
                var completed = completionReceipt["completed"]?.GetValue<long>();
                Assert.Equal(started is { } start && completed is { } end && end >= start
                    ? TimeSpan.FromMilliseconds(end - start) : (TimeSpan?)null, summary.Duration);
            }
            if (!resumeBackground)
            {
                Assert.Equal(reply, Assert.Single(session.ApprovalHistory).Reply);
                await using var attached = new TurnInlayRuntimeSession(new()
                {
                    WorkspacePath = workspace, PrivateSidecarStateRoot = profile, ExistingSessionId = session.SessionId,
                    RestoreLatestAutosaveOnStart = false, PureMode = true,
                });
                await attached.InitializeAsync(deadline.Token);
                Assert.Equal(reply, Assert.Single(await attached.LoadApprovalHistoryAsync(deadline.Token)).Reply);
                await using var attachedChild = new TurnInlayRuntimeSession(new()
                {
                    WorkspacePath = workspace, PrivateSidecarStateRoot = profile, ExistingSessionId = pending.SessionId,
                    RestoreLatestAutosaveOnStart = false, PureMode = true,
                });
                await attachedChild.InitializeAsync(deadline.Token);
                Assert.Equal(reply, attachedChild.ApprovalHistory.Single(record => record.RequestId == pending.RequestId).Reply);
                if (reply == TurnInlayApprovalReply.Always)
                    await AssertNativeProjectGrantAsync(client, attachedChild.SessionId, "shell", "printf native-child-permission", deadline.Token);
            }
            var parentInfo = (await client.GetFromJsonAsync<JsonObject>($"/api/session/{session.SessionId}", deadline.Token))!["data"]!;
            Assert.DoesNotContain(parentInfo["permissions"]?.AsArray() ?? [], rule => rule?["effect"]?.ToString() == "allow" && rule?["action"]?.ToString() == "shell");
            var childInfo = (await client.GetFromJsonAsync<JsonObject>($"/api/session/{pending.SessionId}", deadline.Token))!["data"]!;
            Assert.DoesNotContain(childInfo["permissions"]?.AsArray() ?? [], rule => rule?["effect"]?.ToString() == "allow" && rule?["action"]?.ToString() == "shell");
        }
        finally { Directory.Delete(root, true); }
    }

    [Theory, Trait("Speed", "Slow"), Trait("Risk", "RuntimeSidecar")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task NativeArtifactFreshChildRoutesFormAndReturnsInvocationResult(bool movedParent)
    {
        using var isolation = new NativeArtifactEnvironment();
        Assert.False(string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("TURNINLAY_RUNTIME_ASSET_ROOT")));
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        var root = Path.Combine(Path.GetTempPath(), "turninlay-native-child-" + Guid.NewGuid().ToString("N"));
        var workspace = Directory.CreateDirectory(Path.Combine(root, "workspace")).FullName;
        var profile = Directory.CreateDirectory(Path.Combine(root, "profile")).FullName;
        await using var provider = new ScriptedNativeProvider();
        string? resumeId = null;
        provider.Reply = body =>
        {
            var messages = body["messages"]!.AsArray();
            var last = messages.Last()!;
            if (body.ToJsonString().Contains("Reply with only the title.", StringComparison.Ordinal)
                || body.ToJsonString().Contains("You MUST use this format for your response", StringComparison.Ordinal)) return (null, null, null);
            if (last["role"]!.ToString() == "tool") return (messages.Last(message => message?["role"]?.ToString() == "user")!["content"]!
                .ToString().Contains("child-form-fixture resumed", StringComparison.Ordinal) ? "resumed child invocation result" : "exact child invocation result", null, null);
            if (last["content"]!.ToString().Contains("child-form-fixture", StringComparison.Ordinal))
                return (null, "question", new { questions = new[] { new { header = "Choice", question = "Child choice?", options = new[] { new { label = "Yes", description = "Continue" } } } } });
            if (last["content"]!.ToString() is not ("parent-child-fixture" or "parent-resume-fixture" or "parent-dismiss-fixture"))
                return ("parent received child outcome", null, null);
            return resumeId is null
                ? (null, "subagent", new { agent = "fixture-child", description = "Native child fixture", prompt = "child-form-fixture" })
                : (null, "subagent", new { agent = "fixture-child", description = "Resumed child fixture", prompt = "child-form-fixture resumed", sessionID = resumeId });
        };
        try
        {
            Directory.CreateDirectory(Path.Combine(profile, "config"));
            await File.WriteAllTextAsync(Path.Combine(profile, "config", "opencode.json"), JsonSerializer.Serialize(new
            {
                model = "native-fixture/probe-model",
                agents = new Dictionary<string, object> { ["fixture-child"] = new { mode = "subagent",
                    permissions = new[] { new { action = "question", resource = "*", effect = "allow" } } } },
                providers = new Dictionary<string, object> { ["native-fixture"] = new
                {
                    name = "Native fixture", package = "@opencode/ai/providers/openai-compatible",
                    settings = new { apiKey = "fixture-only", baseURL = provider.Url + "v1" },
                    models = new Dictionary<string, object> { ["probe-model"] = new { name = "Probe", limit = new { context = 64000, output = 4096 } } },
                } },
            }), deadline.Token);
            var leases = new RecordingLeaseProvider();
            await using var session = new TurnInlayRuntimeSession(new()
            {
                WorkspacePath = workspace, PrivateSidecarStateRoot = profile, CreateSessionOnStart = true,
                RestoreLatestAutosaveOnStart = false, PureMode = true, PreferredModel = new("native-fixture", "probe-model"),
            }, null, sidecarLeaseProvider: leases);
            await session.InitializeAsync(deadline.Token);
            try
            {
                await UntilAsync(session, () => session.RoutedPendingQuestion is not null,
                    () => session.SubmitAsync("parent-child-fixture", deadline.Token), deadline.Token);
            }
            catch (OperationCanceledException)
            {
                throw new InvalidOperationException("Child fixture did not route: " + JsonSerializer.Serialize(new
                {
                    session.State, session.LastError, Children = session.ChildTaskLifecycles.Count,
                    ProviderRequests = provider.Bodies.Count,
                }));
            }
            var question = Assert.IsType<TurnInlayQuestionRequest>(session.RoutedPendingQuestion);
            var child = Assert.Single(session.ChildTaskLifecycles);
            Assert.True(child.IsExactLiveOrigin);
            Assert.True(child.IsFreshInvocation);
            Assert.NotEqual(session.SessionId, question.SessionId);
            Assert.Equal(child.ChildSession.SessionId, question.SessionId);
            Assert.Equal(1, Assert.Single(session.ChildTaskActivitySummaries).Value.ToolCallCount);
            using var client = new HttpClient { BaseAddress = leases.Leases[0].Endpoint };
            TurnInlaySidecarConnectionSecurity.ApplyAuthorization(client, leases.Leases[0].Credentials);
            var route = $"/api/experimental/session/{session.SessionId}/subagent/{child.SourceMessageId}/{child.ToolCallId}";
            var receipt = (await client.GetFromJsonAsync<JsonObject>(route, deadline.Token))!["data"]!;
            Assert.Equal(session.SessionId, receipt["origin"]!["parentSessionID"]!.ToString());
            Assert.Equal(question.SessionId, receipt["origin"]!["childSessionID"]!.ToString());
            var completionId = receipt["origin"]!["promptID"] + "_completion";
            var form = (await client.GetFromJsonAsync<JsonObject>($"/api/session/{question.SessionId}/form", deadline.Token))!["data"]![0]!;
            using (var unauthenticated = new HttpClient { BaseAddress = leases.Leases[0].Endpoint })
            {
                using var deniedRead = await unauthenticated.GetAsync(route, deadline.Token);
                Assert.Equal(System.Net.HttpStatusCode.Unauthorized, deniedRead.StatusCode);
                using var deniedWrite = await unauthenticated.PostAsJsonAsync(route + "/interaction", new
                {
                    promptID = receipt["origin"]!["promptID"]!.ToString(),
                    interaction = new { kind = "form", id = question.RequestId, request = form, answer = new { q0 = "Yes" } },
                }, deadline.Token);
                Assert.Equal(System.Net.HttpStatusCode.Unauthorized, deniedWrite.StatusCode);
            }
            foreach (var invalid in new[] { "prompt", "session", "facts" })
            {
                var displayed = form.DeepClone();
                if (invalid == "facts") displayed["title"] = "different displayed facts";
                using var rejected = await client.PostAsJsonAsync(invalid == "session" ? route.Replace(session.SessionId, question.SessionId) + "/interaction" : route + "/interaction",
                    new { promptID = invalid == "prompt" ? "msg_wrong" : receipt["origin"]!["promptID"]!.ToString(),
                        interaction = new { kind = "form", id = question.RequestId, request = displayed, answer = new { q0 = "Yes" } } }, deadline.Token);
                Assert.Equal(System.Net.HttpStatusCode.Conflict, rejected.StatusCode);
            }
            try
            {
                // Lifecycle and activity snapshots are published separately. Await the
                // summary consumed below, not only the preceding lifecycle assignment.
                await UntilAsync(session, () => session.State == TurnInlaySessionState.Ready && session.ChildTaskLifecycles.Single().Status == TurnInlayToolStatus.Completed
                    && session.ChildTaskActivitySummaries.TryGetValue(new(session.SessionId, child.SourceMessageId, child.ToolCallId), out var summary)
                    && summary.Kind == TurnInlayTaskActivitySummaryKind.FinalSummary,
                    () => session.RespondToRoutedQuestionAsync(question, new(question.RequestId, [["Yes"]]), deadline.Token), deadline.Token);
            }
            catch (OperationCanceledException)
            {
                throw new InvalidOperationException("Child completion fixture did not settle: " + JsonSerializer.Serialize(new
                {
                    session.State, session.LastError, Children = session.ChildTaskLifecycles.Count,
                    ProviderRequests = provider.Bodies.Count,
                }));
            }
            var final = Assert.Single(session.ChildTaskActivitySummaries).Value;
            Assert.Equal(TurnInlayTaskActivitySummaryKind.FinalSummary, final.Kind);
            Assert.Equal(1, final.ToolCallCount);
            // The receipt uses wall-clock timestamps, which can move backwards.
            var completedReceipt = (await client.GetFromJsonAsync<JsonObject>(route, deadline.Token))!["data"]!;
            Assert.Equal("completed", completedReceipt["status"]!.ToString());
            var started = completedReceipt["started"]!.GetValue<long>();
            var completed = completedReceipt["completed"]!.GetValue<long>();
            Assert.Equal(completed >= started ? TimeSpan.FromMilliseconds(completed - started) : (TimeSpan?)null, final.Duration);
            await UntilAsync(session, () => session.Messages.Any(message => message.Id == completionId),
                () => Task.CompletedTask, deadline.Token);
            Assert.Contains("exact child invocation result", string.Join("\n", Texts([Assert.Single(session.Messages.Where(message => message.Id == completionId))])));
            Assert.DoesNotContain(session.Messages.SelectMany(message => message.Parts.OfType<TurnInlayToolMessagePart>()),
                tool => tool.CallId == child.ToolCallId && tool.Summary?.Contains("exact child invocation result", StringComparison.Ordinal) == true);
            await Assert.ThrowsAsync<InvalidOperationException>(() => session.RespondToRoutedQuestionAsync(question, new(question.RequestId, [["Yes"]]), deadline.Token));
            // Compact the actual child, then resume it. Neither the summary nor previous tool
            // count may be borrowed as the next invocation's result/activity.
            await using var childSession = new TurnInlayRuntimeSession(new()
            {
                WorkspacePath = workspace, PrivateSidecarStateRoot = profile, ExistingSessionId = question.SessionId,
                RestoreLatestAutosaveOnStart = false, PureMode = true,
            });
            await childSession.InitializeAsync(deadline.Token);
            await UntilAsync(childSession, () => childSession.State == TurnInlaySessionState.Ready && childSession.TranscriptBaseline.Regions.Count == 1,
                async () => await childSession.ExecuteRuntimeActionAsync(TurnInlayRuntimeActionKind.Compact, deadline.Token), deadline.Token);
            var compactedReceipt = (await client.GetFromJsonAsync<JsonObject>(route, deadline.Token))!["data"]!;
            Assert.Equal("exact child invocation result", compactedReceipt["output"]!.ToString());
            Assert.Equal(1, compactedReceipt["toolCount"]!.GetValue<int>());
            resumeId = question.SessionId;
            if (movedParent)
            {
                await MoveNativeSessionAsync(session, client, Directory.CreateDirectory(Path.Combine(root, "parent-worktree")).FullName, deadline.Token);
                Assert.Equal(workspace, (await session.GetSessionAsync(question.SessionId, deadline.Token))!.WorkspacePath);
                Assert.Single(session.ChildTaskLifecycles);
            }
            await UntilAsync(session, () => session.RoutedPendingQuestion is { } pending && pending.RequestId != question.RequestId,
                () => session.SubmitAsync("parent-resume-fixture", deadline.Token), deadline.Token);
            var resumed = Assert.IsType<TurnInlayQuestionRequest>(session.RoutedPendingQuestion);
            Assert.Equal(question.SessionId, resumed.SessionId);
            var resumedChild = Assert.Single(session.ChildTaskLifecycles.Where(item => item.IsActive));
            Assert.Equal(TurnInlayTaskInputClassification.Supplied, resumedChild.InputClassification);
            Assert.NotEqual(child.ToolCallId, resumedChild.ToolCallId);
            Assert.Equal(1, session.ChildTaskActivitySummaries[new(session.SessionId, resumedChild.SourceMessageId, resumedChild.ToolCallId)].ToolCallCount);
            var resumedRoute = $"/api/experimental/session/{session.SessionId}/subagent/{resumedChild.SourceMessageId}/{resumedChild.ToolCallId}";
            var resumedReceipt = (await client.GetFromJsonAsync<JsonObject>(resumedRoute, deadline.Token))!["data"]!;
            Assert.NotEqual(receipt["origin"]!["promptID"]!.ToString(), resumedReceipt["origin"]!["promptID"]!.ToString());
            Assert.Null(resumedReceipt["output"]);
            var resumedCompletionId = resumedReceipt["origin"]!["promptID"] + "_completion";
            await UntilAsync(session, () => session.State == TurnInlaySessionState.Ready && session.ChildTaskLifecycles.All(item => item.IsFinished)
                    && session.Messages.Any(message => message.Id == resumedCompletionId),
                () => session.RespondToRoutedQuestionAsync(resumed, new(resumed.RequestId, [["Yes"]]), deadline.Token), deadline.Token);
            var resumedResult = (await client.GetFromJsonAsync<JsonObject>(resumedRoute, deadline.Token))!["data"]!;
            Assert.Equal("resumed child invocation result", resumedResult["output"]!.ToString());
            Assert.Equal(1, resumedResult["toolCount"]!.GetValue<int>());
            Assert.Contains("resumed child invocation result", string.Join("\n", Texts([Assert.Single(session.Messages.Where(message => message.Id == resumedCompletionId))])));
            await UntilAsync(session, () => session.RoutedPendingQuestion is { } pending && pending.RequestId != resumed.RequestId,
                () => session.SubmitAsync("parent-dismiss-fixture", deadline.Token), deadline.Token);
            var dismissed = session.RoutedPendingQuestion!;
            await UntilAsync(session, () => session.State == TurnInlaySessionState.Ready && session.ChildTaskLifecycles.All(item => item.IsFinished),
                () => session.RejectRoutedQuestionAsync(dismissed, deadline.Token), deadline.Token);
            Assert.Null(session.RoutedPendingQuestion);
            await Assert.ThrowsAsync<InvalidOperationException>(() => session.RejectRoutedQuestionAsync(dismissed, deadline.Token));
            var originalAfterResume = (await client.GetFromJsonAsync<JsonObject>(route, deadline.Token))!["data"]!;
            Assert.Equal("exact child invocation result", originalAfterResume["output"]!.ToString());
            Assert.Equal(1, originalAfterResume["toolCount"]!.GetValue<int>());
            Assert.False(originalAfterResume["current"]!.GetValue<bool>());
            var source = session.Messages.First(message => message.Role == TurnInlayMessageRole.User).Id;
            await UntilAsync(session, () => session.ChildTaskLifecycles.Count == 0
                && session.Capabilities.RuntimeActions.Any(action => action.Kind == TurnInlayRuntimeActionKind.Redo && action.DisabledReason is null),
                async () => await session.ExecuteRuntimeActionAsync(new TurnInlayRuntimeActionInvocation(TurnInlayRuntimeActionKind.Undo) { SourceMessageId = source }, deadline.Token), deadline.Token);
            Assert.Null((await client.GetFromJsonAsync<JsonObject>(route, deadline.Token))!["data"]);
            await UntilAsync(session, () => session.ChildTaskLifecycles.Count == 3,
                async () => await session.ExecuteRuntimeActionAsync(TurnInlayRuntimeActionKind.Redo, deadline.Token), deadline.Token);
            await UntilAsync(session, () => session.State == TurnInlaySessionState.Ready && session.TranscriptBaseline.Regions.Count == 1,
                async () => await session.ExecuteRuntimeActionAsync(TurnInlayRuntimeActionKind.Compact, deadline.Token), deadline.Token);
            Assert.Empty(session.ChildTaskLifecycles);
            var owner = new object(); session.AttachTranscriptPresentation(owner);
            await session.SelectCompactionRegionAsync(Assert.Single(session.TranscriptBaseline.Regions), deadline.Token);
            Assert.Equal(3, session.ChildTaskLifecycles.Count);
            Assert.Null(session.RoutedPendingQuestion);
            Assert.Contains("exact child invocation result", string.Join("\n", Texts([Assert.Single(session.SelectedCompactionRegion.Messages.Where(message => message.Id == completionId))])));
            session.DetachTranscriptPresentation(owner);
            await session.DrainPresentationAsync(deadline.Token);
            Assert.Empty(session.ChildTaskLifecycles);
            Assert.Empty(session.ChildTaskActivitySummaries);
        }
        finally { Directory.Delete(root, true); }
    }
}
