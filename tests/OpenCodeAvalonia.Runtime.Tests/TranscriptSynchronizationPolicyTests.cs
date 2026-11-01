using System.Net;
using System.Text.Json;
using OpenCodeAvalonia.Runtime;

namespace OpenCodeAvalonia.Runtime.Tests;

public sealed class TranscriptSynchronizationPolicyTests
{
    [Theory]
    [InlineData("sessionID")]
    [InlineData("messageID")]
    [InlineData("partID")]
    [InlineData("field")]
    public void SelectedEventCoalescerPreservesEveryIdentityBarrier(string field)
    {
        var first = DeltaPayload();
        var next = System.Text.Json.Nodes.JsonNode.Parse(first)!;
        next["properties"]![field] = "different";
        var run = new OpenCodeSelectedEventCoalescer("d", first, 1);
        Assert.False(run.TryAppend("d", next.ToJsonString(), 1));
        Assert.False(run.TryAppend("d", first, 2));
        Assert.False(run.TryAppend("other", first, 1));
        Assert.False(run.TryAppend("d", "{\"type\":\"session.status\",\"properties\":{}}", 1));
        Assert.Equal(first, run.Finish());
    }

    [Fact]
    public void SelectedEventCoalescerAllocationScalesWithInputNotGrowingPrefix()
    {
        var payload = DeltaPayload(new string('x', 256));
        long Measure(int count)
        {
            var before = GC.GetAllocatedBytesForCurrentThread();
            var run = new OpenCodeSelectedEventCoalescer("d", payload, 1);
            for (var index = 1; index < count; index++)
                Assert.True(run.TryAppend("d", payload, 1));
            var output = run.Finish();
            var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
            using var document = JsonDocument.Parse(output);
            Assert.Equal(new string('x', 256 * count), document.RootElement.GetProperty("properties").GetProperty("delta").GetString());
            return allocated;
        }
        Measure(8);
        var small = Measure(256);
        var large = Measure(1_024);
        // Four times the input should stay near linear, not quadratic (16x).
        Assert.True(large < small * 6, $"Allocation growth was {large}/{small} for 4x inputs.");
    }

    private static string DeltaPayload(string delta = "a") => JsonSerializer.Serialize(new
    {
        type = "message.part.delta",
        properties = new { sessionID = "s", messageID = "m", partID = "p", field = "text", delta },
    });

    [Fact]
    public void SelectedEventCoalescerKeepsLatestAdjacentCompletePartPayload()
    {
        const string first = """
            {"type":"message.part.updated","properties":{"sessionID":"s","part":{"id":"p","messageID":"m","sessionID":"s","type":"text","text":"first"}}}
            """;
        const string second = """
            {"type":"message.part.updated","properties":{"sessionID":"s","part":{"id":"p","messageID":"m","sessionID":"s","type":"text","text":"second"}}}
            """;

        var run = new OpenCodeSelectedEventCoalescer("d", first, 1);
        Assert.True(run.TryAppend("d", second, 1));
        Assert.Equal(second, run.Finish());
    }

    [Fact]
    public void SelectedEventCoalescerDoesNotEraseMalformedPartOwnership()
    {
        const string malformed = """
            {"type":"message.part.updated","properties":{"sessionID":"s","part":{"id":"p","messageID":"m","type":"text","text":"malformed"}}}
            """;
        const string valid = """
            {"type":"message.part.updated","properties":{"sessionID":"s","part":{"id":"p","messageID":"m","sessionID":"s","type":"text","text":"valid"}}}
            """;

        Assert.False(new OpenCodeSelectedEventCoalescer("d", malformed, 1).TryAppend("d", valid, 1));
    }

    [Fact]
    public void SelectedEventCoalescerDoesNotMergeCompletePartsAcrossSessions()
    {
        const string first = """
            {"type":"message.part.updated","properties":{"sessionID":"s1","part":{"id":"p","messageID":"m","sessionID":"s1","type":"text","text":"first"}}}
            """;
        const string second = """
            {"type":"message.part.updated","properties":{"sessionID":"s2","part":{"id":"p","messageID":"m","sessionID":"s2","type":"text","text":"second"}}}
            """;

        Assert.False(new OpenCodeSelectedEventCoalescer("d", first, 1).TryAppend("d", second, 1));
    }

    [Fact]
    public void SelectedEventCoalescerConcatenatesOnlyAdjacentFullKeyTextDeltas()
    {
        const string first = """
            {"type":"message.part.delta","properties":{"sessionID":"s","messageID":"m","partID":"p","field":"text","delta":"a"}}
            """;
        const string second = """
            {"type":"message.part.delta","properties":{"sessionID":"s","messageID":"m","partID":"p","field":"text","delta":"b"}}
            """;

        var run = new OpenCodeSelectedEventCoalescer("d", first, 1);
        Assert.True(run.TryAppend("d", second, 1));
        using var document = JsonDocument.Parse(run.Finish());
        Assert.Equal("ab", document.RootElement.GetProperty("properties").GetProperty("delta").GetString());
        Assert.False(new OpenCodeSelectedEventCoalescer("d1", first, 1).TryAppend("d2", second, 1));
    }

    [Theory]
    [InlineData("load failed")]
    [InlineData("Network connection was lost")]
    [InlineData("ECONNRESET")]
    [InlineData("socket hang up")]
    public void RetryClassifierAllowsOnlyNamedTransientTypedGetFailures(string message)
    {
        Assert.True(TranscriptGetRetryPolicy.IsTransient(new HttpRequestException(message)));
        Assert.True(TranscriptGetRetryPolicy.ShouldRetry(new HttpRequestException(message), 1));
        Assert.False(TranscriptGetRetryPolicy.ShouldRetry(new HttpRequestException(message), 3));
    }

    [Theory]
    [InlineData("load failed")]
    [InlineData("Network connection was lost")]
    [InlineData("network request failed")]
    [InlineData("failed to fetch")]
    [InlineData("ECONNRESET")]
    [InlineData("ECONNREFUSED")]
    [InlineData("ETIMEDOUT")]
    [InlineData("socket hang up")]
    public void RetryClassifierRejectsTypedStatusBeforeInspectingOuterText(string message)
    {
        var exception = new InvalidOperationException(
            message,
            new HttpRequestException("status failure", null, HttpStatusCode.ServiceUnavailable));

        Assert.False(TranscriptGetRetryPolicy.IsTransient(exception));
        Assert.False(TranscriptGetRetryPolicy.ShouldRetry(exception, 1));
    }

    [Fact]
    public void RetryScheduleIsThreeAttemptsInsideOneAggregateDeadline()
    {
        Assert.Equal([TimeSpan.FromMilliseconds(500), TimeSpan.FromSeconds(1)], TranscriptGetRetryPolicy.Delays);
        Assert.Equal(3, TranscriptGetRetryPolicy.MaximumAttempts);
        Assert.Equal(TimeSpan.FromSeconds(30), TranscriptGetRetryPolicy.AggregateDeadline);
    }

    [Fact]
    public void SelectedEventProjectionUsesFixedSelectorAndExactAcknowledgement()
    {
        var path = OpenCodeSelectedEventProjection.AddToPath("/event?sessionID=s");
        Assert.Equal("/event?sessionID=s&oca_event_projection=transcript-history-v1", path);
        using var accepted = new HttpResponseMessage();
        accepted.Headers.Add(OpenCodeSelectedEventProjection.AcknowledgementHeaderName, OpenCodeSelectedEventProjection.Selector);
        OpenCodeSelectedEventProjection.RequireAcknowledgement(accepted);

        using var missing = new HttpResponseMessage();
        Assert.Throws<InvalidDataException>(() => OpenCodeSelectedEventProjection.RequireAcknowledgement(missing));
        using var wrong = new HttpResponseMessage();
        wrong.Headers.Add(OpenCodeSelectedEventProjection.AcknowledgementHeaderName, "unknown");
        Assert.Throws<InvalidDataException>(() => OpenCodeSelectedEventProjection.RequireAcknowledgement(wrong));
    }
}
