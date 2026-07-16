using System.Globalization;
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
    [InlineData("{\"task_id\":\"\"}", OpenCodeTaskInputClassification.Fresh)]
    [InlineData("{\"task_id\":\"  \"}", OpenCodeTaskInputClassification.Fresh)]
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
    public void InputAgentProvenanceDistinguishesAbsentValidAndMalformedOrConflicting()
    {
        var absent = ParseTool("""
            {"type":"tool","callID":"call","tool":" task ","state":{"status":"running","input":{}}}
            """);
        var equivalent = ParseTool("""
            {"type":"tool","callID":"call","tool":"task","input":{"subagent_type":"  ExPlOrE  "},"state":{"status":"running","input":{"agent":"explore"}}}
            """);
        var conflicting = ParseTool("""
            {"type":"tool","callID":"call","tool":"task","input":{"subagent_type":"explore"},"state":{"status":"running","input":{"agent":"general"}}}
            """);
        var duplicate = ParseTool("""
            {"type":"tool","callID":"call","tool":"task","state":{"status":"running","input":{"subagent_type":"explore","agent":"explore"}}}
            """);
        var wrongType = ParseTool("""
            {"type":"tool","callID":"call","tool":"task","state":{"status":"running","input":{"subagent_type":42}}}
            """);

        Assert.Equal(OpenCodeTaskInputAgentProvenance.Absent, absent.PresentationFacts?.InputAgentProvenance);
        Assert.Equal(OpenCodeTaskInputAgentProvenance.Valid, equivalent.PresentationFacts?.InputAgentProvenance);
        Assert.Equal("ExPlOrE", equivalent.PresentationFacts?.SubagentType);
        Assert.All(
            new[] { conflicting, duplicate, wrongType },
            tool =>
            {
                Assert.Equal(OpenCodeTaskInputAgentProvenance.Malformed, tool.PresentationFacts?.InputAgentProvenance);
                Assert.Null(tool.PresentationFacts?.SubagentType);
            });
    }

    [Fact]
    public void DependentFactsAreOmittedWhenPrimaryFactIsMissingMalformedOrConflicting()
    {
        var read = ParseTool("""
            {"type":"tool","callID":"read","tool":"read","state":{"status":"completed","input":{"offset":4,"limit":20,"filePath":42}}}
            """);
        var edit = ParseTool("""
            {"type":"tool","callID":"edit","tool":"edit","input":{"filePath":"one.cs","replaceAll":true},"state":{"status":"completed","input":{"filePath":"two.cs","replaceAll":true}}}
            """);
        var search = ParseTool("""
            {"type":"tool","callID":"search","tool":"websearch","state":{"status":"completed","input":{"query":42},"metadata":{"provider":"exa"}}}
            """);
        var importedRead = ParseImportedFacts(new OpenCodeToolMessagePart("read", "read", OpenCodeToolStatus.Completed, null, null, null)
        {
            Input = "{\"offset\":4,\"limit\":20}",
        });
        var importedEdit = ParseImportedFacts(new OpenCodeToolMessagePart("edit", "edit", OpenCodeToolStatus.Completed, null, null, null)
        {
            Input = "{\"replaceAll\":true}",
        });
        var importedSearch = ParseImportedFacts(new OpenCodeToolMessagePart("search", "websearch", OpenCodeToolStatus.Completed, null, null, null)
        {
            Input = "{\"provider\":\"exa\"}",
        });

        Assert.Null(read.PresentationFacts?.Offset);
        Assert.Null(read.PresentationFacts?.Limit);
        Assert.Null(edit.PresentationFacts?.ReplaceAll);
        Assert.Null(search.PresentationFacts?.SearchProvider);
        Assert.Null(importedRead.Offset);
        Assert.Null(importedRead.Limit);
        Assert.Null(importedEdit.ReplaceAll);
        Assert.Null(importedSearch.SearchProvider);
    }

    [Theory]
    [InlineData("", null)]
    [InlineData("  \t\r\n  ", null)]
    [InlineData("\u0001\u200D", null)]
    [InlineData("  Avalonia\t\u200D controls  ", "Avalonia controls")]
    public void WebSearchQueryMustNormalizeToVisibleSingleLineText(string query, string? expected)
    {
        var encodedQuery = JsonSerializer.Serialize(query);
        var live = ParseTool($$"""
            {
              "type": "tool",
              "callID": "search",
              "tool": "websearch",
              "state": {
                "status": "completed",
                "input": { "query": {{encodedQuery}} },
                "metadata": { "provider": "exa" }
              }
            }
            """);
        var imported = ParseImportedFacts(new OpenCodeToolMessagePart("search", "websearch", OpenCodeToolStatus.Completed, null, null, null)
        {
            Input = JsonSerializer.Serialize(new { query, provider = "exa" }),
        });

        Assert.Equal(expected, live.PresentationFacts?.Query);
        Assert.Equal(expected, imported.Query);
        Assert.Equal(expected is null ? null : "Exa Web Search", live.PresentationFacts?.SearchProvider);
        Assert.Equal(expected is null ? null : "Exa Web Search", imported.SearchProvider);
    }

    [Fact]
    public void LiveAndImportedTypedStringFactsAreBoundedBeforePublication()
    {
        var oversized = new string('q', OpenCodeToolPresentationFacts.MaxStringSourceCodeUnits + 5000) + "unreachable";
        var live = ParseTool(JsonSerializer.Serialize(new
        {
            type = "tool",
            callID = "search",
            tool = "websearch",
            state = new
            {
                status = "completed",
                input = new { query = oversized, description = oversized, command = oversized },
                metadata = new { provider = "exa" },
            },
        }));
        var imported = ParseImportedFacts(new OpenCodeToolMessagePart("search", "websearch", OpenCodeToolStatus.Completed, null, null, null)
        {
            Input = JsonSerializer.Serialize(new { query = oversized, description = oversized, command = oversized, provider = "exa" }),
        });

        AssertBoundedFactString(live.PresentationFacts?.Query);
        AssertBoundedFactString(live.PresentationFacts?.Description);
        AssertBoundedFactString(live.PresentationFacts?.Command);
        AssertBoundedFactString(imported.Query);
        AssertBoundedFactString(imported.Description);
        AssertBoundedFactString(imported.Command);
        Assert.Equal("Exa Web Search", live.PresentationFacts?.SearchProvider);
        Assert.Equal("Exa Web Search", imported.SearchProvider);
    }

    [Fact]
    public void WebSearchDuplicateSourcesMergeByFieldSpecificNormalizedEquivalence()
    {
        var equivalent = ParseTool("""
            {
              "type": "tool",
              "callID": "equivalent",
              "tool": "websearch",
              "input": { "query": "  Avalonia\t\u200Dcontrols  " },
              "metadata": { "provider": "  EXA   WEB SEARCH  " },
              "state": {
                "status": "completed",
                "input": { "query": "Avalonia \u0001controls" },
                "metadata": { "provider": "exa web search" }
              }
            }
            """);
        var queryConflict = ParseTool("""
            {"type":"tool","callID":"query-conflict","tool":"websearch","input":{"query":"Avalonia"},"state":{"status":"completed","input":{"query":"Different"},"metadata":{"provider":"exa"}}}
            """);
        var blankConflict = ParseTool("""
            {"type":"tool","callID":"blank","tool":"websearch","input":{"query":"  \u200D  "},"state":{"status":"completed","input":{"query":"Avalonia"},"metadata":{"provider":"exa"}}}
            """);
        var providerConflict = ParseTool("""
            {"type":"tool","callID":"provider-conflict","tool":"websearch","input":{"query":"Avalonia"},"metadata":{"provider":"exa"},"state":{"status":"completed","input":{"query":"Avalonia"},"metadata":{"provider":"parallel"}}}
            """);
        var providerMalformed = ParseTool("""
            {"type":"tool","callID":"provider-malformed","tool":"websearch","input":{"query":"Avalonia"},"metadata":{"provider":"unknown"},"state":{"status":"completed","input":{"query":"Avalonia"},"metadata":{"provider":"UNKNOWN"}}}
            """);
        var genericRawConflict = ParseTool("""
            {"type":"tool","callID":"bash","tool":"bash","input":{"description":" work "},"state":{"status":"completed","input":{"description":"work"}}}
            """);

        Assert.Equal("Avalonia controls", equivalent.PresentationFacts?.Query);
        Assert.Equal("Exa Web Search", equivalent.PresentationFacts?.SearchProvider);
        Assert.Null(queryConflict.PresentationFacts?.Query);
        Assert.Null(queryConflict.PresentationFacts?.SearchProvider);
        Assert.Null(blankConflict.PresentationFacts?.Query);
        Assert.Null(blankConflict.PresentationFacts?.SearchProvider);
        Assert.Equal("Avalonia", providerConflict.PresentationFacts?.Query);
        Assert.Null(providerConflict.PresentationFacts?.SearchProvider);
        Assert.Equal("Avalonia", providerMalformed.PresentationFacts?.Query);
        Assert.Null(providerMalformed.PresentationFacts?.SearchProvider);
        Assert.Null(genericRawConflict.PresentationFacts?.Description);
    }

    [Fact]
    public void WebSearchDuplicateQueryComparisonNeverInfersEqualityFromTruncation()
    {
        var displayPrefix = new string('a', OpenCodeToolPresentationFacts.MaxStringTextElements - 1);
        var afterDisplayLimit = ParseDuplicateWebSearch(displayPrefix + "x-one", displayPrefix + "y-two");
        var boundaryPrefix = new string('b', OpenCodeToolPresentationFacts.MaxStringSourceCodeUnits - 1);
        var differentAtBoundary = ParseDuplicateWebSearch(boundaryPrefix + "x", boundaryPrefix + "y");
        var overBudgetPrefix = new string('c', OpenCodeToolPresentationFacts.MaxStringSourceCodeUnits);
        var sameOverBudgetPrefix = ParseDuplicateWebSearch(overBudgetPrefix + "same", overBudgetPrefix + "same");
        var differentAfterBudget = ParseDuplicateWebSearch(overBudgetPrefix + "left", overBudgetPrefix + "right");
        var surrogateBoundary = ParseDuplicateWebSearch(
            new string('d', OpenCodeToolPresentationFacts.MaxStringSourceCodeUnits - 1) + "😀same",
            new string('d', OpenCodeToolPresentationFacts.MaxStringSourceCodeUnits - 1) + "😀same");
        var shortEquivalent = ParseDuplicateWebSearch("  Avalonia\t\u200Dcontrols  ", "Avalonia \u0001controls");
        var genuineConflict = ParseDuplicateWebSearch("Avalonia controls", "Different controls");
        var singleOversized = ParseSingleSourceWebSearch(overBudgetPrefix + "single-tail");

        Assert.All(
            new[] { afterDisplayLimit, differentAtBoundary, sameOverBudgetPrefix, differentAfterBudget, surrogateBoundary, genuineConflict },
            tool =>
            {
                Assert.Null(tool.PresentationFacts?.Query);
                Assert.Null(tool.PresentationFacts?.SearchProvider);
            });
        Assert.Equal("Avalonia controls", shortEquivalent.PresentationFacts?.Query);
        Assert.Equal("Exa Web Search", shortEquivalent.PresentationFacts?.SearchProvider);
        AssertBoundedFactString(singleOversized.PresentationFacts?.Query, 'c');
        Assert.Equal("Exa Web Search", singleOversized.PresentationFacts?.SearchProvider);
    }

    [Fact]
    public void WebSearchProviderUsesCanonicalProviderFieldOnly()
    {
        var soleEngine = ParseTool("""
            {"type":"tool","callID":"engine","tool":"websearch","state":{"status":"completed","input":{"query":"Avalonia"},"metadata":{"engine":"exa"}}}
            """);
        var soleService = ParseTool("""
            {"type":"tool","callID":"service","tool":"websearch","state":{"status":"completed","input":{"query":"Avalonia"},"metadata":{"service":"exa"}}}
            """);
        var canonicalAndAlias = ParseTool("""
            {"type":"tool","callID":"mixed","tool":"websearch","state":{"status":"completed","input":{"query":"Avalonia"},"metadata":{"provider":"exa","engine":"exa"}}}
            """);
        var aliasPartCanonicalState = ParseTool("""
            {"type":"tool","callID":"cross-one","tool":"websearch","metadata":{"engine":"exa"},"state":{"status":"completed","input":{"query":"Avalonia"},"metadata":{"provider":"exa"}}}
            """);
        var canonicalPartAliasState = ParseTool("""
            {"type":"tool","callID":"cross-two","tool":"websearch","metadata":{"provider":"exa"},"state":{"status":"completed","input":{"query":"Avalonia"},"metadata":{"service":"exa"}}}
            """);
        var canonicalEquivalent = ParseTool("""
            {"type":"tool","callID":"equivalent-provider","tool":"websearch","input":{"query":"Avalonia"},"metadata":{"provider":"  EXA   WEB SEARCH "},"state":{"status":"completed","input":{"query":"Avalonia"},"metadata":{"provider":"exa web search"}}}
            """);
        var canonicalConflict = ParseTool("""
            {"type":"tool","callID":"provider-conflict-two","tool":"websearch","input":{"query":"Avalonia"},"metadata":{"provider":"exa"},"state":{"status":"completed","input":{"query":"Avalonia"},"metadata":{"provider":"parallel"}}}
            """);
        var blankCanonical = ParseTool("""
            {"type":"tool","callID":"blank-provider","tool":"websearch","input":{"query":"Avalonia"},"metadata":{"provider":" "},"state":{"status":"completed","input":{"query":"Avalonia"},"metadata":{"provider":"exa"}}}
            """);
        var importedAlias = ParseImportedFacts(new OpenCodeToolMessagePart("import-alias", "websearch", OpenCodeToolStatus.Completed, null, null, null)
        {
            Input = "{\"query\":\"Avalonia\",\"provider\":\"exa\",\"engine\":\"exa\"}",
        });

        Assert.All(
            new[] { soleEngine, soleService, canonicalAndAlias, aliasPartCanonicalState, canonicalPartAliasState, canonicalConflict, blankCanonical },
            tool =>
            {
                Assert.Equal("Avalonia", tool.PresentationFacts?.Query);
                Assert.Null(tool.PresentationFacts?.SearchProvider);
            });
        Assert.Equal("Avalonia", canonicalEquivalent.PresentationFacts?.Query);
        Assert.Equal("Exa Web Search", canonicalEquivalent.PresentationFacts?.SearchProvider);
        Assert.Equal("Avalonia", importedAlias.Query);
        Assert.Null(importedAlias.SearchProvider);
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
    public void CanonicalFilePathAndAgreeingLegacyFallbackAreMaterializedForFileTools()
    {
        var read = ParseTool("""
            {
              "type": "tool",
              "callID": "call-read",
              "tool": "read",
              "state": { "status": "completed", "input": { "filePath": "src/read.cs" } }
            }
            """);
        var write = ParseTool("""
            {
              "type": "tool",
              "callID": "call-write",
              "tool": "write",
              "state": { "status": "completed", "input": { "path": "src/write.cs" } }
            }
            """);
        var edit = ParseTool("""
            {
              "type": "tool",
              "callID": "call-edit",
              "tool": "edit",
              "state": { "status": "completed", "input": { "filePath": "src/edit.cs", "path": "src/edit.cs" } }
            }
            """);
        var conflict = ParseTool("""
            {
              "type": "tool",
              "callID": "call-conflict",
              "tool": "edit",
              "state": { "status": "completed", "input": { "filePath": "one.cs", "path": "two.cs" } }
            }
            """);

        Assert.Equal("src/read.cs", read.PresentationFacts?.FilePath);
        Assert.Equal("src/write.cs", write.PresentationFacts?.FilePath);
        Assert.Equal("src/edit.cs", edit.PresentationFacts?.FilePath);
        Assert.Null(conflict.PresentationFacts?.FilePath);
        Assert.All(new[] { read, write, edit, conflict }, tool => Assert.Null(tool.PresentationFacts?.Path));
    }

    [Fact]
    public void ImportedFileToolFactsUseCanonicalFilePathWithoutControlParsing()
    {
        var canonical = ParseImportedFacts(new OpenCodeToolMessagePart("call", "read", OpenCodeToolStatus.Completed, null, null, null)
        {
            Input = "{\"filePath\":\"src/imported.cs\"}",
        });
        var agreeingLegacy = ParseImportedFacts(new OpenCodeToolMessagePart("call", "edit", OpenCodeToolStatus.Completed, null, null, null)
        {
            Input = "{\"filePath\":\"src/imported.cs\",\"path\":\"src/imported.cs\"}",
        });
        var conflict = ParseImportedFacts(new OpenCodeToolMessagePart("call", "write", OpenCodeToolStatus.Completed, null, null, null)
        {
            Input = "{\"filePath\":\"one.cs\",\"path\":\"two.cs\"}",
        });

        var importedPatch = MaterializeImportedTool(new OpenCodeToolMessagePart("patch", "apply_patch", OpenCodeToolStatus.Running, null, null, null)
        {
            Input = "{\"patchText\":\"*** Begin Patch\\n*** Update File: src/Imported.cs\\n@@\\n-old\\n+new\\n*** End Patch\"}",
        });

        Assert.Equal("src/imported.cs", canonical.FilePath);
        Assert.Equal("src/imported.cs", agreeingLegacy.FilePath);
        Assert.Null(conflict.FilePath);
        Assert.Equal("1 file, +1/-1", importedPatch.DisplayDescriptor?.PatchProgress?.SummaryText);
    }

    [Fact]
    public void ApplyPatchProgressIsPrecomputedByRuntimeParser()
    {
        var tool = ParseTool("""
            {
              "type": "tool",
              "callID": "call-patch",
              "tool": "apply_patch",
              "state": {
                "status": "running",
                "input": {
                  "patchText": "*** Begin Patch\n*** Update File: src/App.cs\n@@\n-old\n+new\n*** End Patch"
                }
              }
            }
            """);

        var progress = Assert.IsType<OpenCodeToolPatchProgressDescriptor>(tool.DisplayDescriptor?.PatchProgress);
        Assert.Equal("Applying patch", progress.PhaseText);
        Assert.Equal("1 file, +1/-1", progress.SummaryText);
        var file = Assert.Single(progress.Files);
        Assert.Equal("src/App.cs", file.Path);
    }

    [Fact]
    public void DuplicateChildRowsPoisonExactOriginRegardlessOfOrderOrMissingOrigin()
    {
        const string valid = """
            {"id":"child","parentSessionId":"parent","metadata":{"taskOrigin":{"parentSessionId":"parent","sourceMessageId":"message","toolCallId":"call","childSessionId":"child","agent":"general","background":false}}}
            """;
        const string malformed = """
            {"id":"child","parentSessionId":"parent","metadata":{"taskOrigin":{"parentSessionId":"parent","sourceMessageId":"message","toolCallId":"call","childSessionId":"child","agent":42,"background":false}}}
            """;
        const string conflicting = """
            {"id":"child","parentSessionId":"parent","metadata":{"taskOrigin":{"parentSessionId":"parent","sourceMessageId":"other-message","toolCallId":"call","childSessionId":"child","agent":"general","background":false}}}
            """;
        const string absent = """
            {"id":"child","parentSessionId":"parent"}
            """;

        foreach (var other in new[] { malformed, conflicting, absent })
        {
            foreach (var payload in new[] { $"[{valid},{other}]", $"[{other},{valid}]" })
            {
                var references = ParseChildReferences(payload);
                Assert.Equal(2, references.Count);
                Assert.All(references, reference =>
                {
                    Assert.Null(reference.TaskOrigin);
                    Assert.True(reference.TaskOriginAmbiguous);
                });
                Assert.Empty(ExtractChildTaskLifecycles(CreateTaskMessages("general"), references));
            }
        }
    }

    [Fact]
    public void ExactOriginAgentProvenanceSupportsAbsentEquivalentAndRejectsMalformedOrConflicting()
    {
        var absent = ParseChildReferences("""
            [{"id":"child","parentSessionId":"parent","metadata":{"taskOrigin":{"parentSessionId":"parent","sourceMessageId":"message","toolCallId":"call","childSessionId":"child","background":false}}}]
            """);
        var valid = ParseChildReferences("""
            [{"id":"child","parentSessionId":"parent","metadata":{"taskOrigin":{"parentSessionId":"parent","sourceMessageId":"message","toolCallId":"call","childSessionId":"child","agent":"Explore","background":false}}}]
            """);
        var malformed = ParseChildReferences("""
            [{"id":"child","parentSessionId":"parent","metadata":{"taskOrigin":{"parentSessionId":"parent","sourceMessageId":"message","toolCallId":"call","childSessionId":"child","agent":42,"background":false}}}]
            """);

        var absentLifecycle = Assert.Single(ExtractChildTaskLifecycles(CreateTaskMessages("explore"), absent));
        Assert.Equal("explore", absentLifecycle.OriginAgent);
        Assert.Equal(OpenCodeTaskOriginAgentProvenance.Absent, absentLifecycle.OriginAgentProvenance);
        var validLifecycle = Assert.Single(ExtractChildTaskLifecycles(CreateTaskMessages("  EXPLORE  "), valid));
        Assert.Equal("Explore", validLifecycle.OriginAgent);
        Assert.Equal(OpenCodeTaskOriginAgentProvenance.Valid, validLifecycle.OriginAgentProvenance);
        Assert.Empty(ExtractChildTaskLifecycles(CreateTaskMessages("general"), valid));
        Assert.Empty(ExtractChildTaskLifecycles(CreateTaskMessages("explore"), malformed));
        Assert.True(Assert.Single(malformed).TaskOriginAmbiguous);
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
        Assert.Equal(OpenCodeSessionSnapshot.CurrentSchemaVersion, stripped.SchemaVersion);
    }

    private static OpenCodeToolMessagePart ParseDuplicateWebSearch(string partQuery, string stateQuery)
    {
        return ParseTool(JsonSerializer.Serialize(new
        {
            type = "tool",
            callID = Guid.NewGuid().ToString("N"),
            tool = "websearch",
            input = new { query = partQuery },
            metadata = new { provider = "exa" },
            state = new
            {
                status = "completed",
                input = new { query = stateQuery },
                metadata = new { provider = "EXA WEB SEARCH" },
            },
        }));
    }

    private static OpenCodeToolMessagePart ParseSingleSourceWebSearch(string query)
    {
        return ParseTool(JsonSerializer.Serialize(new
        {
            type = "tool",
            callID = "single-oversized",
            tool = "websearch",
            state = new
            {
                status = "completed",
                input = new { query },
                metadata = new { provider = "exa" },
            },
        }));
    }

    private static void AssertBoundedFactString(string? value, char expectedCharacter = 'q')
    {
        var expected = new string(expectedCharacter, OpenCodeToolPresentationFacts.MaxStringTextElements - 1) + "…";
        Assert.NotNull(value);
        Assert.True(value!.Length <= OpenCodeToolPresentationFacts.MaxStringSourceCodeUnits + 1);
        Assert.Equal(expected, value);
        Assert.Equal(OpenCodeToolPresentationFacts.MaxStringTextElements, new StringInfo(value).LengthInTextElements);
        Assert.EndsWith("…", value, StringComparison.Ordinal);
        Assert.DoesNotContain("unreachable", value, StringComparison.Ordinal);
    }

    private static IReadOnlyList<OpenCodeMessage> CreateTaskMessages(string? inputAgent)
    {
        var tool = new OpenCodeToolMessagePart("call", "task", OpenCodeToolStatus.Running, "Task", null, null)
        {
            PresentationFacts = new OpenCodeToolPresentationFacts
            {
                Description = "work",
                SubagentType = inputAgent,
                Background = false,
                TaskInputClassification = OpenCodeTaskInputClassification.Fresh,
            },
        };
        return
        [
            new OpenCodeMessage(
                "message",
                OpenCodeMessageRole.Assistant,
                DateTimeOffset.UnixEpoch,
                [tool],
                new OpenCodeMessageMetadata(null, null),
                Array.Empty<OpenCodeDiagnosticItem>(),
                OpenCodeMessageActionAvailability.None),
        ];
    }

    private static IReadOnlyList<OpenCodeChildTaskLifecycle> ExtractChildTaskLifecycles(
        IReadOnlyList<OpenCodeMessage> messages,
        IReadOnlyList<OpenCodeSessionReference> references)
    {
        var method = typeof(OpenCodeRuntimeSession).GetMethod(
            "ExtractChildTaskLifecycles",
            BindingFlags.Static | BindingFlags.NonPublic)!;
        return (IReadOnlyList<OpenCodeChildTaskLifecycle>)method.Invoke(
            null,
            new object?[] { messages, "parent", references })!;
    }

    private static OpenCodeToolMessagePart MaterializeImportedTool(OpenCodeToolMessagePart tool)
    {
        var method = typeof(OpenCodeRuntimeSession).GetMethod(
            "MaterializeImportedToolPresentation",
            BindingFlags.Static | BindingFlags.NonPublic)!;
        return (OpenCodeToolMessagePart)method.Invoke(null, new object[] { tool })!;
    }

    private static OpenCodeToolPresentationFacts ParseImportedFacts(OpenCodeToolMessagePart tool)
    {
        var method = typeof(OpenCodeRuntimeSession).GetMethod(
            "ParseImportedToolPresentationFacts",
            BindingFlags.Static | BindingFlags.NonPublic)!;
        return (OpenCodeToolPresentationFacts)method.Invoke(null, new object[] { tool })!;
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
