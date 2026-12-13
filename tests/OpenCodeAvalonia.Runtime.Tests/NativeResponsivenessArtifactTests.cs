using System.Collections.Concurrent;
using System.Text.Json;

namespace OpenCodeAvalonia.Runtime.Tests;

public sealed partial class NativeArtifactTests
{
    [Fact, Trait("Speed", "Slow"), Trait("Risk", "RuntimeSidecar")]
    public async Task NativeArtifactCapturedTargetAndOrdinaryToolStreamAvoidRedundantModelAndBackgroundReads()
    {
        using var isolation = new NativeArtifactEnvironment();
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        var root = Path.Combine(Path.GetTempPath(), "oca-responsive-" + Guid.NewGuid().ToString("N"));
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
            await using var session = new OpenCodeRuntimeSession(new()
            {
                WorkspacePath = workspace, PrivateSidecarStateRoot = profile, CreateSessionOnStart = true,
                RestoreLatestAutosaveOnStart = false, PureMode = true, PreferredModel = new("native-fixture", "probe-model"),
            }, null, httpClientFactory: endpoint => new(new NativeRequestCounter(requests)) { BaseAddress = endpoint });
            await session.InitializeAsync(deadline.Token);
            await UntilAsync(session, () => session.Capabilities.AvailableModels.Any(model => model.ProviderId == "native-fixture" && model.ModelId == "probe-model"),
                () => Task.CompletedTask, deadline.Token);
            var initialBackgroundReads = requests.Count(request => request.Path.EndsWith("/background"));
            var invalidFlags = new ConcurrentQueue<OpenCodeSessionChangeKind>();
            session.Changed += (_, args) =>
            {
                if (args.Kind.HasFlag(OpenCodeSessionChangeKind.Transcript)
                    && (args.Kind & (OpenCodeSessionChangeKind.Approval | OpenCodeSessionChangeKind.Question | OpenCodeSessionChangeKind.Children)) != 0)
                    invalidFlags.Enqueue(args.Kind);
            };
            await UntilAsync(session, () => session.State == OpenCodeSessionState.Ready && Texts(session.Messages).Contains("responsive complete"),
                () => session.SubmitAsync(new OpenCodePromptSubmission("ordinary-tool", []) { Model = session.Capabilities.CurrentModel }, deadline.Token), deadline.Token);
            Assert.Contains(session.Messages.SelectMany(message => message.Parts).OfType<OpenCodeToolMessagePart>(),
                tool => tool.Status == OpenCodeToolStatus.Completed && tool.Summary == "responsive-fixture");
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
