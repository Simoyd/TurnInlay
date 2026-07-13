using System.Reflection;
using System.Text.Json;
using OpenCodeAvalonia.Core;

namespace OpenCodeAvalonia.Runtime.Tests;

public sealed class OpenCodeToolPresentationFactParsingTests
{
    [Fact]
    public void CanonicalTypedFactsAcceptSoleAndEqualDuplicateSources()
    {
        var glob = ParseTool("""
            {
              "type": "tool",
              "callID": "call-glob",
              "tool": "glob",
              "input": { "pattern": "**/*.cs", "path": "src" },
              "metadata": { "count": 2 },
              "state": {
                "status": "completed",
                "input": { "pattern": "**/*.cs", "path": "src" },
                "metadata": { "count": 2 }
              }
            }
            """);
        var facts = Assert.IsType<OpenCodeToolPresentationFacts>(glob.PresentationFacts);

        Assert.Equal("**/*.cs", facts.Pattern);
        Assert.Equal("src", facts.Path);
        Assert.Equal(2, facts.MatchCount);
        Assert.Null(facts.Query);
        Assert.Equal(OpenCodeTaskInputClassification.Unknown, facts.TaskInputClassification);
    }

    [Fact]
    public void FactConflictsAndWrongTypesOmitOnlyAffectedClaims()
    {
        var tool = ParseTool("""
            {
              "type": "tool",
              "callID": "call-edit",
              "tool": "edit",
              "input": { "path": "one.cs", "replaceAll": false, "description": "safe" },
              "state": {
                "status": "completed",
                "input": { "path": "two.cs", "replaceAll": "false", "description": "safe" }
              }
            }
            """);
        var facts = Assert.IsType<OpenCodeToolPresentationFacts>(tool.PresentationFacts);

        Assert.Null(facts.Path);
        Assert.Null(facts.ReplaceAll);
        Assert.Equal("safe", facts.Description);
    }

    [Theory]
    [InlineData("{}", OpenCodeTaskInputClassification.Fresh)]
    [InlineData("{\"task_id\":\"child\"}", OpenCodeTaskInputClassification.Supplied)]
    [InlineData("{\"task_id\":null}", OpenCodeTaskInputClassification.Malformed)]
    [InlineData("{\"task_id\":\"one\",\"TASK_ID\":\"two\"}", OpenCodeTaskInputClassification.Ambiguous)]
    public void TaskInputClassificationIsTriStateAndFailClosed(
        string inputJson,
        OpenCodeTaskInputClassification expected)
    {
        var tool = ParseTool($$"""
            {
              "type": "tool",
              "callID": "call-task",
              "tool": "task",
              "state": { "status": "completed", "input": {{inputJson}} }
            }
            """);

        Assert.Equal(expected, tool.PresentationFacts?.TaskInputClassification);
    }

    [Fact]
    public void ConflictingPartAndStateTaskIdsAreAmbiguous()
    {
        var tool = ParseTool("""
            {
              "type": "tool",
              "callID": "call-task",
              "tool": "task",
              "input": { "task_id": "one" },
              "state": { "status": "completed", "input": { "task_id": "two" } }
            }
            """);

        Assert.Equal(OpenCodeTaskInputClassification.Ambiguous, tool.PresentationFacts?.TaskInputClassification);
    }

    [Fact]
    public void TypedProviderQuestionAndCountClaimsAreAllowlisted()
    {
        var search = ParseTool("""
            {
              "type": "tool",
              "callID": "call-search",
              "tool": "websearch",
              "state": {
                "status": "completed",
                "input": { "query": "query", "numResults": 99 },
                "metadata": { "provider": "parallel", "count": 99 }
              }
            }
            """);
        var question = ParseTool("""
            {
              "type": "tool",
              "callID": "call-question",
              "tool": "question",
              "state": {
                "status": "completed",
                "input": { "questions": [{}, {}, {}] }
              }
            }
            """);

        Assert.Equal("Parallel Web Search", search.PresentationFacts?.SearchProvider);
        Assert.Null(search.PresentationFacts?.MatchCount);
        Assert.Equal(3, question.PresentationFacts?.QuestionCount);
    }

    [Theory]
    [InlineData("cancelled")]
    [InlineData("canceled")]
    [InlineData("error")]
    public void ErrorAndCancellationStatesMapToLiteralErrorStatus(string protocolStatus)
    {
        var tool = ParseTool($$"""
            {
              "type": "tool",
              "callID": "call",
              "tool": "bash",
              "state": { "status": "{{protocolStatus}}", "input": {} }
            }
            """);

        Assert.Equal(OpenCodeToolStatus.Error, tool.Status);
    }

    [Fact]
    public void DuplicateExactTaskOriginPropertiesFailClosed()
    {
        var payloads = new[]
        {
            """
            [{
              "id": "child",
              "parentSessionId": "parent",
              "metadata": {
                "taskOrigin": {
                  "parentSessionId": "parent",
                  "sourceMessageId": "message",
                  "toolCallId": "call",
                  "childSessionId": "child",
                  "agent": "general",
                  "agent": "other"
                }
              }
            }]
            """,
            """
            [{
              "id": "child",
              "parentSessionId": "parent",
              "metadata": {
                "taskOrigin": {
                  "parentSessionId": "parent",
                  "sourceMessageId": "message",
                  "toolCallId": "call",
                  "childSessionId": "child",
                  "agent": "general"
                },
                "taskOrigin": {
                  "parentSessionId": "parent",
                  "sourceMessageId": "message",
                  "toolCallId": "call",
                  "childSessionId": "child",
                  "agent": "general"
                }
              }
            }]
            """,
            """
            [{
              "id": "other",
              "id": "child",
              "parentSessionId": "parent",
              "metadata": {
                "taskOrigin": {
                  "parentSessionId": "parent",
                  "sourceMessageId": "message",
                  "toolCallId": "call",
                  "childSessionId": "child",
                  "agent": "general"
                }
              }
            }]
            """,
            """
            [{
              "id": "child",
              "parentID": "parent",
              "parentSessionId": "parent",
              "metadata": {
                "taskOrigin": {
                  "parentSessionId": "parent",
                  "sourceMessageId": "message",
                  "toolCallId": "call",
                  "childSessionId": "child",
                  "agent": "general"
                }
              }
            }]
            """,
            """
            [{
              "id": "child",
              "parentSessionId": "parent",
              "metadata": {},
              "metadata": {
                "taskOrigin": {
                  "parentSessionId": "parent",
                  "sourceMessageId": "message",
                  "toolCallId": "call",
                  "childSessionId": "child",
                  "agent": "general"
                }
              }
            }]
            """,
        };

        foreach (var payload in payloads)
        {
            var reference = Assert.Single(ParseChildReferences(payload));
            Assert.Null(reference.TaskOrigin);
        }
    }

    [Fact]
    public void PresentationFactsAndTaskOriginsAreEphemeralAcrossSerializationAndSnapshotPreparation()
    {
        var tool = new OpenCodeToolMessagePart("call", "glob", OpenCodeToolStatus.Completed, "title", "summary", null)
        {
            Input = "{\"pattern\":\"*.cs\"}",
            PresentationFacts = new OpenCodeToolPresentationFacts { Pattern = "*.cs", MatchCount = 4 },
        };
        var child = new OpenCodeSessionReference("child", "parent", "child", null, "agent", null, "message", "call")
        {
            TaskOrigin = new OpenCodeTaskOrigin("parent", "message", "call", "child", "agent", false),
            TaskOriginAmbiguous = true,
        };
        var message = new OpenCodeMessage(
            "message",
            OpenCodeMessageRole.Assistant,
            DateTimeOffset.UnixEpoch,
            new OpenCodeMessagePart[] { tool, new OpenCodeChildSessionMessagePart(child) },
            new OpenCodeMessageMetadata(null, null),
            Array.Empty<OpenCodeDiagnosticItem>(),
            OpenCodeMessageActionAvailability.None);
        var snapshot = new OpenCodeSessionSnapshot(
            OpenCodeSessionSnapshot.CurrentSchemaVersion,
            "parent",
            DateTimeOffset.UnixEpoch,
            Path.GetTempPath(),
            OpenCodeSessionState.Ready,
            OpenCodeSessionState.Ready,
            "Ready",
            null,
            new[] { message },
            Array.Empty<OpenCodeToolActivity>(),
            new OpenCodeSessionCapabilities { ChildSessions = new[] { child } },
            null,
            null,
            null,
            null,
            null,
            Array.Empty<OpenCodeSnapshotCheckpointReference>(),
            Array.Empty<OpenCodeSnapshotNotice>());

        var serialized = JsonSerializer.Serialize(tool);
        var stripped = StripSnapshot(snapshot);
        var strippedTool = Assert.IsType<OpenCodeToolMessagePart>(stripped.Messages[0].Parts[0]);
        var strippedPartChild = Assert.IsType<OpenCodeChildSessionMessagePart>(stripped.Messages[0].Parts[1]).Reference;
        var strippedCapabilityChild = Assert.Single(stripped.Capabilities.ChildSessions);

        Assert.DoesNotContain(nameof(OpenCodeToolMessagePart.PresentationFacts), serialized, StringComparison.Ordinal);
        Assert.Null(strippedTool.PresentationFacts);
        Assert.Equal(tool.Input, strippedTool.Input);
        Assert.Null(strippedPartChild.TaskOrigin);
        Assert.False(strippedPartChild.TaskOriginAmbiguous);
        Assert.Null(strippedCapabilityChild.TaskOrigin);
        Assert.False(strippedCapabilityChild.TaskOriginAmbiguous);
        Assert.Equal(1, stripped.SchemaVersion);
    }

    private static OpenCodeToolMessagePart ParseTool(string json)
    {
        using var document = JsonDocument.Parse(json);
        var method = typeof(OpenCodeRuntimeSession).GetMethod(
            "ParseToolPart",
            BindingFlags.Static | BindingFlags.NonPublic)!;
        return (OpenCodeToolMessagePart)method.Invoke(null, new object[] { document.RootElement })!;
    }

    private static IReadOnlyList<OpenCodeSessionReference> ParseChildReferences(string json)
    {
        using var document = JsonDocument.Parse(json);
        var method = typeof(OpenCodeRuntimeSession).GetMethod(
            "ParseSessionReferences",
            BindingFlags.Static | BindingFlags.NonPublic)!;
        return (IReadOnlyList<OpenCodeSessionReference>)method.Invoke(
            null,
            new object?[] { document.RootElement, "parent", null, null, null, null, false })!;
    }

    private static OpenCodeSessionSnapshot StripSnapshot(OpenCodeSessionSnapshot snapshot)
    {
        var method = typeof(OpenCodeRuntimeSession).GetMethod(
            "StripSnapshotEphemeralFacts",
            BindingFlags.Static | BindingFlags.NonPublic)!;
        return (OpenCodeSessionSnapshot)method.Invoke(null, new object[] { snapshot })!;
    }
}
