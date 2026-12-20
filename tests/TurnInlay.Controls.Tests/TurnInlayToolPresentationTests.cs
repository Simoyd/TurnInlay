using System.Globalization;
using TurnInlay.Core;

namespace TurnInlay.Controls.Tests;

public sealed class TurnInlayToolPresentationTests
{
    public static TheoryData<string, TurnInlayToolPresentationFacts, string> KnownGrammarCases => new()
    {
        { "bash", new() { Description = "compile solution", Command = "dotnet build" }, "Bash — compile solution" },
        { "bash", new() { Command = "dotnet build" }, "Bash — dotnet build" },
        { "glob", new() { Pattern = "**/*.cs", Path = "src", MatchCount = 1 }, "Glob \"**/*.cs\" in src (1 match)" },
        { "grep", new() { Pattern = "TODO", Path = "src", MatchCount = 2 }, "Grep \"TODO\" in src (2 matches)" },
        { "read", new() { FilePath = "README.md", Offset = 4, Limit = 20 }, "Read README.md [offset=4, limit=20]" },
        { "webfetch", new() { Url = "https://example.test/docs" }, "WebFetch https://example.test/docs" },
        { "websearch", new() { Query = "Avalonia controls", SearchProvider = "Exa Web Search" }, "Exa Web Search \"Avalonia controls\"" },
        { "websearch", new() { Query = "Avalonia controls", SearchProvider = "untrusted provider" }, "Web Search \"Avalonia controls\"" },
        { "write", new() { FilePath = "src/New.cs" }, "Write src/New.cs" },
        { "edit", new() { FilePath = "src/Old.cs", ReplaceAll = false }, "Edit src/Old.cs [replaceAll=false]" },
        { "apply_patch", new(), "Patch" },
        { "question", new() { QuestionCount = 0 }, "Asked 0 questions" },
        { "question", new() { QuestionCount = 1 }, "Asked 1 question" },
        { "skill", new() { Name = "avalonia" }, "Skill \"avalonia\"" },
    };

    [Theory]
    [MemberData(nameof(KnownGrammarCases))]
    public void KnownToolGrammarUsesOnlyTypedFacts(
        string toolName,
        TurnInlayToolPresentationFacts facts,
        string expectedBody)
    {
        var presentation = Create(toolName, TurnInlayToolStatus.Running, facts: facts);

        Assert.Equal(expectedBody, presentation.BodyText);
        Assert.Equal(" — Running", presentation.StatusText);
        Assert.Equal($"{expectedBody} — Running; collapsed", presentation.AutomationName);
    }

    [Theory]
    [InlineData(TurnInlayToolStatus.Pending, " — Pending")]
    [InlineData(TurnInlayToolStatus.Running, " — Running")]
    [InlineData(TurnInlayToolStatus.Completed, " — Completed")]
    [InlineData(TurnInlayToolStatus.Error, " — Error")]
    [InlineData((TurnInlayToolStatus)999, " — Error")]
    public void StatusTokensRemainLiteralAndSeparate(TurnInlayToolStatus status, string expected)
    {
        var presentation = Create("bash", status, facts: new() { Description = "work" });

        Assert.Equal(expected, presentation.StatusText);
        Assert.DoesNotContain(expected.Trim(), presentation.BodyText, StringComparison.Ordinal);
        Assert.Equal("Press Enter or Space to show or hide original tool details.", presentation.AutomationHelpText);
    }

    [Fact]
    public void RawInputIsNeverParsedByControlPresentation()
    {
        var glob = Create("glob", TurnInlayToolStatus.Completed, input: """
            { "pattern": "*.axaml", "path": "src", "secret": "do-not-render" }
            """);
        var search = Create("websearch", TurnInlayToolStatus.Completed, input: """
            { "query": "bounded query", "numResults": 999, "provider": "fake" }
            """);
        var generic = Create("plugin.secret", TurnInlayToolStatus.Completed, fallbackTitle: "safe title", input: """
            { "token": "ordinary-child-sentinel", "command": "also-secret" }
            """);

        Assert.Equal("Glob", glob.BodyText);
        Assert.Equal("Web Search", search.BodyText);
        Assert.Equal("Tool — plugin.secret: safe title", generic.BodyText);
        Assert.DoesNotContain("sentinel", generic.BodyText, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void OversizedAndDeepRawInputRemainUnparsedWithoutTypedFacts()
    {
        var oversized = Create(
            "bash",
            TurnInlayToolStatus.Completed,
            input: "{\"description\":\"" + new string('x', 65 * 1024) + "\"}");
        var deep = Create(
            "read",
            TurnInlayToolStatus.Completed,
            input: new string('[', 17) + "0" + new string(']', 17));
        var canonical = Create(
            "write",
            TurnInlayToolStatus.Completed,
            input: "{\"filePath\":\"one\"}");

        Assert.Equal("Bash", oversized.BodyText);
        Assert.Equal("Read", deep.BodyText);
        Assert.Equal("Write", canonical.BodyText);
    }

    [Theory]
    [InlineData(319, 319, false)]
    [InlineData(320, 320, false)]
    [InlineData(321, 320, true)]
    public void BodyBoundariesUseTextElementSafeEllipsis(int inputLength, int expectedLength, bool ellipsized)
    {
        var bounded = TurnInlayToolPresentation.BoundText(new string('x', inputLength), 320)!;

        Assert.Equal(expectedLength, new StringInfo(bounded).LengthInTextElements);
        Assert.Equal(ellipsized, bounded.EndsWith("…", StringComparison.Ordinal));
    }

    [Fact]
    public void BoundedTextStripsControlsCollapsesWhitespaceAndTruncatesByTextElement()
    {
        var normalized = TurnInlayToolPresentation.BoundText("  alpha\r\n\u200Dbeta\t gamma  ", 160);
        var graphemes = string.Concat(Enumerable.Repeat("e\u0301", 161));
        var bounded = TurnInlayToolPresentation.BoundText(graphemes, 160)!;

        Assert.Equal("alpha beta gamma", normalized);
        Assert.Equal(160, new StringInfo(bounded).LengthInTextElements);
        Assert.EndsWith("…", bounded, StringComparison.Ordinal);
        Assert.False(bounded.EndsWith("\u0301", StringComparison.Ordinal));
    }

    [Fact]
    public void HostSuppliedTypedFactsAreBoundedBeforeControlsPresentation()
    {
        var oversized = new string('x', TurnInlayToolPresentationFacts.MaxStringSourceCodeUnits + 5000) + "unreachable";
        var facts = new TurnInlayToolPresentationFacts
        {
            Query = oversized,
            SearchProvider = "Exa Web Search",
            Description = oversized,
        };

        var expected = new string('x', TurnInlayToolPresentationFacts.MaxStringTextElements - 1) + "…";
        Assert.NotNull(facts.Query);
        Assert.NotNull(facts.Description);
        Assert.Equal(expected, facts.Query);
        Assert.Equal(expected, facts.Description);
        Assert.Equal(TurnInlayToolPresentationFacts.MaxStringTextElements, new StringInfo(facts.Query!).LengthInTextElements);
        Assert.Equal(TurnInlayToolPresentationFacts.MaxStringTextElements, new StringInfo(facts.Description!).LengthInTextElements);
        Assert.DoesNotContain("unreachable", facts.Query, StringComparison.Ordinal);
        Assert.Equal(facts.Query, TurnInlayToolPresentation.BoundText(facts.Query, TurnInlayToolPresentation.MaxFieldTextElements));

        var search = Create("websearch", TurnInlayToolStatus.Completed, facts: facts);
        var bash = Create("bash", TurnInlayToolStatus.Completed, facts: facts);

        Assert.Equal($"Exa Web Search \"{facts.Query}\"", search.BodyText);
        Assert.Equal($"Bash — {facts.Description}", bash.BodyText);
    }

    [Fact]
    public void DefensiveBoundTextUsesFiniteSourceBudgetForUnboundedNonFactInputs()
    {
        var unbounded = new string('x', TurnInlayToolPresentationFacts.MaxStringSourceCodeUnits + 5000) + "unreachable";

        var bounded = TurnInlayToolPresentation.BoundText(unbounded, TurnInlayToolPresentation.MaxFieldTextElements);

        Assert.NotNull(bounded);
        Assert.Equal(TurnInlayToolPresentation.MaxFieldTextElements, new StringInfo(bounded!).LengthInTextElements);
        Assert.EndsWith("…", bounded, StringComparison.Ordinal);
        Assert.DoesNotContain("unreachable", bounded, StringComparison.Ordinal);
    }

    [Fact]
    public void ExactForegroundTaskUsesCanonicalAgentAndDescription()
    {
        var task = CreateTask(TurnInlayTaskBindingAuthority.ExactLiveOrigin, "code-reviewer", false) with
        {
            Title = "child title",
            Status = TurnInlayToolStatus.Running,
        };
        var presentation = Create(
            "task",
            TurnInlayToolStatus.Running,
            facts: new()
            {
                Description = "review changes",
                SubagentType = "code-reviewer",
                TaskInputClassification = TurnInlayTaskInputClassification.Fresh,
            },
            task: task);

        Assert.Equal("Code-Reviewer Task — review changes", presentation.BodyText);
        Assert.Equal(" — Running", presentation.StatusText);
        Assert.True(presentation.IsSpecializedTask);
        Assert.Equal("Code-Reviewer Task — review changes — Running; collapsed", presentation.AutomationName);
        Assert.Equal("Code-Reviewer Task — review changes — Running", presentation.ToolTipText);
    }

    [Theory]
    [InlineData(TurnInlayToolStatus.Pending, "Pending")]
    [InlineData(TurnInlayToolStatus.Running, "Running")]
    [InlineData(TurnInlayToolStatus.Completed, "Completed")]
    [InlineData(TurnInlayToolStatus.Error, "Error")]
    public void ExactForegroundTaskQualificationRetainsEveryLiteralStateForAssistiveSurfaces(
        TurnInlayToolStatus status,
        string expectedState)
    {
        var presentation = Create(
            "task",
            status,
            facts: new() { Description = "review changes" },
            task: CreateTask(TurnInlayTaskBindingAuthority.ExactLiveOrigin, "general", false) with { Status = status });

        Assert.True(presentation.IsSpecializedTask);
        Assert.Equal("General Task — review changes", presentation.BodyText);
        Assert.Equal($" — {expectedState}", presentation.StatusText);
        Assert.Equal($"General Task — review changes — {expectedState}; collapsed", presentation.AutomationName);
        Assert.Equal($"General Task — review changes — {expectedState}", presentation.ToolTipText);
        Assert.Contains($"Current task status: {expectedState}.", presentation.AutomationHelpText, StringComparison.Ordinal);
    }

    [Fact]
    public void UnqualifiedPendingTaskUsesSafeDelegatingPlaceholderWithoutUntrustedActivity()
    {
        var activity = new TurnInlayTaskActivitySummary(
            "bash",
            TurnInlayToolStatus.Running,
            "untrusted child activity",
            DateTimeOffset.UnixEpoch);

        var presentation = Create(
            "  TaSk  ",
            TurnInlayToolStatus.Pending,
            fallbackTitle: "untrusted title",
            facts: new() { Description = "untrusted description", SubagentType = "untrusted-agent" },
            task: CreateTask(TurnInlayTaskBindingAuthority.Inferred, "untrusted-agent", false),
            activity: activity);

        Assert.Equal("Delegating…", presentation.BodyText);
        Assert.Equal(" — Pending", presentation.StatusText);
        Assert.False(presentation.IsSpecializedTask);
        Assert.True(presentation.IsPendingTaskPlaceholder);
        Assert.Null(presentation.SecondaryText);
        Assert.Equal("Delegating… — Pending; collapsed", presentation.AutomationName);
        Assert.Equal("Delegating… — Pending", presentation.ToolTipText);
        Assert.Equal(
            "Press Enter or Space to show or hide original tool details. Current task status: Pending.",
            presentation.AutomationHelpText);
        Assert.DoesNotContain("untrusted", presentation.AutomationHelpText, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void TaskAgentConflictAndInferredBindingRemainGeneric()
    {
        var exactConflict = Create(
            "task",
            TurnInlayToolStatus.Running,
            fallbackTitle: "visible fallback",
            facts: new() { Description = "private description", SubagentType = "scout", InputAgentProvenance = TurnInlayTaskInputAgentProvenance.Malformed },
            task: CreateTask(TurnInlayTaskBindingAuthority.ExactLiveOrigin, "investigate", false) with
            {
                InputAgentProvenance = TurnInlayTaskInputAgentProvenance.Malformed,
            });
        var inferred = Create(
            "task",
            TurnInlayToolStatus.Completed,
            fallbackTitle: "visible fallback",
            facts: new() { Description = "private description", SubagentType = "scout" },
            task: CreateTask(TurnInlayTaskBindingAuthority.Inferred, "scout", false));

        Assert.Equal("Tool — task: visible fallback", exactConflict.BodyText);
        Assert.Equal("Tool — task: visible fallback", inferred.BodyText);
        Assert.False(exactConflict.IsSpecializedTask);
        Assert.False(inferred.IsSpecializedTask);
        Assert.DoesNotContain("private description", exactConflict.BodyText, StringComparison.Ordinal);
    }

    [Fact]
    public void VerifiedReceiptUsesFrozenDescriptionAndBoundedSummary()
    {
        var task = CreateTask(TurnInlayTaskBindingAuthority.VerifiedCompletedReceipt, "general", false) with
        {
            VerifiedDescription = "frozen description",
            Title = "mutable title",
        };
        var activity = new TurnInlayTaskActivitySummary("", TurnInlayToolStatus.Completed, null, DateTimeOffset.UnixEpoch)
        {
            Kind = TurnInlayTaskActivitySummaryKind.FinalSummary,
            ToolCallCount = 12,
            Duration = TimeSpan.FromSeconds(65.9),
        };
        var presentation = Create(
            "task",
            TurnInlayToolStatus.Completed,
            facts: new() { Description = "new description", SubagentType = "later-agent" },
            task: task,
            activity: activity);

        Assert.Equal("General Task — frozen description", presentation.BodyText);
        Assert.Equal("↳ 12 toolcalls · 1m 5s", presentation.SecondaryText);
        Assert.Contains("↳ 12 toolcalls · 1m 5s", presentation.ToolTipText, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(1, "↳ 1 toolcall")]
    [InlineData(2, "↳ 2 toolcalls")]
    public void TaskCountUsesExactSelectedGrammar(int count, string expected)
    {
        var activity = new TurnInlayTaskActivitySummary("toolcalls", TurnInlayToolStatus.Running, null, DateTimeOffset.UnixEpoch)
        {
            Kind = TurnInlayTaskActivitySummaryKind.ToolCallCount,
            ToolCallCount = count,
        };

        var presentation = Create(
            "task",
            TurnInlayToolStatus.Running,
            facts: new() { Description = "work" },
            task: CreateTask(TurnInlayTaskBindingAuthority.ExactLiveOrigin, "general", false),
            activity: activity);

        Assert.Equal(expected, presentation.SecondaryText);
        Assert.Contains(expected, presentation.AutomationHelpText, StringComparison.Ordinal);
    }

    [Fact]
    public void LongPathAndNonPathActivityRemainCompleteThroughPresentationWhileExistingBoundsRemain()
    {
        var titles = new[]
        {
            "/workspace/root/" + new string('p', 300) + "/ending/ActivityFile.cs",
            "processing " + new string('n', 300) + " final detail",
        };

        foreach (var title in titles)
        {
            var activity = new TurnInlayTaskActivitySummary("read", TurnInlayToolStatus.Running, title, DateTimeOffset.UnixEpoch);
            var presentation = Create(
                "task",
                TurnInlayToolStatus.Running,
                facts: new() { Description = new string('b', 500) },
                task: CreateTask(TurnInlayTaskBindingAuthority.ExactLiveOrigin, "general", false),
                activity: activity);
            var expected = $"↳ Read: {title}";

            Assert.Equal(expected, presentation.SecondaryText);
            Assert.EndsWith(title, presentation.ToolTipText, StringComparison.Ordinal);
            Assert.True(new StringInfo(presentation.BodyText).LengthInTextElements <= TurnInlayToolPresentation.MaxBodyTextElements);
            Assert.EndsWith("…", presentation.BodyText, StringComparison.Ordinal);
            Assert.Equal(TurnInlayToolPresentation.MaxBodyTextElements, new StringInfo(presentation.AutomationHelpText).LengthInTextElements);
            Assert.EndsWith("…", presentation.AutomationHelpText, StringComparison.Ordinal);
        }
    }

    [Theory]
    [InlineData("todo")]
    [InlineData("todo-write")]
    [InlineData("plugin.todowrite")]
    public void TodoAliasesRemainGenericTools(string toolName)
    {
        var presentation = Create(toolName, TurnInlayToolStatus.Running, fallbackTitle: "Update todos");

        Assert.Equal($"Tool — {toolName}: Update todos", presentation.BodyText);
    }

    [Fact]
    public void ExactTaskRejectsAnOriginAgentThatNormalizesToEmpty()
    {
        var presentation = Create(
            "task",
            TurnInlayToolStatus.Running,
            fallbackTitle: "safe fallback",
            facts: new() { Description = "private description" },
            task: CreateTask(TurnInlayTaskBindingAuthority.ExactLiveOrigin, "\u200D\u0001", false));

        Assert.Equal("Tool — task: safe fallback", presentation.BodyText);
        Assert.DoesNotContain("private description", presentation.BodyText, StringComparison.Ordinal);
    }

    [Fact]
    public void CanonicalToolIdentityTrimsWithoutFoldingAliases()
    {
        var task = Create(
            "  TaSk  ",
            TurnInlayToolStatus.Running,
            facts: new() { Description = "work" },
            task: CreateTask(TurnInlayTaskBindingAuthority.ExactLiveOrigin, "general", false));
        var patch = Create("  APPLY_PATCH  ", TurnInlayToolStatus.Completed);
        var todoAlias = Create("todo-write", TurnInlayToolStatus.Running, fallbackTitle: "Update todos");

        Assert.Equal("General Task — work", task.BodyText);
        Assert.Equal("Patch", patch.BodyText);
        Assert.Equal("Tool — todo-write: Update todos", todoAlias.BodyText);
    }

    [Fact]
    public void DescriptorFreePatchAliasRemainsGenericWhileApplyPatchAndDescriptorsRemainAuthorized()
    {
        var alias = new TurnInlayToolMessagePart("alias", "patch", TurnInlayToolStatus.Running, null, null, null);
        var canonical = alias with { CallId = "canonical", ToolName = "apply_patch" };
        var describedAlias = alias with
        {
            CallId = "described",
            DisplayDescriptor = new TurnInlayToolDisplayDescriptor(null, null, null)
            {
                PatchProgress = new TurnInlayToolPatchProgressDescriptor("Reviewing patch", "descriptor scope"),
            },
        };

        Assert.Null(TurnInlayPatchProgressViewItem.TryCreate(alias));
        Assert.Equal("waiting for patch text", TurnInlayPatchProgressViewItem.TryCreate(canonical)?.SummaryText);
        Assert.Equal("descriptor scope", TurnInlayPatchProgressViewItem.TryCreate(describedAlias)?.SummaryText);
    }

    [Fact]
    public void DependentAdjunctsRequireValidPrimaryFactsForEveryStatus()
    {
        foreach (var status in Enum.GetValues<TurnInlayToolStatus>())
        {
            Assert.Equal("Read", Create("read", status, facts: new() { Offset = 4, Limit = 20 }).BodyText);
            Assert.Equal("Edit", Create("edit", status, facts: new() { ReplaceAll = true }).BodyText);
            Assert.Equal("Web Search", Create("websearch", status, facts: new() { SearchProvider = "Exa Web Search" }).BodyText);
        }
    }

    [Fact]
    public void ExpansionChangesAutomationStateWithoutChangingVisibleText()
    {
        var collapsed = Create("bash", TurnInlayToolStatus.Completed, facts: new() { Description = "build" });
        var expanded = collapsed.WithExpansion(true);

        Assert.Equal(collapsed.BodyText, expanded.BodyText);
        Assert.Equal(collapsed.StatusText, expanded.StatusText);
        Assert.EndsWith("; expanded", expanded.AutomationName, StringComparison.Ordinal);
    }

    private static TurnInlayToolPresentation Create(
        string toolName,
        TurnInlayToolStatus status,
        string? fallbackTitle = null,
        string? input = null,
        TurnInlayToolPresentationFacts? facts = null,
        TurnInlaySessionBoundTask? task = null,
        TurnInlayTaskActivitySummary? activity = null)
    {
        var part = new TurnInlayToolMessagePart("call", toolName, status, fallbackTitle, null, null)
        {
            Input = input,
            PresentationFacts = facts,
        };
        return TurnInlayToolPresentation.Create(part, toolName, fallbackTitle, task, activity, todoDetails: null);
    }

    private static TurnInlaySessionBoundTask CreateTask(
        TurnInlayTaskBindingAuthority authority,
        string? agent,
        bool? background)
    {
        return new TurnInlaySessionBoundTask(
            new TurnInlaySessionBoundTaskKey("parent", "message", "call"),
            new TurnInlaySessionReference("child", "parent", "child title", null, agent, null, "message", "call"),
            TurnInlayToolStatus.Completed,
            "child title",
            null,
            null,
            null,
            DateTimeOffset.UnixEpoch)
        {
            Authority = authority,
            OriginAgent = agent,
            OriginBackground = background,
            InputClassification = TurnInlayTaskInputClassification.Fresh,
        };
    }
}
