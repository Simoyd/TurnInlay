using System.Text.Json;
using OpenCodeAvalonia.Core;

namespace OpenCodeAvalonia.Core.Tests;

public sealed class OpenCodeStructuralTaskKeyTests
{
    [Theory]
    [InlineData("parent", "message", "call")]
    [InlineData("parent.with.dots", "message/with/slashes", "call+plus")]
    [InlineData("親", "message 🚀", "call\u001fseparator")]
    public void V2StableIdRoundTripsStructuralComponents(string parent, string message, string call)
    {
        var key = new OpenCodeSessionBoundTaskKey(parent, message, call);

        Assert.StartsWith("v2:", key.StableId, StringComparison.Ordinal);
        Assert.DoesNotContain("=", key.StableId, StringComparison.Ordinal);
        Assert.True(OpenCodeSessionBoundTaskKey.TryParseStableId(key.StableId, out var parsed));
        Assert.Equal(key, parsed);
    }

    [Fact]
    public void StructuralKeysDoNotCollideWhenLegacyDelimiterAppearsInsideComponents()
    {
        var first = new OpenCodeSessionBoundTaskKey("a\u001fb", "c", "d");
        var second = new OpenCodeSessionBoundTaskKey("a", "b\u001fc", "d");

        Assert.NotEqual(first, second);
        Assert.NotEqual(first.StableId, second.StableId);
        Assert.False(OpenCodeSessionBoundTaskKey.TryParseLegacyStableId(first.LegacyStableId, out _));
        Assert.False(OpenCodeSessionBoundTaskKey.TryParseLegacyStableId(second.LegacyStableId, out _));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("v1:a.b.c")]
    [InlineData("v2:a.b")]
    [InlineData("v2:a.b.c.d")]
    [InlineData("v2:=.Yg.Yw")]
    [InlineData("v2:YQ==.Yg.Yw")]
    [InlineData("v2:!.Yg.Yw")]
    [InlineData("v2:.Yg.Yw")]
    public void V2StableIdRejectsMalformedOrNonCanonicalEncoding(string? value)
    {
        Assert.False(OpenCodeSessionBoundTaskKey.TryParseStableId(value, out _));
    }

    [Fact]
    public void LegacyStableIdRecognitionIsExplicitAndDoesNotPromoteMalformedValues()
    {
        var key = new OpenCodeSessionBoundTaskKey("parent", "message", "call");

        Assert.True(OpenCodeSessionBoundTaskKey.TryParseLegacyStableId(key.LegacyStableId, out var parsed));
        Assert.Equal(key, parsed);
        Assert.False(OpenCodeSessionBoundTaskKey.TryParseStableId(key.LegacyStableId, out _));
        Assert.False(OpenCodeSessionBoundTaskKey.TryParseLegacyStableId("parent\u001fmessage", out _));
        Assert.False(OpenCodeSessionBoundTaskKey.TryParseLegacyStableId("parent\u001f\u001fcall", out _));
    }

    [Fact]
    public void ChildActivityTitleIsSingleLineAndCompleteWhileToolNameRemainsBounded()
    {
        var title = "first\r\n\u200D" + string.Concat(Enumerable.Repeat("e\u0301", 300)) + " final.cs";
        var toolName = "bash\nhelper\u0001" + new string('t', 200);

        var summary = new OpenCodeTaskActivitySummary(toolName, OpenCodeToolStatus.Running, title, DateTimeOffset.UnixEpoch);
        var initialized = new OpenCodeTaskActivitySummary("read", OpenCodeToolStatus.Running, null, DateTimeOffset.UnixEpoch)
        {
            Title = "initialized\u0001detail\t" + new string('i', 300) + " output.json",
        };
        var updated = summary with { Title = "updated\n" + new string('u', 300) + " result.log" };

        Assert.Equal(160, new System.Globalization.StringInfo(summary.ToolName).LengthInTextElements);
        Assert.EndsWith("…", summary.ToolName, StringComparison.Ordinal);
        Assert.Equal("first " + string.Concat(Enumerable.Repeat("e\u0301", 300)) + " final.cs", summary.Title);
        Assert.Equal("initialized detail " + new string('i', 300) + " output.json", initialized.Title);
        Assert.Equal("updated " + new string('u', 300) + " result.log", updated.Title);
        Assert.DoesNotContain(summary.Title!, static character => char.IsControl(character));
        Assert.DoesNotContain("\u200D", summary.Title!, StringComparison.Ordinal);
    }

    [Fact]
    public void ChildActivityTitleRetainsThe4096SourceInspectionSafeguard()
    {
        var overBudget = new string('x', OpenCodeTextNormalization.DefaultMaxSourceCodeUnits) + "unreachable-tail.cs";

        var summary = new OpenCodeTaskActivitySummary("read", OpenCodeToolStatus.Running, overBudget, DateTimeOffset.UnixEpoch);

        Assert.Equal(new string('x', OpenCodeTextNormalization.DefaultMaxSourceCodeUnits) + "…", summary.Title);
        Assert.DoesNotContain("unreachable-tail.cs", summary.Title, StringComparison.Ordinal);
    }

    [Fact]
    public void PresentationFactsAreExcludedFromPublicJsonContract()
    {
        var part = new OpenCodeToolMessagePart("call", "glob", OpenCodeToolStatus.Completed, null, null, null)
        {
            Input = "{\"pattern\":\"*.cs\"}",
            PresentationFacts = new OpenCodeToolPresentationFacts
            {
                Pattern = "*.cs",
                MatchCount = 9,
            },
        };

        var json = JsonSerializer.Serialize<OpenCodeMessagePart>(part);
        var roundTrip = Assert.IsType<OpenCodeToolMessagePart>(JsonSerializer.Deserialize<OpenCodeMessagePart>(json));

        Assert.DoesNotContain(nameof(OpenCodeToolMessagePart.PresentationFacts), json, StringComparison.Ordinal);
        Assert.Null(roundTrip.PresentationFacts);
        Assert.Equal(part.Input, roundTrip.Input);
    }
}
