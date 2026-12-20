using System.Text;
using System.Text.Json;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;

namespace TurnInlay.Runtime.Tests;

public sealed partial class NativeArtifactTests
{
    [Theory, Trait("Speed", "Slow"), Trait("Risk", "RuntimeSidecar")]
    [InlineData("cancel")]
    [InlineData("reject")]
    [InlineData("transport")]
    public async Task NativeArtifactRetryPreparationFailurePreservesRedoAndSuccessfulRetryReplacesOriginal(string failure)
    {
        using var isolation = new NativeArtifactEnvironment();
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        var root = Path.Combine(Path.GetTempPath(), "turninlay-native-retry-admission-" + Guid.NewGuid().ToString("N"));
        var workspace = Directory.CreateDirectory(Path.Combine(root, "workspace")).FullName;
        var profile = Directory.CreateDirectory(Path.Combine(root, "profile")).FullName;
        await using var provider = new ScriptedNativeProvider();
        var failures = 0;
        provider.Respond = async (response, body, token) =>
        {
            if (body.Contains("Reply with only the title.", StringComparison.Ordinal)
                || Interlocked.CompareExchange(ref failures, 1, 0) != 0) return false;
            response.StatusCode = 400; response.ContentType = "application/json";
            await response.OutputStream.WriteAsync(Encoding.UTF8.GetBytes("""{"error":{"message":"fixture rejection","type":"invalid_request_error"}}"""), token);
            return true;
        };
        try
        {
            await WriteHistoryProviderAsync(profile, provider, deadline.Token);
            var leases = new RecordingLeaseProvider();
            using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(deadline.Token);
            using var fault = new RetryAdmissionFaultHandler(failure, cancellation, workspace);
            TurnInlayRuntimeSession Create(string? id = null, bool inject = false) => new(new()
            {
                WorkspacePath = workspace, PrivateSidecarStateRoot = profile, ExistingSessionId = id,
                CreateSessionOnStart = id is null, RestoreLatestAutosaveOnStart = false, PureMode = true,
                PreferredModel = new("native-fixture", "probe-model"),
            }, null, sidecarLeaseProvider: leases, httpClientFactory: inject ? endpoint => new HttpClient(fault, false) { BaseAddress = endpoint } : null);
            await using var session = Create(inject: true); await session.InitializeAsync(deadline.Token);
            await UntilAsync(session, () => session.Messages.Any(m => m.AvailableActions.HasFlag(TurnInlayMessageActionAvailability.Retry)),
                () => session.SubmitAsync("original retry prompt", deadline.Token), deadline.Token);
            var prompt = session.Messages.Single(m => m.Role == TurnInlayMessageRole.User).Id;
            using var client = new HttpClient { BaseAddress = leases.Leases[0].Endpoint };
            TurnInlaySidecarConnectionSecurity.ApplyAuthorization(client, leases.Leases[0].Credentials);
            var path = $"/api/session/{session.SessionId}";
            var canonical = (await client.GetFromJsonAsync<JsonObject>($"/api/experimental/session/{session.SessionId}/transcript", deadline.Token))!["data"]!["current"]!.DeepClone();
            fault.Armed = true;
            if (failure == "cancel") await Assert.ThrowsAnyAsync<OperationCanceledException>(() => session.RetryLastTurnAsync(cancellation.Token));
            else if (failure == "reject")
            {
                var rejected = await Assert.ThrowsAsync<HttpRequestException>(() => session.RetryLastTurnAsync(deadline.Token));
                Assert.Equal(HttpStatusCode.BadRequest, rejected.StatusCode);
            }
            else await Assert.ThrowsAsync<IOException>(() => session.RetryLastTurnAsync(deadline.Token));
            Assert.Equal(1, fault.Stages);
            Assert.Equal(failure == "cancel" ? 0 : 1, fault.Prompts);
            Assert.Equal(0, fault.Commits);
            var info = (await client.GetFromJsonAsync<JsonObject>(path, deadline.Token))!["data"]!;
            Assert.Equal(prompt, info["revert"]!["messageID"]!.GetValue<string>());
            await using var attached = Create(session.SessionId); await attached.InitializeAsync(deadline.Token);
            Assert.Empty(attached.Messages);
            await UntilAsync(attached, () => attached.Messages.Any(m => m.Id == prompt) || attached.State == TurnInlaySessionState.Faulted,
                () => attached.ExecuteRuntimeActionAsync(TurnInlayRuntimeActionKind.Redo, deadline.Token), deadline.Token);
            Assert.True(attached.State != TurnInlaySessionState.Faulted, attached.LastError);
            var restored = (await client.GetFromJsonAsync<JsonObject>($"/api/experimental/session/{session.SessionId}/transcript", deadline.Token))!["data"]!["current"]!.AsArray();
            foreach (var entry in canonical.AsArray())
                Assert.True(JsonNode.DeepEquals(entry, Assert.Single(restored, row => row!["message"]!["id"]!.ToString() == entry!["message"]!["id"]!.ToString())));
            // Redo wakes native execution and may append an idle lifecycle fact, not replacement input.
            Assert.All(restored.Where(row => !canonical.AsArray().Any(entry => entry!["message"]!["id"]!.ToString() == row!["message"]!["id"]!.ToString())),
                row => Assert.Equal("idle", row!["message"]!["type"]!.ToString()));
            Assert.DoesNotContain(attached.Messages, m => m.Id == fault.ReplacementId);
            Assert.Empty((await client.GetFromJsonAsync<JsonObject>(path + "/inbox", deadline.Token))!["data"]!.AsArray());
            failures = 0;
            await using var retrySession = Create(); await retrySession.InitializeAsync(deadline.Token);
            await UntilAsync(retrySession, () => retrySession.Messages.Any(m => m.AvailableActions.HasFlag(TurnInlayMessageActionAvailability.Retry)),
                () => retrySession.SubmitAsync("original retry prompt", deadline.Token), deadline.Token);
            var retryOriginal = retrySession.Messages.Select(m => m.Id).ToArray();
            await UntilAsync(retrySession, () => retrySession.State == TurnInlaySessionState.Ready && Texts(retrySession.Messages).Contains("native fixture reply"),
                () => retrySession.RetryLastTurnAsync(deadline.Token), deadline.Token);
            Assert.DoesNotContain(retrySession.Messages, m => retryOriginal.Contains(m.Id));
            Assert.Equal("original retry prompt", Assert.Single(retrySession.Messages.Where(m => m.Role == TurnInlayMessageRole.User)).Parts.OfType<TurnInlayTextMessagePart>().Single().Text);
            await using var reloaded = Create(retrySession.SessionId); await reloaded.InitializeAsync(deadline.Token);
            Assert.Equal(retrySession.Messages.Select(m => m.Id), reloaded.Messages.Select(m => m.Id));
            Assert.Empty((await client.GetFromJsonAsync<JsonObject>($"/api/session/{retrySession.SessionId}/inbox", deadline.Token))!["data"]!.AsArray());
        }
        finally { Directory.Delete(root, true); }
    }

    private sealed class RetryAdmissionFaultHandler(string failure, CancellationTokenSource cancellation, string workspace)
        : DelegatingHandler(new HttpClientHandler { AllowAutoRedirect = false })
    {
        public bool Armed { get; set; }
        public int Stages { get; private set; }
        public int Prompts { get; private set; }
        public int Commits { get; private set; }
        public string? ReplacementId { get; private set; }
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            var path = request.RequestUri!.AbsolutePath;
            if (!Armed) return await base.SendAsync(request, token);
            if (path.EndsWith("/revert/commit")) ++Commits;
            if (path.EndsWith("/revert/stage"))
            {
                ++Stages;
                var response = await base.SendAsync(request, token);
                if (failure == "cancel") cancellation.Cancel();
                return response;
            }
            if (path.EndsWith("/prompt"))
            {
                ++Prompts;
                var body = JsonNode.Parse(await request.Content!.ReadAsStringAsync(token))!.AsObject();
                ReplacementId = body["id"]!.GetValue<string>();
                if (failure == "transport") throw new HttpRequestException("Fixture connection lost before native prompt admission.");
                if (failure == "reject")
                {
                    body["files"] = new JsonArray(new JsonObject { ["uri"] = new Uri(Path.Combine(workspace, "missing-attachment.txt")).AbsoluteUri });
                    request.Content.Dispose(); request.Content = JsonContent.Create(body);
                }
            }
            return await base.SendAsync(request, token);
        }
    }

    [Theory, Trait("Speed", "Slow"), Trait("Risk", "RuntimeSidecar")]
    [InlineData("recover")]
    [InlineData("cancel")]
    [InlineData("nonretryable")]
    public async Task NativeArtifactRetryPersistsProducerFactsAndAllowsIndependentPrompt(string outcome)
    {
        using var isolation = new NativeArtifactEnvironment();
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        var root = Path.Combine(Path.GetTempPath(), "turninlay-native-retry-" + Guid.NewGuid().ToString("N"));
        var workspace = Directory.CreateDirectory(Path.Combine(root, "workspace")).FullName;
        var profile = Directory.CreateDirectory(Path.Combine(root, "profile")).FullName;
        await using var provider = new ScriptedNativeProvider();
        var failures = 0;
        provider.Respond = async (response, body, token) =>
        {
            if (body.Contains("Reply with only the title.", StringComparison.Ordinal)
                || body.Contains("You MUST use this format for your response", StringComparison.Ordinal)
                || Interlocked.CompareExchange(ref failures, 1, 0) != 0) return false;
            if (outcome == "nonretryable")
            {
                response.StatusCode = 400;
                response.ContentType = "application/json";
                await response.OutputStream.WriteAsync(Encoding.UTF8.GetBytes("""{"error":{"message":"fixture invalid request","type":"invalid_request_error"}}"""), token);
                return true;
            }
            response.ContentType = "text/event-stream";
            response.SendChunked = true;
            // Real provider stream parser, durable partial content, then a retryable native network error.
            var chunks = """
                data: {"id":"fixture","object":"chat.completion.chunk","created":1,"model":"probe-model","choices":[{"index":0,"delta":{"role":"assistant","content":"partial fixture text","reasoning_content":"partial fixture reasoning"},"finish_reason":null}]}

                data: {"id":"fixture","object":"chat.completion.chunk","created":1,"model":"probe-model","choices":[{"index":0,"delta":{"tool_calls":[{"index":0,"id":"call_partial_fixture","type":"function","function":{"name":"shell","arguments":"{\"command\":"}}]},"finish_reason":null}]}

                data: {"id":"fixture","object":"chat.completion.chunk","created":1,"model":"probe-model","choices":[{"index":0,"delta":{},"finish_reason":"network_error"}]}

                data: [DONE]


                """;
            await response.OutputStream.WriteAsync(Encoding.UTF8.GetBytes(chunks), token);
            return true;
        };
        try
        {
            await WriteHistoryProviderAsync(profile, provider, deadline.Token);
            TurnInlayRuntimeSession Create(string? id = null) => new(new()
            {
                WorkspacePath = workspace, PrivateSidecarStateRoot = profile, CreateSessionOnStart = id is null,
                ExistingSessionId = id, RestoreLatestAutosaveOnStart = false, PureMode = true,
                PreferredModel = new("native-fixture", "probe-model"),
            });
            await using var session = Create();
            await session.InitializeAsync(deadline.Token);
            if (outcome == "cancel")
            {
                await UntilAsync(session, () => RetryParts(session.Messages).Any(), () => session.SubmitAsync("retry fixture prompt", deadline.Token), deadline.Token);
                await UntilAsync(session, () => session.State == TurnInlaySessionState.Ready
                    && RetryParts(session.Messages).Any(r => r.Disposition is not null), () => session.CancelAsync(deadline.Token), deadline.Token);
            }
            else await UntilAsync(session, () => session.State == TurnInlaySessionState.Ready
                && (outcome == "recover" ? Texts(session.Messages).Contains("native fixture reply") : session.Messages.Any(m => m.Metadata.Failure is not null)),
                () => session.SubmitAsync("retry fixture prompt", deadline.Token), deadline.Token);
            var prompt = Assert.Single(session.Messages.Where(m => m.Role == TurnInlayMessageRole.User));
            Assert.Equal(outcome != "recover", prompt.AvailableActions.HasFlag(TurnInlayMessageActionAvailability.Retry));
            TurnInlayRetryMessagePart? retry = null;
            if (outcome == "nonretryable") Assert.Empty(RetryParts(session.Messages));
            else
            {
                retry = Assert.Single(RetryParts(session.Messages));
                Assert.Equal(1, retry.Attempt); // Producer's next attempt is 2; Core is zero based.
                Assert.Equal(10, retry.MaxRetries);
                Assert.Null(retry.RetryWindow);
                Assert.NotNull(retry.RecordedAt);
                Assert.True(retry.ScheduledAt > retry.RecordedAt);
                Assert.Contains("partial fixture text", Texts(session.Messages));
                Assert.Contains(session.Messages.SelectMany(m => m.Parts.OfType<TurnInlayReasoningMessagePart>()), p => p.Text == "partial fixture reasoning");
                Assert.Contains(session.Messages.SelectMany(m => m.Parts.OfType<TurnInlayToolMessagePart>()), p => p.CallId == "call_partial_fixture" && p.Status != TurnInlayToolStatus.Completed);
                if (outcome == "recover")
                {
                    Assert.Equal(TurnInlayRetryDisposition.Completed, retry.Disposition);
                    Assert.NotNull(retry.StartedAt);
                    Assert.Contains(session.Messages, m => m.Id == retry.NextAttemptMessageId && m.Parts.OfType<TurnInlayTextMessagePart>().Any(p => p.Text == "native fixture reply"));
                    Assert.Equal(2, session.Messages.Count(m => m.Role == TurnInlayMessageRole.Assistant));
                    Assert.All(session.Messages.Where(m => m.Role == TurnInlayMessageRole.Assistant), m => Assert.NotEmpty(m.Parts));
                }
                else
                {
                    Assert.Equal(TurnInlayRetryDisposition.Interrupted, retry.Disposition);
                    Assert.Null(retry.StartedAt);
                    Assert.Null(retry.NextAttemptMessageId);
                }
            }
            if (outcome != "recover") Assert.DoesNotContain(session.TranscriptBaseline.CurrentRows, r => r.Kind == TurnInlayTranscriptSemanticRowKind.Final);
            await using var attached = Create(session.SessionId);
            await attached.InitializeAsync(deadline.Token);
            Assert.Equal(RetryParts(session.Messages), RetryParts(attached.Messages));
            Assert.Equal(Texts(session.Messages), Texts(attached.Messages));
            Assert.Equal(session.Messages.SelectMany(m => m.Parts.OfType<TurnInlayToolMessagePart>()).Select(p => (p.CallId, p.Status)),
                attached.Messages.SelectMany(m => m.Parts.OfType<TurnInlayToolMessagePart>()).Select(p => (p.CallId, p.Status)));
            Assert.Equal(outcome != "recover", attached.Messages.Single(m => m.Id == prompt.Id).AvailableActions.HasFlag(TurnInlayMessageActionAvailability.Retry));
            await UntilAsync(session, () => session.State == TurnInlaySessionState.Ready && session.TranscriptBaseline.Regions.Count == 1,
                () => session.ExecuteRuntimeActionAsync(TurnInlayRuntimeActionKind.Compact, deadline.Token), deadline.Token);
            session.AttachTranscriptPresentation(this);
            await session.SelectCompactionRegionAsync(Assert.Single(session.TranscriptBaseline.Regions), deadline.Token);
            Assert.Equal(TurnInlayCompactionRegionBodyStatus.Complete, session.SelectedCompactionRegion.Status);
            Assert.Equal(retry is null ? [] : new[] { retry }, RetryParts(session.SelectedCompactionRegion.Messages));
            Assert.DoesNotContain(session.SelectedCompactionRegion.Messages, m => m.AvailableActions.HasFlag(TurnInlayMessageActionAvailability.Retry));
            await session.SelectCompactionRegionAsync(null, deadline.Token);
            await UntilAsync(session, () => session.State == TurnInlaySessionState.Ready && Texts(session.Messages).Contains("native fixture reply"),
                () => session.SubmitAsync("independent fixture prompt", deadline.Token), deadline.Token);
            Assert.DoesNotContain(session.Messages, m => m.AvailableActions.HasFlag(TurnInlayMessageActionAvailability.Retry));
            Assert.Equal(1, failures);
        }
        finally { Directory.Delete(root, true); }
    }

    private static TurnInlayRetryMessagePart[] RetryParts(IEnumerable<TurnInlayMessage> messages) =>
        messages.SelectMany(m => m.Parts.OfType<TurnInlayRetryMessagePart>()).ToArray();

    private static async Task WriteHistoryProviderAsync(string profile, ScriptedNativeProvider provider, CancellationToken token)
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
        }), token);
    }
}
