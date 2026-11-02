using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace OpenCodeAvalonia.Runtime.Tests;

public sealed class OpenCodeToolPresentationFactParsingTests
{
    [Theory]
    [InlineData("streaming", OpenCodeToolStatus.Pending)]
    [InlineData("running", OpenCodeToolStatus.Running)]
    [InlineData("completed", OpenCodeToolStatus.Completed)]
    [InlineData("error", OpenCodeToolStatus.Error)]
    public void NativeToolStatusIdentityAndOutputAreProjected(string status, OpenCodeToolStatus expected)
    {
        var part = Tool("shell", new() { ["command"] = "fixture command", ["description"] = "Run fixture" },
            new() { ["title"] = "Fixture", ["exit"] = 0 }, status);
        Assert.Equal("call_fixture", part.CallId);
        Assert.Equal("bash", part.ToolName);
        Assert.Equal(expected, part.Status);
        Assert.Equal("Fixture", part.Title);
        Assert.Equal("fixture output", part.Summary);
        Assert.Equal("0", part.Details["exit"]);
        Assert.Equal("fixture command", part.PresentationFacts?.Command);
        Assert.Equal("Run fixture", part.PresentationFacts?.Description);
    }

    [Fact]
    public void NativeFileAndSearchFactsUseTheirCanonicalInputAndMetadata()
    {
        var read = Tool("read", NativeWire.Json("""{"path":"src/read.cs","offset":4,"limit":20}"""));
        var edit = Tool("edit", NativeWire.Json("""{"path":"src/edit.cs","replaceAll":true}"""));
        var glob = Tool("glob", NativeWire.Json("""{"pattern":"**/*.cs","path":"src"}"""), new() { ["count"] = 2 });
        var grep = Tool("grep", NativeWire.Json("""{"pattern":"needle","path":"src"}"""), new() { ["matches"] = 3 });
        var question = Tool("question", NativeWire.Json("""{"questions":[{},{}]}"""));
        Assert.Equal("src/read.cs", read.PresentationFacts?.FilePath);
        Assert.Null(read.PresentationFacts?.Path);
        Assert.Equal(4, read.PresentationFacts?.Offset);
        Assert.Equal(20, read.PresentationFacts?.Limit);
        Assert.True(edit.PresentationFacts?.ReplaceAll);
        Assert.Equal("**/*.cs", glob.PresentationFacts?.Pattern);
        Assert.Equal("src", glob.PresentationFacts?.Path);
        Assert.Null(glob.PresentationFacts?.FilePath);
        Assert.Equal(2, glob.PresentationFacts?.MatchCount);
        Assert.Equal(3, grep.PresentationFacts?.MatchCount);
        Assert.Equal(2, question.PresentationFacts?.QuestionCount);
    }

    [Theory]
    [InlineData("", null)]
    [InlineData("  \t\r\n  ", null)]
    [InlineData("\u0001\u200D", null)]
    [InlineData("  Avalonia\t\u200D controls  ", "Avalonia controls")]
    public void NativeSearchNormalizesVisibleQueryAndOnlyPublishesKnownProvider(string query, string? expected)
    {
        var tool = Tool("websearch", new() { ["query"] = query }, new() { ["provider"] = "exa" });
        Assert.Equal(expected, tool.PresentationFacts?.Query);
        Assert.Equal(expected is null ? null : "Exa Web Search", tool.PresentationFacts?.SearchProvider);
        Assert.Null(Tool("websearch", new() { ["query"] = query }, new() { ["provider"] = "unknown" }).PresentationFacts?.SearchProvider);
    }

    [Fact]
    public void NativeTypedStringsRemainBoundedAndEphemeralWithoutTruncatingDetails()
    {
        var oversized = new string('q', OpenCodeToolPresentationFacts.MaxStringSourceCodeUnits + 5000);
        var tool = Tool("websearch", new() { ["query"] = oversized, ["description"] = oversized }, new() { ["provider"] = "parallel" });
        Assert.Equal(new string('q', OpenCodeToolPresentationFacts.MaxStringTextElements - 1) + "…", tool.PresentationFacts?.Query);
        Assert.Equal(OpenCodeToolPresentationFacts.MaxStringTextElements, new StringInfo(tool.PresentationFacts!.Description!).LengthInTextElements);
        Assert.Equal("Parallel Web Search", tool.PresentationFacts.SearchProvider);
        Assert.Equal(oversized, JsonNode.Parse(tool.Input!)!["query"]!.GetValue<string>());
        Assert.DoesNotContain(nameof(OpenCodeToolMessagePart.PresentationFacts), JsonSerializer.Serialize(tool));
    }

    [Theory]
    [InlineData("{}", OpenCodeTaskInputClassification.Fresh)]
    [InlineData("{\"sessionID\":\"ses_child\"}", OpenCodeTaskInputClassification.Supplied)]
    [InlineData("{\"sessionID\":42}", OpenCodeTaskInputClassification.Malformed)]
    public void NativeSubagentFactsDoNotInventFreshIdentityForMalformedInput(string input, OpenCodeTaskInputClassification classification)
    {
        var tool = Tool("subagent", NativeWire.Json(input));
        Assert.Equal("task", tool.ToolName);
        Assert.Equal(classification, tool.PresentationFacts?.TaskInputClassification);
        Assert.Null(tool.PresentationFacts?.TaskChildSessionId); // Input alone is not child authority.
    }

    [Fact]
    public void NativeAgentAndBackgroundFactsPreserveMalformedProvenance()
    {
        var valid = Tool("subagent", NativeWire.Json("""{"agent":"explore","background":true}"""));
        Assert.Equal(OpenCodeTaskInputAgentProvenance.Valid, valid.PresentationFacts?.InputAgentProvenance);
        Assert.Equal("explore", valid.PresentationFacts?.SubagentType);
        Assert.True(valid.PresentationFacts?.Background);
        var malformed = Tool("subagent", NativeWire.Json("""{"agent":42,"background":"true"}"""));
        Assert.Equal(OpenCodeTaskInputAgentProvenance.Malformed, malformed.PresentationFacts?.InputAgentProvenance);
        Assert.True(malformed.PresentationFacts?.BackgroundMalformed);
    }

    [Theory]
    [InlineData(false, "running", "Applying patch")]
    [InlineData(true, "completed", "Applied patch")]
    public void NativePatchPreviewProjectsDisplayAndFileFacts(bool completed, string status, string phase)
    {
        var tool = Tool("patch", new() { ["patchText"] = "*** Begin Patch\n*** Update File: src/App.cs\n@@\n-old\n+new\n*** End Patch" },
            completed ? NativeWire.Json("""{"files":[{"file":"src/App.cs","patch":"@@\n-old\n+new","additions":1,"deletions":1,"status":"modified"}]}""") : null, status);
        Assert.Equal("apply_patch", tool.ToolName);
        var progress = Assert.IsType<OpenCodeToolPatchProgressDescriptor>(tool.DisplayDescriptor?.PatchProgress);
        Assert.Equal(phase, progress.PhaseText);
        Assert.Equal("1 file, +1/-1", progress.SummaryText);
        var file = Assert.Single(progress.Files);
        Assert.Equal("src/App.cs", file.Path);
        Assert.Equal(1, file.Additions);
        Assert.Equal(1, file.Deletions);
        if (completed) Assert.Contains("@@", tool.Details["files"]);
    }

    private static OpenCodeToolMessagePart Tool(string name, JsonObject input, JsonObject? metadata = null, string status = "completed")
    {
        var message = NativeWire.Assistant("msg_fixture", "");
        message["content"] = new JsonArray(new JsonObject
        {
            ["type"] = "tool", ["id"] = "call_fixture", ["name"] = name,
            ["state"] = new JsonObject
            {
                ["status"] = status, ["input"] = input, ["metadata"] = metadata ?? new(),
                ["content"] = new JsonArray(new JsonObject { ["type"] = "text", ["text"] = "fixture output" }),
            },
        });
        var state = new OpenCodeNativeSessionState();
        state.LoadTranscript(NativeWire.Json(NativeWire.Transcript(1, NativeWire.Entry(1, message)).ToJsonString()));
        return Assert.Single(Assert.Single(state.ProjectMessages()).Parts.OfType<OpenCodeToolMessagePart>());
    }
}
