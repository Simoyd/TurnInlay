using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;

namespace OpenCodeAvalonia.Runtime.Native.Tests;

public sealed class NativeArtifactTests
{
    [Fact, Trait("Speed", "Slow"), Trait("Risk", "RuntimeSidecar")]
    public async Task NativeArtifactCreatesStreamsContextAndRecallsCompactedHistory()
    {
        // Fail closed on missing selected artifact; never substitute an ambient/source sidecar.
        Assert.False(string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT")));
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        var root = Path.Combine(Path.GetTempPath(), "oca-native-test-" + Guid.NewGuid().ToString("N"));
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
            await using var session = new OpenCodeRuntimeSession(new()
            {
                WorkspacePath = workspace, PrivateSidecarStateRoot = profile,
                CreateSessionOnStart = true, RestoreLatestAutosaveOnStart = false, PureMode = true,
                PreferredModel = new("native-fixture", "probe-model"),
            });
            await session.InitializeAsync(deadline.Token);
            Assert.Equal(OpenCodeSessionState.Ready, session.State);
            Assert.Contains(await session.ListSessionsAsync(cancellationToken: deadline.Token), s => s.Reference.SessionId == session.SessionId);
            Assert.Contains(session.Capabilities.AvailableModels, m => m.ProviderId == "native-fixture" && m.ModelId == "probe-model");
            Assert.NotEmpty(session.Capabilities.AvailableAgents);

            var before = provider.Bodies.Count;
            await session.AppendVisibleContextAsync(new("visible fixture context"), deadline.Token);
            Assert.Contains(Texts(session.Messages), t => t == "visible fixture context");
            Assert.Equal(before, provider.Bodies.Count);
            // Absent optional label must be omitted, not serialized as null (native schema rejects null).
            await session.StageContextAsync(new("private staged fixture context") { Id = "fixture-stage" }, deadline.Token);
            Assert.Equal(1, session.StagedContextStatus.Count);
            await UntilAsync(session, () => session.State == OpenCodeSessionState.Ready && Texts(session.Messages).Contains("native fixture reply"),
                () => session.SubmitAsync("native fixture prompt", deadline.Token), deadline.Token);
            Assert.Contains(provider.Bodies, body => body.Contains("private staged fixture context", StringComparison.Ordinal));
            Assert.DoesNotContain(Texts(session.Messages), t => t.Contains("private staged fixture context", StringComparison.Ordinal));
            Assert.Equal(0, session.StagedContextStatus.Count);

            var snapshot = await session.ExportSnapshotAsync(deadline.Token);
            Assert.Equal(3, snapshot.SchemaVersion);
            var serialized = JsonSerializer.Serialize(snapshot);
            Assert.DoesNotContain("private staged fixture context", serialized);
            Assert.DoesNotContain("native fixture reply", serialized);
            Assert.DoesNotContain("visible fixture context", serialized);

            await UntilAsync(session, () => session.State == OpenCodeSessionState.Ready && session.TranscriptBaseline.Regions.Count > 0,
                async () => await session.ExecuteRuntimeActionAsync(OpenCodeRuntimeActionKind.Compact, deadline.Token), deadline.Token);
            var owner = new object();
            session.AttachTranscriptPresentation(owner);
            Assert.Throws<InvalidOperationException>(() => session.AttachTranscriptPresentation(new object()));
            await session.SelectCompactionRegionAsync(Assert.Single(session.TranscriptBaseline.Regions), deadline.Token);
            Assert.Equal(OpenCodeCompactionRegionBodyStatus.Complete, session.SelectedCompactionRegion.Status);
            Assert.Contains("native fixture prompt", Texts(session.SelectedCompactionRegion.Messages));
            Assert.Contains("native fixture reply", Texts(session.SelectedCompactionRegion.Messages));
            Assert.DoesNotContain(Texts(session.SelectedCompactionRegion.Messages), t => t.Contains("private staged fixture context", StringComparison.Ordinal));
            session.DetachTranscriptPresentation(owner);
            await session.DrainPresentationAsync(deadline.Token);
            Assert.Empty(session.SelectedCompactionRegion.Messages);

            // A second provider attempt must not receive the consumed private item again.
            var requests = provider.Bodies.Count;
            var replies = Texts(session.Messages).Count(t => t == "native fixture reply");
            await UntilAsync(session, () => session.State == OpenCodeSessionState.Ready && Texts(session.Messages).Count(t => t == "native fixture reply") > replies,
                () => session.SubmitAsync("second native fixture prompt", deadline.Token), deadline.Token);
            Assert.DoesNotContain(provider.Bodies.Skip(requests), body => body.Contains("private staged fixture context", StringComparison.Ordinal));

            await using var attached = new OpenCodeRuntimeSession(new()
            {
                WorkspacePath = workspace, PrivateSidecarStateRoot = profile, ExistingSessionId = session.SessionId,
                RestoreLatestAutosaveOnStart = false, PureMode = true,
            });
            await attached.InitializeAsync(deadline.Token);
            Assert.Equal(session.SessionId, attached.SessionId);
            Assert.Contains("second native fixture prompt", Texts(attached.Messages));
            Assert.Equal(session.TranscriptBaseline.Regions, attached.TranscriptBaseline.Regions);
        }
        finally { Directory.Delete(root, recursive: true); }
    }

    internal static IEnumerable<string> Texts(IEnumerable<OpenCodeMessage> messages) =>
        messages.SelectMany(m => m.Parts.OfType<OpenCodeTextMessagePart>()).Select(p => p.Text);

    internal static async Task UntilAsync(OpenCodeRuntimeSession session, Func<bool> predicate, Func<Task> action, CancellationToken token)
    {
        var complete = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        void Changed(object? sender, OpenCodeSessionChangedEventArgs args)
        {
            if (session.State == OpenCodeSessionState.Faulted) complete.TrySetException(new InvalidOperationException(session.LastError));
            else if (predicate()) complete.TrySetResult();
        }
        session.Changed += Changed;
        try
        {
            await action();
            Changed(null, new(OpenCodeSessionChangeKind.All));
            await complete.Task.WaitAsync(token);
        }
        finally { session.Changed -= Changed; }
    }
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
                    using var document = JsonDocument.Parse(body);
                    var streaming = document.RootElement.TryGetProperty("stream", out var stream) && stream.GetBoolean();
                    var text = body.Contains("You MUST use this format for your response", StringComparison.Ordinal)
                        ? "## Objective\n- Verify native fixture behavior.\n\n## Requirements\n- Scripted fixture data only.\n\n## Decisions\n- Native protocol.\n\n## Work State\n### Completed\n- Fixture prompt.\n### Active\n- Recall.\n### Blocked\n- (none)\n\n## Next Move\n1. Verify recall.\n\n## Relevant Files\n- (none)\n\n## Important Context\n- Fixture only."
                        : body.Contains("Reply with only the title.", StringComparison.Ordinal) ? "fixture session title" : "native fixture reply";
                    var encoded = JsonSerializer.Serialize(text);
                    var data = streaming
                        ? $"data: {{\"id\":\"fixture\",\"object\":\"chat.completion.chunk\",\"created\":1,\"model\":\"probe-model\",\"choices\":[{{\"index\":0,\"delta\":{{\"role\":\"assistant\",\"content\":{encoded}}},\"finish_reason\":null}}]}}\n\ndata: {{\"id\":\"fixture\",\"object\":\"chat.completion.chunk\",\"created\":1,\"model\":\"probe-model\",\"choices\":[{{\"index\":0,\"delta\":{{}},\"finish_reason\":\"stop\"}}],\"usage\":{{\"prompt_tokens\":10,\"completion_tokens\":3,\"total_tokens\":13}}}}\n\ndata: [DONE]\n\n"
                        : $"{{\"id\":\"fixture\",\"object\":\"chat.completion\",\"created\":1,\"model\":\"probe-model\",\"choices\":[{{\"index\":0,\"message\":{{\"role\":\"assistant\",\"content\":{encoded}}},\"finish_reason\":\"stop\"}}],\"usage\":{{\"prompt_tokens\":10,\"completion_tokens\":3,\"total_tokens\":13}}}}";
                    context.Response.ContentType = streaming ? "text/event-stream" : "application/json";
                    await context.Response.OutputStream.WriteAsync(Encoding.UTF8.GetBytes(data), _lifetime.Token);
                }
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
