using System.Text;

namespace TurnInlay.Runtime.Tests;

public sealed partial class NativeArtifactTests
{
    [Theory, Trait("Speed", "Slow"), Trait("Risk", "RuntimeSidecar")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task NativeArtifactFailedOrInterruptedCompactionNeverBecomesSuccessfulHistory(bool interrupt)
    {
        using var isolation = new NativeArtifactEnvironment();
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        var root = Path.Combine(Path.GetTempPath(), "turninlay-native-compaction-failure-" + Guid.NewGuid().ToString("N"));
        var workspace = Directory.CreateDirectory(Path.Combine(root, "workspace")).FullName;
        var profile = Directory.CreateDirectory(Path.Combine(root, "profile")).FullName;
        await using var provider = new ScriptedNativeProvider();
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        provider.Respond = async (response, body, token) =>
        {
            if (!body.Contains("You MUST use this format for your response", StringComparison.Ordinal)) return false;
            if (!interrupt)
            {
                response.StatusCode = 400; response.ContentType = "application/json";
                await response.OutputStream.WriteAsync("{\"error\":{\"type\":\"invalid_request_error\",\"message\":\"fixture compaction failure\"}}"u8.ToArray(), token);
                return true;
            }
            response.ContentType = "text/event-stream"; response.SendChunked = true;
            await response.OutputStream.WriteAsync(Encoding.UTF8.GetBytes("data: {\"id\":\"fixture\",\"object\":\"chat.completion.chunk\",\"created\":1,\"model\":\"probe-model\",\"choices\":[{\"index\":0,\"delta\":{\"role\":\"assistant\",\"content\":\"partial compaction fixture\"},\"finish_reason\":null}]}\n\n"), token);
            await response.OutputStream.FlushAsync(token);
            await release.Task.WaitAsync(token);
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
            await session.AppendVisibleContextAsync(new("retained fixture history"), deadline.Token);
            if (interrupt)
            {
                await UntilAsync(session, () => Texts(session.Messages).Contains("partial compaction fixture"),
                    () => session.ExecuteRuntimeActionAsync(TurnInlayRuntimeActionKind.Compact, deadline.Token), deadline.Token);
                Assert.Empty(session.TranscriptBaseline.Regions);
                await UntilAsync(session, () => session.State == TurnInlaySessionState.Ready && session.Messages.Any(m => m.HasCompactionMarker && m.Metadata.Failure is not null),
                    () => session.CancelAsync(deadline.Token), deadline.Token);
                release.TrySetResult();
            }
            else await UntilAsync(session, () => session.State == TurnInlaySessionState.Ready && session.Messages.Any(m => m.HasCompactionMarker && m.Metadata.Failure is not null),
                () => session.ExecuteRuntimeActionAsync(TurnInlayRuntimeActionKind.Compact, deadline.Token), deadline.Token);
            Assert.Empty(session.TranscriptBaseline.Regions);
            Assert.DoesNotContain(session.TranscriptBaseline.CurrentRows, row => row.Kind == TurnInlayTranscriptSemanticRowKind.Final);
            Assert.Contains("retained fixture history", Texts(session.Messages));
            Assert.DoesNotContain("partial compaction fixture", Texts(session.Messages));
            await using var attached = new TurnInlayRuntimeSession(new()
            {
                WorkspacePath = workspace, PrivateSidecarStateRoot = profile, ExistingSessionId = session.SessionId,
                RestoreLatestAutosaveOnStart = false, PureMode = true,
            });
            await attached.InitializeAsync(deadline.Token);
            Assert.Empty(attached.TranscriptBaseline.Regions);
            Assert.NotNull(Assert.Single(attached.Messages.Where(m => m.HasCompactionMarker)).Metadata.Failure);
        }
        finally { release.TrySetResult(); Directory.Delete(root, true); }
    }
}
