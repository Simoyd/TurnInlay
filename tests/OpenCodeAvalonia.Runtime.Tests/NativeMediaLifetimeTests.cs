using System.Net;
using System.Text.Json.Nodes;

namespace OpenCodeAvalonia.Runtime.Tests;

public sealed class NativeMediaLifetimeTests
{
    [Fact]
    public Task CallerCancellationOfStalledMediaReleasesMutationAdmission() => CheckMediaAsync(cancelCaller: true);

    [Fact, Trait("Speed", "Slow"), Trait("Risk", "RuntimeLifecycle")]
    public Task StalledMediaUsesExistingThirtySecondRequestDeadlineAndReleasesMutationAdmission() => CheckMediaAsync(cancelCaller: false);

    private static async Task CheckMediaAsync(bool cancelCaller)
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        using var caller = CancellationTokenSource.CreateLinkedTokenSource(deadline.Token);
        using var stream = new StalledMediaStream();
        using var fixture = new NativeSessionFixture { MediaStatus = HttpStatusCode.OK, MediaStream = stream };
        var source = NativeWire.Json("""{"id":"msg_media","type":"user","text":"restored","time":{"created":1},"files":[]}""");
        source["files"]!.AsArray().Add(new JsonObject { ["mime"] = "image/png", ["uri"] = "media:" + new string('a', 64) });
        fixture.Transcript = NativeWire.Transcript(10, NativeWire.Entry(1, source));
        await using var session = fixture.Session(); await session.InitializeAsync(deadline.Token);
        // The fixture must retain the native stream's keepalive contract while the
        // media response stalls; otherwise the independent SSE idle deadline wins.
        await using var heartbeat = new Timer(_ => fixture.Events.SendRaw(": fixture keepalive\n\n"), null,
            TimeSpan.Zero, TimeSpan.FromSeconds(10));
        var action = session.ExecuteRuntimeActionAsync(new OpenCodeRuntimeActionInvocation(OpenCodeRuntimeActionKind.Fork)
        { SourceMessageId = "msg_media" }, caller.Token);
        await stream.Entered.Task.WaitAsync(deadline.Token);
        if (cancelCaller) await caller.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => action).WaitAsync(deadline.Token);
        Assert.True(stream.ReadCancelled);
        Assert.DoesNotContain(fixture.Requests, request => request.Path.EndsWith("/fork"));
        await session.CancelAsync(deadline.Token);
        Assert.Contains(fixture.Requests, request => request.Path.EndsWith("/interrupt"));
    }

    private sealed class StalledMediaStream : Stream
    {
        public TaskCompletionSource Entered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public bool ReadCancelled { get; private set; }
        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            Entered.TrySetResult();
            try { await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken); return 0; }
            catch (OperationCanceledException) { ReadCancelled = true; throw; }
        }
        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
            => ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();
        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override void Flush() => throw new NotSupportedException();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}
