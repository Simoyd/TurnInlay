using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace TurnInlay.Runtime.Tests;

public sealed partial class NativeArtifactTests
{
    // 28 Mi UTF-16 units encode to 84 MiB of raw UTF-8, above the former transport bound.
    // Fixtures stream repeated blocks; they do not build body-sized JSON/envelope strings.
    private const int LargeBodyCharacters = 28 * 1024 * 1024;
    private static async Task WriteLargeTextAsync(Stream stream, CancellationToken token)
    {
        var block = Encoding.UTF8.GetBytes(new string('\u4e2d', 4096));
        for (var i = 0; i < LargeBodyCharacters / 4096; i++) await stream.WriteAsync(block, token);
        await stream.WriteAsync("END-native-large"u8.ToArray(), token);
    }
    private static void AssertLargeText(string text)
    {
        Assert.Equal(LargeBodyCharacters + "END-native-large".Length, text.Length);
        Assert.True(text.AsSpan(0, LargeBodyCharacters).IndexOfAnyExcept('\u4e2d') < 0);
        Assert.EndsWith("END-native-large", text);
    }

    [Fact, Trait("Speed", "Slow"), Trait("Risk", "RuntimeSidecar")]
    public async Task NativeArtifactLargeLiveEventAndOrdinaryHttpBodyPreserveCompleteText()
    {
        using var isolation = new NativeArtifactEnvironment();
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        var root = Path.Combine(Path.GetTempPath(), "turninlay-native-large-live-" + Guid.NewGuid().ToString("N"));
        var workspace = Directory.CreateDirectory(Path.Combine(root, "workspace")).FullName;
        var profile = Directory.CreateDirectory(Path.Combine(root, "profile")).FullName;
        await using var provider = new ScriptedNativeProvider();
        provider.Respond = async (response, body, token) =>
        {
            if (body.Contains("Reply with only the title.", StringComparison.Ordinal)) return false;
            response.ContentType = "text/event-stream"; response.SendChunked = true;
            var prefix = Encoding.UTF8.GetBytes("data: {\"id\":\"fixture\",\"object\":\"chat.completion.chunk\",\"created\":1,\"model\":\"probe-model\",\"choices\":[{\"index\":0,\"delta\":{\"role\":\"assistant\",\"content\":\"");
            var block = Encoding.UTF8.GetBytes(new string('\u4e2d', 1024 * 1024));
            // Provider-input SSE has its own native 10 MiB bound, outside the runtime
            // transcript contract. Ordinary provider chunks still produce one >80 MiB
            // durable session.text.ended event and persisted body at the sidecar boundary.
            for (var i = 0; i < 28; i++)
            {
                await response.OutputStream.WriteAsync(prefix, token);
                await response.OutputStream.WriteAsync(block, token);
                await response.OutputStream.WriteAsync("\"},\"finish_reason\":null}]}\n\n"u8.ToArray(), token);
            }
            await response.OutputStream.WriteAsync(prefix, token);
            await response.OutputStream.WriteAsync("END-native-large"u8.ToArray(), token);
            await response.OutputStream.WriteAsync(Encoding.UTF8.GetBytes("\"},\"finish_reason\":null}]}\n\ndata: {\"id\":\"fixture\",\"object\":\"chat.completion.chunk\",\"created\":1,\"model\":\"probe-model\",\"choices\":[{\"index\":0,\"delta\":{},\"finish_reason\":\"stop\"}]}\n\ndata: [DONE]\n\n"), token);
            return true;
        };
        try
        {
            await WriteHistoryProviderAsync(profile, provider, deadline.Token);
            await using var session = new TurnInlayRuntimeSession(new()
            {
                WorkspacePath = workspace, PrivateSidecarStateRoot = profile, CreateSessionOnStart = true,
                RestoreLatestAutosaveOnStart = false, PureMode = true, PreferredModel = new("native-fixture", "probe-model"),
            });
            await session.InitializeAsync(deadline.Token);
            Assert.Equal(TurnInlayRuntimeAcquisitionKind.BuiltInCurrentRid, session.AcquisitionKind);
            await UntilAsync(session, () => session.State == TurnInlaySessionState.Ready
                && (session.LastError is not null || session.Messages.Any(m => m.Role == TurnInlayMessageRole.Assistant && m.Metadata.CompletedAt is not null)),
                () => session.SubmitAsync("large fixture prompt", deadline.Token), deadline.Token);
            Assert.True(session.LastError is null, session.LastError);
            AssertLargeText(Assert.Single(Texts(session.Messages.Where(m => m.Role == TurnInlayMessageRole.Assistant))));
            await using var attached = new TurnInlayRuntimeSession(new()
            {
                WorkspacePath = workspace, PrivateSidecarStateRoot = profile, ExistingSessionId = session.SessionId,
                RestoreLatestAutosaveOnStart = false, PureMode = true,
            });
            await attached.InitializeAsync(deadline.Token);
            AssertLargeText(Assert.Single(Texts(attached.Messages.Where(m => m.Role == TurnInlayMessageRole.Assistant))));
            Assert.Equal(session.Messages.Select(m => m.Id), attached.Messages.Select(m => m.Id));
        }
        finally { Directory.Delete(root, true); }
    }

    [Fact, Trait("Speed", "Slow"), Trait("Risk", "RuntimeSidecar")]
    public async Task NativeArtifactLargeSelectedRegionAndMultipleSummariesAreComplete()
    {
        using var isolation = new NativeArtifactEnvironment();
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        var root = Path.Combine(Path.GetTempPath(), "turninlay-native-large-history-" + Guid.NewGuid().ToString("N"));
        var workspace = Directory.CreateDirectory(Path.Combine(root, "workspace")).FullName;
        var profile = Directory.CreateDirectory(Path.Combine(root, "profile")).FullName;
        try
        {
            var leases = new RecordingLeaseProvider();
            await using var bootstrap = new TurnInlayRuntimeSession(new()
            {
                WorkspacePath = workspace, PrivateSidecarStateRoot = profile, RestoreLatestAutosaveOnStart = false, PureMode = true,
            }, null, sidecarLeaseProvider: leases);
            await bootstrap.InitializeAsync(deadline.Token);
            using var client = new HttpClient { BaseAddress = leases.Leases[0].Endpoint };
            TurnInlaySidecarConnectionSecurity.ApplyAuthorization(client, leases.Leases[0].Credentials);
            var info = NativeWire.Info(); info["id"] = TurnInlayRuntimeSession.CreateId("ses_");
            info["location"]!["directory"] = workspace;
            var summaryPrefix = string.Concat(Enumerable.Repeat("\U0001F600", 38)) + "s";
            var summary = "  " + summaryPrefix + new string('s', 30) + "\n full ending";
            var first = NativeHistoryTests.Summary("msg_large_compact", summary);
            var second = NativeHistoryTests.Summary("msg_second_compact", "second full summary");
            var prefix = "{\"info\":" + info.ToJsonString() + ",\"location\":{\"directory\":" + JsonSerializer.Serialize(workspace)
                + "},\"messages\":[{\"id\":\"msg_large\",\"type\":\"assistant\",\"agent\":\"build\",\"model\":{\"providerID\":\"fixture\",\"id\":\"model\"},\"time\":{\"created\":1,\"completed\":2},\"content\":[{\"type\":\"text\",\"text\":\"";
            var suffix = "\"}]}," + first.ToJsonString() + "," + second.ToJsonString() + "]}";
            using var response = await client.PostAsync("/api/experimental/session/import", new LargeImportContent(prefix, suffix)
                { Headers = { ContentType = new("application/json") } }, deadline.Token);
            Assert.True(response.IsSuccessStatusCode, $"Native canonical fixture import failed ({(int)response.StatusCode}).");
            var imported = await response.Content.ReadFromJsonAsync<JsonObject>(deadline.Token);
            await using var session = new TurnInlayRuntimeSession(new()
            {
                WorkspacePath = workspace, PrivateSidecarStateRoot = profile, ExistingSessionId = imported!["data"]!["id"]!.GetValue<string>(),
                RestoreLatestAutosaveOnStart = false, PureMode = true,
            });
            await session.InitializeAsync(deadline.Token);
            Assert.Equal("second full summary", Assert.Single(Texts(session.Messages)));
            Assert.Equal(2, session.TranscriptBaseline.Regions.Count);
            var a = session.TranscriptBaseline.Regions[0]; var b = session.TranscriptBaseline.Regions[1];
            Assert.Equal(summaryPrefix + "...", a.SummaryPreview);
            Assert.Equal(80, a.SummaryPreview.Length);
            session.AttachTranscriptPresentation(this);
            await session.SelectCompactionRegionAsync(a, deadline.Token);
            Assert.Equal(TurnInlayCompactionRegionBodyStatus.Complete, session.SelectedCompactionRegion.Status);
            AssertLargeText(Assert.Single(Texts(session.SelectedCompactionRegion.Messages.Where(m => m.Role == TurnInlayMessageRole.Assistant))));
            Assert.Equal(summary, Assert.Single(Texts(session.SelectedCompactionRegion.Messages.Where(m => m.Id == a.MarkerId))));
            await session.SelectCompactionRegionAsync(b, deadline.Token);
            Assert.Equal(TurnInlayCompactionRegionBodyStatus.Complete, session.SelectedCompactionRegion.Status);
            Assert.Equal(b.MarkerId, Assert.Single(session.SelectedCompactionRegion.Messages).Id);
            Assert.Equal(summary, Assert.Single(Texts([session.SelectedCompactionRegion.PrecedingSummaryRow!.Message])));
            Assert.DoesNotContain(session.SelectedCompactionRegion.Messages, m => m.Id == a.MarkerId);
            session.DetachTranscriptPresentation(this);
            await session.DrainPresentationAsync(deadline.Token);
            Assert.Empty(session.SelectedCompactionRegion.Messages);
        }
        finally { Directory.Delete(root, true); }
    }

    private sealed class LargeImportContent(string prefix, string suffix) : HttpContent
    {
        protected override bool TryComputeLength(out long length) { length = 0; return false; }
        protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context) => SerializeToStreamAsync(stream, context, CancellationToken.None);
        protected override async Task SerializeToStreamAsync(Stream stream, TransportContext? context, CancellationToken token)
        {
            await stream.WriteAsync(Encoding.UTF8.GetBytes(prefix), token);
            await WriteLargeTextAsync(stream, token);
            await stream.WriteAsync(Encoding.UTF8.GetBytes(suffix), token);
        }
    }
}
