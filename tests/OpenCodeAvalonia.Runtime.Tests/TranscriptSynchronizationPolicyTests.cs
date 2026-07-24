using System.Net;
using System.Text.Json;
using OpenCodeAvalonia.Runtime;

namespace OpenCodeAvalonia.Runtime.Tests;

public sealed class TranscriptSynchronizationPolicyTests
{
    [Fact]
    public void SelectedEventCoalescerKeepsLatestAdjacentCompletePartPayload()
    {
        const string first = """
            {"type":"message.part.updated","properties":{"sessionID":"s","part":{"id":"p","messageID":"m","sessionID":"s","type":"text","text":"first"}}}
            """;
        const string second = """
            {"type":"message.part.updated","properties":{"sessionID":"s","part":{"id":"p","messageID":"m","sessionID":"s","type":"text","text":"second"}}}
            """;

        Assert.True(OpenCodeSelectedEventCoalescer.TryMerge("d", first, "d", second, out var merged));
        Assert.Equal(second, merged);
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

        Assert.False(OpenCodeSelectedEventCoalescer.TryMerge("d", malformed, "d", valid, out _));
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

        Assert.False(OpenCodeSelectedEventCoalescer.TryMerge("d", first, "d", second, out _));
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

        Assert.True(OpenCodeSelectedEventCoalescer.TryMerge("d", first, "d", second, out var merged));
        using var document = JsonDocument.Parse(merged);
        Assert.Equal("ab", document.RootElement.GetProperty("properties").GetProperty("delta").GetString());
        Assert.False(OpenCodeSelectedEventCoalescer.TryMerge("d1", first, "d2", second, out _));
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
