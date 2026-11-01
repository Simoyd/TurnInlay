using System.Collections.Concurrent;
using System.Reflection;
using System.Text;
using System.Text.Json;
using OpenCodeAvalonia.Core;
using OpenCodeAvalonia.Runtime;

namespace OpenCodeAvalonia.Runtime.Tests;

public sealed partial class OpenCodeRuntimeSessionTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AdvancedDuplicateIdleDoesNotReserveButPublishesDrainedTranscript(bool unsubscribe)
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync();
        await RuntimeObserverRetentionProbe.ExerciseDuplicateIdleAsync(session, server.PushEventWithoutTranscriptProjection, unsubscribe);
    }

    [Fact]
    public async Task AdvancedReaderReleasesCompletedLargeAssemblyAndContinuesMultilineDelivery()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync();
        var payload = JsonSerializer.Serialize(new
        {
            type = "session.updated", properties = new { sessionID = session.SessionId, info = new { id = session.SessionId, title = new string('x', 256 * 1024) } },
        }).Replace(",\"properties\":", ",\n\"properties\":", StringComparison.Ordinal);
        var expectedLength = payload.Length;
        await server.PushRawEventBytesAndWaitForReadAsync(Encoding.UTF8.GetBytes("data: " + payload.Replace("\n", "\ndata: ") + "\n")).WaitAsync(TimeSpan.FromSeconds(3));
        payload = string.Empty;
        await WaitUntilAsync(() => SseReaderRetentionProbe.FindBuilder(server.PendingEventRead, "RunEventStreamOnceAsync") is not null, TimeSpan.FromSeconds(3));
        var oldAssembly = SseReaderRetentionProbe.CaptureStorage(server.PendingEventRead, "RunEventStreamOnceAsync", expectedLength);
        await server.PushRawEventBytesAndWaitForReadAsync("\n"u8.ToArray()).WaitAsync(TimeSpan.FromSeconds(3));
        await SseReaderRetentionProbe.AssertCollectedAsync(oldAssembly);
        server.PushEvent("session.status", new { sessionID = session.SessionId, status = new { type = "busy" } });
        await WaitUntilAsync(() => session.State == OpenCodeSessionState.Running, TimeSpan.FromSeconds(3));
        Assert.Single(server.EventRequestPaths);
        GC.KeepAlive(session);
    }

    [Fact]
    public async Task NonterminalCaptureDoesNotReplacePersistenceTailAndTrueCapturesDrainInOrder()
    {
        using var server = new FakeOpenCodeServer();
        await using var session = await server.CreateSessionAsync();
        await session.DrainEventPersistenceForTestingAsync();
        var tailField = typeof(OpenCodeRuntimeSession).GetField("_eventPersistenceTask", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var capture = typeof(OpenCodeRuntimeSession).GetMethod("QueueRuntimeTerminalBoundaryCapture", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var predecessor = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        tailField.SetValue(session, predecessor.Task);
        try
        {
            for (var index = 0; index < 1_000; index++)
                capture.Invoke(session, [false, null, null, CancellationToken.None]);
            Assert.Same(predecessor.Task, tailField.GetValue(session));
            capture.Invoke(session, [true, null, null, CancellationToken.None]);
            var first = (Task)tailField.GetValue(session)!;
            capture.Invoke(session, [true, null, null, CancellationToken.None]);
            var second = (Task)tailField.GetValue(session)!;
            Assert.NotSame(predecessor.Task, first);
            Assert.NotSame(first, second);
            Assert.False(first.IsCompleted);
            Assert.False(second.IsCompleted);
            var drain = session.DrainEventPersistenceForTestingAsync();
            Assert.False(drain.IsCompleted);
            predecessor.TrySetResult();
            await drain.WaitAsync(TimeSpan.FromSeconds(3));
            Assert.True(first.IsCompletedSuccessfully);
            Assert.True(second.IsCompletedSuccessfully);
        }
        finally { predecessor.TrySetResult(); }
    }

    [Fact]
    public async Task AdvancedDeltaRunsPreserveEveryInterveningEventBarrier()
    {
        using var server = new FakeOpenCodeServer();
        server.SetMessages(server.SessionId, [server.CreateAssistantMessage("m", "original")]);
        await using var session = await server.CreateSessionAsync();
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var observed = new ConcurrentQueue<(string Type, string Text)>();
        session.SelectedEventBeforeApplyForTestingAsync = async (payload, token) =>
        {
            using var json = JsonDocument.Parse(payload);
            var type = json.RootElement.GetProperty("type").GetString()!;
            if (type == "message.updated")
            {
                entered.TrySetResult();
                await release.Task.WaitAsync(token);
                return;
            }
            observed.Enqueue((type, type == "message.part.delta"
                ? json.RootElement.GetProperty("properties").GetProperty("delta").GetString()! : ""));
        };
        try
        {
            var info = JsonSerializer.SerializeToElement(server.CreateAssistantMessage("m", "original")).GetProperty("info");
            server.PushEventWithoutTranscriptProjection("message.updated", new { sessionID = session.SessionId, info });
            await entered.Task.WaitAsync(TimeSpan.FromSeconds(3));
            var events = new StringBuilder();
            void Add(string type, object properties) => events.Append("data: ").Append(JsonSerializer.Serialize(new { type, properties })).Append("\n\n");
            for (var i = 0; i < 128; i++) Add("message.part.delta", new { sessionID = session.SessionId, messageID = "m", partID = "0", field = "text", delta = "x" });
            Add("session.status", new { sessionID = session.SessionId, status = new { type = "busy" } });
            for (var i = 0; i < 64; i++) Add("message.part.delta", new { sessionID = session.SessionId, messageID = "m", partID = "0", field = "text", delta = "y" });
            // Await the next transport read so all queued events have reached the reader,
            // rather than using a delay to guess when the application batch is ready.
            await server.PushRawEventBytesAndWaitForReadAsync(Encoding.UTF8.GetBytes(events.ToString())).WaitAsync(TimeSpan.FromSeconds(3));
            release.TrySetResult();
            await WaitUntilAsync(() => observed.Count >= 3 || session.State == OpenCodeSessionState.Faulted, TimeSpan.FromSeconds(3));
            Assert.True(session.State != OpenCodeSessionState.Faulted, session.LastError);
            Assert.Equal([("message.part.delta", new string('x', 128)), ("session.status", ""), ("message.part.delta", new string('y', 64))], observed);
            Assert.NotEqual(OpenCodeSessionState.Faulted, session.State);
        }
        finally { release.TrySetResult(); }
    }

}
