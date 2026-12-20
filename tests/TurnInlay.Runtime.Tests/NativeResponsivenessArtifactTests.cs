using System.Collections.Concurrent;
using System.Text;
using System.Text.Json;

namespace TurnInlay.Runtime.Tests;

public sealed partial class NativeArtifactTests
{
    [Fact, Trait("Speed", "Slow"), Trait("Risk", "RuntimeSidecar")]
    public async Task NativeArtifactMidStreamAttachReadsLivePrefixAndSettlesWithOneCompleteAnswer()
    {
        using var isolation = new NativeArtifactEnvironment();
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        var root = Directory.CreateTempSubdirectory("turninlay-attach-");
        var profile = Path.Combine(root.FullName, "profile");
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var provider = new ScriptedNativeProvider();
        provider.Respond = async (response, body, token) =>
        {
            if (body.Contains("Reply with only the title.", StringComparison.Ordinal)) return false;
            response.ContentType = "text/event-stream";
            response.SendChunked = true;
            async Task Chunk(string text, string? finish = null)
            {
                var chunk = JsonSerializer.Serialize(new { id = "fixture", @object = "chat.completion.chunk", created = 1, model = "probe-model",
                    choices = new[] { new { index = 0, delta = new { role = "assistant", content = text }, finish_reason = finish } } });
                await response.OutputStream.WriteAsync(Encoding.UTF8.GetBytes($"data: {chunk}\n\n"), token);
            }
            await Chunk("First half");
            await response.OutputStream.FlushAsync(token);
            await release.Task.WaitAsync(token);
            await Chunk(" and second half");
            await Chunk("", "stop");
            await response.OutputStream.WriteAsync("data: [DONE]\n\n"u8.ToArray(), token);
            return true;
        };
        try
        {
            await WriteHistoryProviderAsync(profile, provider, deadline.Token);
            var config = new TurnInlayRuntimeConfiguration
            {
                WorkspacePath = root.CreateSubdirectory("workspace").FullName, PrivateSidecarStateRoot = profile,
                RestoreLatestAutosaveOnStart = false, PureMode = true, PreferredModel = new("native-fixture", "probe-model"),
            };
            await using var owner = new TurnInlayRuntimeSession(config);
            await owner.InitializeAsync(deadline.Token);
            await UntilAsync(owner, () => Texts(owner.Messages).Contains("First half"),
                () => owner.SubmitAsync("stream fixture", deadline.Token), deadline.Token);
            await using var attached = new TurnInlayRuntimeSession(config with { ExistingSessionId = owner.SessionId });
            await attached.InitializeAsync(deadline.Token);
            Assert.Contains("First half", Texts(attached.Messages));
            release.TrySetResult();
            foreach (var session in new[] { owner, attached })
            {
                await UntilAsync(session, () => session.State == TurnInlaySessionState.Ready, () => Task.CompletedTask, deadline.Token);
                Assert.Equal("First half and second half", Assert.Single(Texts(session.Messages.Where(m => m.Role == TurnInlayMessageRole.Assistant))));
            }
        }
        finally { release.TrySetResult(); root.Delete(true); }
    }

    [Fact, Trait("Speed", "Slow"), Trait("Risk", "RuntimeSidecar")]
    public async Task NativeArtifactCapturedTargetAndOrdinaryToolStreamAvoidRedundantModelAndBackgroundReads()
    {
        using var isolation = new NativeArtifactEnvironment();
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        var root = Path.Combine(Path.GetTempPath(), "turninlay-responsive-" + Guid.NewGuid().ToString("N"));
        var workspace = Directory.CreateDirectory(Path.Combine(root, "workspace")).FullName;
        var profile = Directory.CreateDirectory(Path.Combine(root, "profile")).FullName;
        await using var provider = new ScriptedNativeProvider();
        provider.Reply = body => body["messages"]!.AsArray().Last()!["content"]?.ToString() == "ordinary-tool"
            ? (null, "shell", new { command = "printf responsive-fixture" }) : ("responsive complete", null, null);
        try
        {
            await File.WriteAllTextAsync(Path.Combine(workspace, "fixture.txt"), "fixture", deadline.Token);
            Directory.CreateDirectory(Path.Combine(profile, "config"));
            await File.WriteAllTextAsync(Path.Combine(profile, "config", "opencode.json"), JsonSerializer.Serialize(new
            {
                model = "native-fixture/probe-model",
                permissions = new[] { new { action = "shell", resource = "*", effect = "allow" } },
                providers = new Dictionary<string, object> { ["native-fixture"] = new
                {
                    name = "Native fixture", package = "@opencode/ai/providers/openai-compatible",
                    settings = new { apiKey = "fixture-only", baseURL = provider.Url + "v1" },
                    models = new Dictionary<string, object> { ["probe-model"] = new { name = "Probe", limit = new { context = 64000, output = 4096 } } },
                } },
            }), deadline.Token);
            var requests = new ConcurrentQueue<(HttpMethod Method, string Path)>();
            await using var session = new TurnInlayRuntimeSession(new()
            {
                WorkspacePath = workspace, PrivateSidecarStateRoot = profile, CreateSessionOnStart = true,
                RestoreLatestAutosaveOnStart = false, PureMode = true, PreferredModel = new("native-fixture", "probe-model"),
            }, null, httpClientFactory: endpoint => new(new NativeRequestCounter(requests)) { BaseAddress = endpoint });
            await session.InitializeAsync(deadline.Token);
            await UntilAsync(session, () => session.Capabilities.AvailableModels.Any(model => model.ProviderId == "native-fixture" && model.ModelId == "probe-model"),
                () => Task.CompletedTask, deadline.Token);
            var initialBackgroundReads = requests.Count(request => request.Path.EndsWith("/background"));
            var invalidFlags = new ConcurrentQueue<TurnInlaySessionChangeKind>();
            session.Changed += (_, args) =>
            {
                if (args.Kind.HasFlag(TurnInlaySessionChangeKind.Transcript)
                    && (args.Kind & (TurnInlaySessionChangeKind.Approval | TurnInlaySessionChangeKind.Question | TurnInlaySessionChangeKind.Children)) != 0)
                    invalidFlags.Enqueue(args.Kind);
            };
            await UntilAsync(session, () => session.State == TurnInlaySessionState.Ready && Texts(session.Messages).Contains("responsive complete"),
                () => session.SubmitAsync(new TurnInlayPromptSubmission("ordinary-tool", []) { Model = session.Capabilities.CurrentModel }, deadline.Token), deadline.Token);
            Assert.Contains(session.Messages.SelectMany(message => message.Parts).OfType<TurnInlayToolMessagePart>(),
                tool => tool.Status == TurnInlayToolStatus.Completed && tool.Summary == "responsive-fixture");
            Assert.DoesNotContain(requests, request => request.Method == HttpMethod.Post && request.Path.EndsWith("/model"));
            Assert.Equal(initialBackgroundReads, requests.Count(request => request.Path.EndsWith("/background")));
            Assert.Empty(invalidFlags);
            Assert.NotEmpty(await session.SearchFilesAsync("", cancellationToken: deadline.Token));
            Assert.NotNull(await session.GetSessionAsync(session.SessionId, deadline.Token));
        }
        finally { Directory.Delete(root, true); }
    }

    private sealed class NativeRequestCounter(ConcurrentQueue<(HttpMethod Method, string Path)> requests)
        : DelegatingHandler(new SocketsHttpHandler { AllowAutoRedirect = false })
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            requests.Enqueue((request.Method, request.RequestUri!.AbsolutePath));
            return base.SendAsync(request, cancellationToken);
        }
    }
}
