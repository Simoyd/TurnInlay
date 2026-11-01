using System.Collections;
using System.Collections.Concurrent;
using System.Reflection;
using OpenCodeAvalonia.Core;
using OpenCodeAvalonia.Runtime;

namespace OpenCodeAvalonia.Runtime.Tests;

internal static class RuntimeObserverRetentionProbe
{
    internal static async Task ExerciseDuplicateIdleAsync(OpenCodeRuntimeSession session, Action<string, object> publish, bool unsubscribe)
    {
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var observed = new ConcurrentQueue<OpenCodeSessionChangeKind>();
        EventHandler<OpenCodeSessionChangedEventArgs> observer = (_, args) =>
        {
            observed.Enqueue(args.Kind);
            if (observed.Count == 1)
            {
                entered.TrySetResult();
                release.Task.GetAwaiter().GetResult();
                throw new InvalidOperationException("observer isolation");
            }
        };
        var directory = (string)Field(session, "_normalizedWorkspacePath")!;
        async Task BarrierAsync(Action inspect)
        {
            var reached = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var resume = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            session.SelectedEventBeforeApplyForTestingAsync = async (payload, token) =>
            {
                if (!payload.Contains("\"retentionBarrier\":true", StringComparison.Ordinal)) return;
                reached.TrySetResult();
                await resume.Task.WaitAsync(token);
            };
            try
            {
                publish("session.updated", new { sessionID = session.SessionId, retentionBarrier = true,
                    info = new { id = session.SessionId, directory, title = session.Title } });
                await reached.Task.WaitAsync(TimeSpan.FromSeconds(3));
                inspect();
            }
            finally
            {
                resume.TrySetResult();
                session.SelectedEventBeforeApplyForTestingAsync = null;
            }
        }

        publish("message.updated", new { sessionID = session.SessionId, info = new { id = "msg-retention", sessionID = session.SessionId, role = "assistant", time = new { created = 1000L } } });
        publish("message.part.updated", new { sessionID = session.SessionId, part = new { id = "part-retention", messageID = "msg-retention", sessionID = session.SessionId, type = "text", text = "original" } });
        // Settle the genuine initial run closure before exercising duplicate idle.
        publish("session.status", new { sessionID = session.SessionId, status = new { type = "idle" } });
        await BarrierAsync(() => Assert.Equal(OpenCodeSessionState.Ready, session.State));
        session.Changed += observer;
        var registration = Assert.Single(((IEnumerable)Field(session, "_changedObservers")!).Cast<object>());
        var lane = registration.GetType().GetProperty("Lane")!.GetValue(registration)!;
        var worker = (Task)Field(lane, "_worker")!;
        var notify = typeof(OpenCodeRuntimeSession).GetMethod("NotifyChanged", BindingFlags.Instance | BindingFlags.NonPublic)!;
        try
        {
            notify.Invoke(session, [OpenCodeSessionChangeKind.State, null, null]);
            await entered.Task.WaitAsync(TimeSpan.FromSeconds(3));
            notify.Invoke(session, [OpenCodeSessionChangeKind.Capabilities, null, null]);
            for (var index = 0; index < 128; index++)
                publish("session.status", new { sessionID = session.SessionId, status = new { type = "idle" } });
            await BarrierAsync(() => AssertNoReservation(lane, expectTranscript: false));

            typeof(OpenCodeRuntimeSession).GetField("_lastStreamingDeltaNotificationUtc", BindingFlags.Instance | BindingFlags.NonPublic)!
                .SetValue(session, DateTimeOffset.UtcNow.AddMinutes(1));
            publish("message.part.delta", new { sessionID = session.SessionId, messageID = "msg-retention", partID = "part-retention", field = "text", delta = " tail" });
            publish("session.status", new { sessionID = session.SessionId, status = new { type = "idle" } });
            await BarrierAsync(() => AssertNoReservation(lane, expectTranscript: true));
            if (unsubscribe) session.Changed -= observer;
            release.TrySetResult();
            if (!unsubscribe)
            {
                using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(3));
                while (observed.Count < 2) await Task.Delay(10, timeout.Token);
                Assert.True((observed.Last() & OpenCodeSessionChangeKind.Transcript) != 0);
            }
        }
        finally
        {
            release.TrySetResult();
            session.Changed -= observer;
            await worker.WaitAsync(TimeSpan.FromSeconds(3));
        }
        Assert.Equal(unsubscribe ? 1 : 2, observed.Count);
    }

    private static void AssertNoReservation(object lane, bool expectTranscript)
    {
        Assert.Equal(0, (int)Field(lane, "_reservations")!);
        var pending = Assert.Single(((IEnumerable)Field(lane, "_pending")!).Cast<object>());
        Assert.Null(pending.GetType().GetProperty("Dequeued")!.GetValue(pending));
        var notification = pending.GetType().GetProperty("Notification")!.GetValue(pending)!;
        var kind = (OpenCodeSessionChangeKind)notification.GetType().GetProperty("OwnedKind")!.GetValue(notification)!;
        Assert.Equal(expectTranscript, (kind & OpenCodeSessionChangeKind.Transcript) != 0);
    }

    private static object? Field(object owner, string name) => owner.GetType()
        .GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(owner);
}
