using System.Text;
using System.Text.Json;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;

namespace OpenCodeAvalonia.Runtime.Tests;

public sealed partial class NativeArtifactTests
{
    [Fact, Trait("Speed", "Slow"), Trait("Risk", "RuntimeSidecar")]
    public async Task NativeArtifactRetryPreparationFailurePreservesRedoAndSuccessfulRetryReplacesOriginal()
    {
        using var isolation = new NativeArtifactEnvironment();
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        var root = Path.Combine(Path.GetTempPath(), "oca-native-retry-admission-" + Guid.NewGuid().ToString("N"));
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
            OpenCodeRuntimeSession Create(string? id = null) => new(new()
            {
                WorkspacePath = workspace, PrivateSidecarStateRoot = profile, ExistingSessionId = id,
                CreateSessionOnStart = id is null, RestoreLatestAutosaveOnStart = false, PureMode = true,
                PreferredModel = new("native-fixture", "probe-model"),
            }, null, sidecarLeaseProvider: leases);
            await using var session = Create(); await session.InitializeAsync(deadline.Token);
            await UntilAsync(session, () => session.Messages.Any(m => m.AvailableActions.HasFlag(OpenCodeMessageActionAvailability.Retry)),
                () => session.SubmitAsync("original retry prompt", deadline.Token), deadline.Token);
            var original = session.Messages.Select(m => m.Id).ToArray();
            var prompt = session.Messages.Single(m => m.Role == OpenCodeMessageRole.User).Id;
            using var client = new HttpClient { BaseAddress = leases.Leases[0].Endpoint };
            OpenCodeSidecarConnectionSecurity.ApplyAuthorization(client, leases.Leases[0].Credentials);
            var path = $"/api/session/{session.SessionId}";
            using (var stage = await client.PostAsJsonAsync(path + "/revert/stage", new { messageID = prompt, files = true }, deadline.Token))
                Assert.True(stage.IsSuccessStatusCode);
            var replacement = OpenCodeRuntimeSession.CreateId("msg_");
            using (var rejected = await client.PostAsJsonAsync(path + "/prompt", new { id = replacement, text = "replacement",
                files = new[] { new { uri = new Uri(Path.Combine(workspace, "missing-attachment.txt")).AbsoluteUri } } }, deadline.Token))
                Assert.Equal(HttpStatusCode.BadRequest, rejected.StatusCode);
            var info = (await client.GetFromJsonAsync<JsonObject>(path, deadline.Token))!["data"]!;
            Assert.Equal(prompt, info["revert"]!["messageID"]!.GetValue<string>());
            await using var attached = Create(session.SessionId); await attached.InitializeAsync(deadline.Token);
            Assert.Empty(attached.Messages);
            await UntilAsync(attached, () => attached.Messages.Select(m => m.Id).SequenceEqual(original),
                () => attached.ExecuteRuntimeActionAsync(OpenCodeRuntimeActionKind.Redo, deadline.Token), deadline.Token);
            Assert.DoesNotContain(attached.Messages, m => m.Id == replacement);
            await UntilAsync(attached, () => attached.State == OpenCodeSessionState.Ready && Texts(attached.Messages).Contains("native fixture reply"),
                () => attached.RetryLastTurnAsync(deadline.Token), deadline.Token);
            Assert.DoesNotContain(attached.Messages, m => original.Contains(m.Id));
            Assert.Equal("original retry prompt", Assert.Single(attached.Messages.Where(m => m.Role == OpenCodeMessageRole.User)).Parts.OfType<OpenCodeTextMessagePart>().Single().Text);
            await using var reloaded = Create(session.SessionId); await reloaded.InitializeAsync(deadline.Token);
            Assert.Equal(attached.Messages.Select(m => m.Id), reloaded.Messages.Select(m => m.Id));
            Assert.Empty((await client.GetFromJsonAsync<JsonObject>(path + "/inbox", deadline.Token))!["data"]!.AsArray());
        }
        finally { Directory.Delete(root, true); }
    }

    [Theory, Trait("Speed", "Slow"), Trait("Risk", "RuntimeSidecar")]
    [InlineData("recover")]
    [InlineData("cancel")]
    [InlineData("nonretryable")]
    public async Task NativeArtifactRetryPersistsProducerFactsAndAllowsIndependentPrompt(string outcome)
    {
        using var isolation = new NativeArtifactEnvironment();
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        var root = Path.Combine(Path.GetTempPath(), "oca-native-retry-" + Guid.NewGuid().ToString("N"));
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
            OpenCodeRuntimeSession Create(string? id = null) => new(new()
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
                await UntilAsync(session, () => session.State == OpenCodeSessionState.Ready
                    && RetryParts(session.Messages).Any(r => r.Disposition is not null), () => session.CancelAsync(deadline.Token), deadline.Token);
            }
            else await UntilAsync(session, () => session.State == OpenCodeSessionState.Ready
                && (outcome == "recover" ? Texts(session.Messages).Contains("native fixture reply") : session.Messages.Any(m => m.Metadata.Failure is not null)),
                () => session.SubmitAsync("retry fixture prompt", deadline.Token), deadline.Token);
            var prompt = Assert.Single(session.Messages.Where(m => m.Role == OpenCodeMessageRole.User));
            Assert.Equal(outcome != "recover", prompt.AvailableActions.HasFlag(OpenCodeMessageActionAvailability.Retry));
            OpenCodeRetryMessagePart? retry = null;
            if (outcome == "nonretryable") Assert.Empty(RetryParts(session.Messages));
            else
            {
                retry = Assert.Single(RetryParts(session.Messages));
                Assert.Equal(1, retry.Attempt); // Producer's next attempt is 2; Core is zero based.
                Assert.Equal(10, retry.MaxRetries);
                Assert.NotNull(retry.RecordedAt);
                Assert.True(retry.ScheduledAt > retry.RecordedAt);
                Assert.Contains("partial fixture text", Texts(session.Messages));
                Assert.Contains(session.Messages.SelectMany(m => m.Parts.OfType<OpenCodeReasoningMessagePart>()), p => p.Text == "partial fixture reasoning");
                Assert.Contains(session.Messages.SelectMany(m => m.Parts.OfType<OpenCodeToolMessagePart>()), p => p.CallId == "call_partial_fixture" && p.Status != OpenCodeToolStatus.Completed);
                if (outcome == "recover")
                {
                    Assert.Equal(OpenCodeRetryDisposition.Completed, retry.Disposition);
                    Assert.NotNull(retry.StartedAt);
                    Assert.Contains(session.Messages, m => m.Id == retry.NextAttemptMessageId && m.Parts.OfType<OpenCodeTextMessagePart>().Any(p => p.Text == "native fixture reply"));
                    Assert.Equal(2, session.Messages.Count(m => m.Role == OpenCodeMessageRole.Assistant));
                    Assert.All(session.Messages.Where(m => m.Role == OpenCodeMessageRole.Assistant), m => Assert.NotEmpty(m.Parts));
                }
                else
                {
                    Assert.Equal(OpenCodeRetryDisposition.Interrupted, retry.Disposition);
                    Assert.Null(retry.StartedAt);
                    Assert.Null(retry.NextAttemptMessageId);
                }
            }
            if (outcome != "recover") Assert.DoesNotContain(session.TranscriptBaseline.CurrentRows, r => r.Kind == OpenCodeTranscriptSemanticRowKind.Final);
            await using var attached = Create(session.SessionId);
            await attached.InitializeAsync(deadline.Token);
            Assert.Equal(RetryParts(session.Messages), RetryParts(attached.Messages));
            Assert.Equal(Texts(session.Messages), Texts(attached.Messages));
            Assert.Equal(session.Messages.SelectMany(m => m.Parts.OfType<OpenCodeToolMessagePart>()).Select(p => (p.CallId, p.Status)),
                attached.Messages.SelectMany(m => m.Parts.OfType<OpenCodeToolMessagePart>()).Select(p => (p.CallId, p.Status)));
            Assert.Equal(outcome != "recover", attached.Messages.Single(m => m.Id == prompt.Id).AvailableActions.HasFlag(OpenCodeMessageActionAvailability.Retry));
            await UntilAsync(session, () => session.State == OpenCodeSessionState.Ready && session.TranscriptBaseline.Regions.Count == 1,
                () => session.ExecuteRuntimeActionAsync(OpenCodeRuntimeActionKind.Compact, deadline.Token), deadline.Token);
            session.AttachTranscriptPresentation(this);
            await session.SelectCompactionRegionAsync(Assert.Single(session.TranscriptBaseline.Regions), deadline.Token);
            Assert.Equal(OpenCodeCompactionRegionBodyStatus.Complete, session.SelectedCompactionRegion.Status);
            Assert.Equal(retry is null ? [] : new[] { retry }, RetryParts(session.SelectedCompactionRegion.Messages));
            Assert.DoesNotContain(session.SelectedCompactionRegion.Messages, m => m.AvailableActions.HasFlag(OpenCodeMessageActionAvailability.Retry));
            await session.SelectCompactionRegionAsync(null, deadline.Token);
            await UntilAsync(session, () => session.State == OpenCodeSessionState.Ready && Texts(session.Messages).Contains("native fixture reply"),
                () => session.SubmitAsync("independent fixture prompt", deadline.Token), deadline.Token);
            Assert.DoesNotContain(session.Messages, m => m.AvailableActions.HasFlag(OpenCodeMessageActionAvailability.Retry));
            Assert.Equal(1, failures);
        }
        finally { Directory.Delete(root, true); }
    }

    private static OpenCodeRetryMessagePart[] RetryParts(IEnumerable<OpenCodeMessage> messages) =>
        messages.SelectMany(m => m.Parts.OfType<OpenCodeRetryMessagePart>()).ToArray();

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
