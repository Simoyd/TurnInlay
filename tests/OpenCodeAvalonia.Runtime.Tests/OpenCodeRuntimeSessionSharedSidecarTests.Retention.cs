using System.Collections;
using System.Collections.Concurrent;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using OpenCodeAvalonia.Core;
using OpenCodeAvalonia.Runtime;

namespace OpenCodeAvalonia.Runtime.Tests;

public sealed partial class OpenCodeRuntimeSessionSharedSidecarTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task GlobalDuplicateIdleDoesNotReserveButPublishesDrainedTranscript(bool unsubscribe)
    {
        using var server = new MultiSessionOpenCodeServer();
        var leases = new FakeSidecarLeaseProvider(server.Endpoint, server.CreateClient);
        var workspace = Path.Combine(Path.GetTempPath(), "oca-duplicate-idle");
        await using var session = CreateSession(server, leases, new OpenCodeRuntimeConfiguration { WorkspacePath = workspace, CreateSessionOnStart = true });
        await session.InitializeAsync();
        await RuntimeObserverRetentionProbe.ExerciseDuplicateIdleAsync(session, (type, properties) => server.PushGlobalEvent(workspace, type, properties), unsubscribe);
    }

    [Fact]
    public async Task GlobalReaderReleasesCompletedLargeAssemblyWhileSiblingLeaseStaysAlive()
    {
        using var server = new MultiSessionOpenCodeServer();
        var leases = new FakeSidecarLeaseProvider(server.Endpoint, server.CreateClient);
        var workspace = Path.Combine(Path.GetTempPath(), "oca-sse-scratch");
        await using var first = CreateSession(server, leases, new OpenCodeRuntimeConfiguration { WorkspacePath = workspace, CreateSessionOnStart = true });
        await using var sibling = CreateSession(server, leases, new OpenCodeRuntimeConfiguration { WorkspacePath = workspace, CreateSessionOnStart = true });
        await first.InitializeAsync();
        await sibling.InitializeAsync();
        var payload = JsonSerializer.Serialize(new
        {
            directory = workspace,
            payload = new { type = "session.updated", properties = new { sessionID = first.SessionId, info = new { id = first.SessionId, directory = workspace, title = new string('x', 256 * 1024) } } },
        });
        // Legal multiline SSE: JSON whitespace between envelope members.
        payload = payload.Replace(",\"payload\":", ",\n\"payload\":", StringComparison.Ordinal);
        var expectedLength = payload.Length;
        await server.PushGlobalBytesAndWaitForReadAsync(Encoding.UTF8.GetBytes("data: " + payload.Replace("\n", "\ndata: ") + "\n")).WaitAsync(TimeSpan.FromSeconds(3));
        payload = string.Empty;
        await WaitUntilAsync(() => SseReaderRetentionProbe.FindBuilder(server.PendingGlobalRead, "RunStreamOnceAsync") is not null, TimeSpan.FromSeconds(3));
        var oldAssembly = SseReaderRetentionProbe.CaptureStorage(server.PendingGlobalRead, "RunStreamOnceAsync", expectedLength);
        await server.PushGlobalBytesAndWaitForReadAsync("\n"u8.ToArray()).WaitAsync(TimeSpan.FromSeconds(3));
        await SseReaderRetentionProbe.AssertCollectedAsync(oldAssembly);
        await first.DisposeAsync();
        Assert.Equal(1, leases.ActiveLeaseCount);
        server.PushGlobalEvent(workspace, "session.status", new { sessionID = sibling.SessionId, status = new { type = "busy" } });
        await WaitUntilAsync(() => sibling.State == OpenCodeSessionState.Running, TimeSpan.FromSeconds(3));
        Assert.Single(server.GlobalEventRequestPaths);
        GC.KeepAlive(sibling);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task LateFailedInitializationDetachesDiagnosticsWhileHealthySiblingSurvives(bool cancel)
    {
        using var server = new MultiSessionOpenCodeServer();
        var leases = new FakeSidecarLeaseProvider(server.Endpoint, server.CreateClient);
        var workspace = Path.Combine(Path.GetTempPath(), "oca-late-init-retention");
        await using var healthy = CreateSession(server, leases, new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = workspace, CreateSessionOnStart = true,
        });
        await healthy.InitializeAsync();
        var hub = leases.GetGlobalEventHub(workspace)!;
        var observerCount = DiagnosticObserverCount(hub);
        var failed = await FailLateInitializationAsync(server, leases, workspace, hub, observerCount, cancel);
        Assert.Equal(observerCount, DiagnosticObserverCount(hub));
        Assert.Equal(1, leases.ActiveLeaseCount);
        Assert.Equal(1, leases.ReleaseCount);
        await WaitUntilAsync(() => { GC.Collect(); GC.WaitForPendingFinalizers(); return !failed.IsAlive; }, TimeSpan.FromSeconds(3));

        server.PushGlobalEvent(workspace, "session.status", new { sessionID = healthy.SessionId, status = new { type = "busy" } });
        await WaitUntilAsync(() => healthy.State == OpenCodeSessionState.Running, TimeSpan.FromSeconds(3));
        Assert.Single(server.GlobalEventRequestPaths);
        await healthy.DisposeAsync();
        Assert.Equal(0, DiagnosticObserverCount(hub));
        Assert.Equal(0, leases.ActiveLeaseCount);
        GC.KeepAlive(healthy);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static async Task<WeakReference> FailLateInitializationAsync(MultiSessionOpenCodeServer server,
        FakeSidecarLeaseProvider leases, string workspace, OpenCodeGlobalEventHub hub, int observerCount, bool cancel)
    {
        const string sessionId = "ses-late-failure";
        server.SetSessionInfo(sessionId, workspace);
        var entered = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        server.GateCompactionCatalogRoute(sessionId, entered, release);
        using var cancellation = new CancellationTokenSource();
        var session = CreateSession(server, leases, new OpenCodeRuntimeConfiguration
        {
            WorkspacePath = workspace, ExistingSessionId = sessionId,
        });
        var weak = new WeakReference(session);
        var startup = session.InitializeAsync(cancellation.Token);
        try
        {
            await entered.Task.WaitAsync(TimeSpan.FromSeconds(3));
            Assert.Equal(observerCount + 1, DiagnosticObserverCount(hub));
            if (cancel) cancellation.Cancel();
            else
            {
                server.CompactionCatalogStatusCode = System.Net.HttpStatusCode.BadRequest;
                release.TrySetResult(true);
            }
            if (cancel) await Assert.ThrowsAnyAsync<OperationCanceledException>(() => startup);
            else await Assert.ThrowsAnyAsync<Exception>(() => startup);
            Assert.Equal(observerCount, DiagnosticObserverCount(hub));
            // Repeated cleanup is harmless; collection below is deliberately before Dispose.
            await (Task)typeof(OpenCodeRuntimeSession).GetMethod("CleanupFailedInitializationResourcesAsync",
                BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(session, null)!;
        }
        finally
        {
            release.TrySetResult(true);
        }
        return weak;
    }

    private static int DiagnosticObserverCount(OpenCodeGlobalEventHub hub) =>
        ((ICollection)typeof(OpenCodeGlobalEventHub).GetField("_diagnosticObservers",
            BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(hub)!).Count;

    [Fact]
    public async Task GlobalHubDeltaRunsPreserveBarriersWatermarkAndOriginalByteAccounting()
    {
        using var server = new MultiSessionOpenCodeServer();
        var workspace = Path.Combine(Path.GetTempPath(), "oca-delta-runs");
        await using var hub = new OpenCodeGlobalEventHub(server.Endpoint, server.CreateClient);
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var observed = new ConcurrentQueue<(string Type, string Text, long Ordinal)>();
        await using var subscription = await hub.SubscribeAsync(workspace, "s", async (delivery, token) =>
        {
            if (delivery.EventType == "server.connected") return;
            if (delivery.EventType == "message.updated")
            {
                entered.TrySetResult();
                await release.Task.WaitAsync(token);
                return;
            }
            using var json = JsonDocument.Parse(delivery.PayloadJson);
            observed.Enqueue((delivery.EventType!, delivery.EventType == "message.part.delta"
                ? json.RootElement.GetProperty("properties").GetProperty("delta").GetString()! : "", delivery.EventOrdinal));
        }, CancellationToken.None);
        try
        {
            server.PushGlobalEvent(workspace, "message.updated", new { sessionID = "s", info = new { id = "m", sessionID = "s" } });
            await entered.Task.WaitAsync(TimeSpan.FromSeconds(3));
            for (var i = 0; i < 128; i++)
                server.PushGlobalEvent(workspace, "message.part.delta", new { sessionID = "s", messageID = "m", partID = "p", field = "text", delta = "x" });
            server.PushGlobalEvent(workspace, "session.status", new { sessionID = "s", status = new { type = "busy" } });
            for (var i = 0; i < 64; i++)
                server.PushGlobalEvent(workspace, "message.part.delta", new { sessionID = "s", messageID = "m", partID = "p", field = "text", delta = "y" });
            await WaitUntilAsync(() => hub.GetQueueSnapshot().PendingItems == 193, TimeSpan.FromSeconds(3));
            Assert.True(hub.GetQueueSnapshot().PendingLogicalBytes > 193);
            var watermark = subscription.CaptureEnqueuedWatermark();
            release.TrySetResult();
            await subscription.WaitForAppliedWatermarkAsync(watermark, CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(3));
            Assert.Equal([("message.part.delta", new string('x', 128)), ("session.status", ""), ("message.part.delta", new string('y', 64))],
                observed.Select(item => (item.Type, item.Text)));
            Assert.Equal(watermark.EventOrdinal, observed.Last().Ordinal);
            Assert.Equal(0, hub.GetQueueSnapshot().PendingItems);
            Assert.Equal(0, hub.GetQueueSnapshot().PendingLogicalBytes);
        }
        finally { release.TrySetResult(); }
    }
}
