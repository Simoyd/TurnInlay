using System.Globalization;
using OpenCodeAvalonia.Core;

namespace OpenCodeAvalonia.Controls.Tests;

public sealed class OpenCodeToolPresentationTests
{
    public static TheoryData<string, OpenCodeToolPresentationFacts, string> KnownGrammarCases => new()
    {
        { "bash", new() { Description = "compile solution", Command = "dotnet build" }, "Bash — compile solution" },
        { "bash", new() { Command = "dotnet build" }, "Bash — dotnet build" },
        { "glob", new() { Pattern = "**/*.cs", Path = "src", MatchCount = 1 }, "Glob \"**/*.cs\" in src (1 match)" },
        { "grep", new() { Pattern = "TODO", Path = "src", MatchCount = 2 }, "Grep \"TODO\" in src (2 matches)" },
        { "read", new() { Path = "README.md", Offset = 4, Limit = 20 }, "Read README.md [offset=4, limit=20]" },
        { "webfetch", new() { Url = "https://example.test/docs" }, "WebFetch https://example.test/docs" },
        { "websearch", new() { Query = "Avalonia controls", SearchProvider = "Exa Web Search" }, "Exa Web Search \"Avalonia controls\"" },
        { "websearch", new() { Query = "Avalonia controls", SearchProvider = "untrusted provider" }, "Web Search \"Avalonia controls\"" },
        { "write", new() { Path = "src/New.cs" }, "Write src/New.cs" },
        { "edit", new() { Path = "src/Old.cs", ReplaceAll = false }, "Edit src/Old.cs [replaceAll=false]" },
        { "apply_patch", new(), "Patch" },
        { "question", new() { QuestionCount = 0 }, "Asked 0 questions" },
        { "question", new() { QuestionCount = 1 }, "Asked 1 question" },
        { "skill", new() { Name = "avalonia" }, "Skill \"avalonia\"" },
    };

    [Theory]
    [MemberData(nameof(KnownGrammarCases))]
    public void KnownToolGrammarUsesOnlyTypedFacts(
        string toolName,
        OpenCodeToolPresentationFacts facts,
        string expectedBody)
    {
        var presentation = Create(toolName, OpenCodeToolStatus.Running, facts: facts);

        Assert.Equal(expectedBody, presentation.BodyText);
        Assert.Equal(" — Running", presentation.StatusText);
        Assert.Equal($"{expectedBody} — Running; collapsed", presentation.AutomationName);
    }

    [Theory]
    [InlineData(OpenCodeToolStatus.Pending, " — Pending")]
    [InlineData(OpenCodeToolStatus.Running, " — Running")]
    [InlineData(OpenCodeToolStatus.Completed, " — Completed")]
    [InlineData(OpenCodeToolStatus.Error, " — Error")]
    [InlineData((OpenCodeToolStatus)999, " — Error")]
    public void StatusTokensRemainLiteralAndSeparate(OpenCodeToolStatus status, string expected)
    {
        var presentation = Create("bash", status, facts: new() { Description = "work" });

        Assert.Equal(expected, presentation.StatusText);
        Assert.DoesNotContain(expected.Trim(), presentation.BodyText, StringComparison.Ordinal);
    }

    [Fact]
    public void InputFallbackIsAllowlistedBoundedAndDoesNotPresentRequestedSearchCount()
    {
        var glob = Create("glob", OpenCodeToolStatus.Completed, input: """
            { "pattern": "*.axaml", "path": "src", "secret": "do-not-render" }
            """);
        var search = Create("websearch", OpenCodeToolStatus.Completed, input: """
            { "query": "bounded query", "numResults": 999, "provider": "fake" }
            """);
        var generic = Create("plugin.secret", OpenCodeToolStatus.Completed, fallbackTitle: "safe title", input: """
            { "token": "ordinary-child-sentinel", "command": "also-secret" }
            """);

        Assert.Equal("Glob \"*.axaml\" in src", glob.BodyText);
        Assert.DoesNotContain("secret", glob.BodyText, StringComparison.OrdinalIgnoreCase);
        Assert.Equal("Web Search \"bounded query\"", search.BodyText);
        Assert.DoesNotContain("999", search.BodyText, StringComparison.Ordinal);
        Assert.Equal("Tool — plugin.secret: safe title", generic.BodyText);
        Assert.DoesNotContain("sentinel", generic.BodyText, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void OversizedDeepAndConflictingFallbackInputFailsClosed()
    {
        var oversized = Create(
            "bash",
            OpenCodeToolStatus.Completed,
            input: "{\"description\":\"" + new string('x', 65 * 1024) + "\"}");
        var deep = Create(
            "read",
            OpenCodeToolStatus.Completed,
            input: new string('[', 17) + "0" + new string(']', 17));
        var conflicting = Create(
            "write",
            OpenCodeToolStatus.Completed,
            input: "{\"path\":\"one\",\"PATH\":\"two\"}");

        Assert.Equal("Bash", oversized.BodyText);
        Assert.Equal("Read", deep.BodyText);
        Assert.Equal("Write", conflicting.BodyText);
    }

    [Fact]
    public void InputFallbackAcceptsExactByteAndDepthLimitsAndRejectsTheFirstOverage()
    {
        const int maxBytes = 64 * 1024;
        const string prefix = "{\"command\":\"";
        const string suffix = "\"}";
        var exactInput = prefix + new string('x', maxBytes - prefix.Length - suffix.Length) + suffix;
        var overInput = prefix + new string('x', maxBytes - prefix.Length - suffix.Length + 1) + suffix;
        var exactDepth = "{\"command\":\"ok\",\"nested\":" + new string('[', 15) + "0" + new string(']', 15) + "}";
        var overDepth = "{\"command\":\"ok\",\"nested\":" + new string('[', 16) + "0" + new string(']', 16) + "}";

        Assert.StartsWith("Bash — ", Create("bash", OpenCodeToolStatus.Completed, input: exactInput).BodyText, StringComparison.Ordinal);
        Assert.Equal("Bash", Create("bash", OpenCodeToolStatus.Completed, input: overInput).BodyText);
        Assert.Equal("Bash — ok", Create("bash", OpenCodeToolStatus.Completed, input: exactDepth).BodyText);
        Assert.Equal("Bash", Create("bash", OpenCodeToolStatus.Completed, input: overDepth).BodyText);
    }

    [Theory]
    [InlineData(319, 319, false)]
    [InlineData(320, 320, false)]
    [InlineData(321, 320, true)]
    public void BodyBoundariesUseTextElementSafeEllipsis(int inputLength, int expectedLength, bool ellipsized)
    {
        var bounded = OpenCodeToolPresentation.BoundText(new string('x', inputLength), 320)!;

        Assert.Equal(expectedLength, new StringInfo(bounded).LengthInTextElements);
        Assert.Equal(ellipsized, bounded.EndsWith("…", StringComparison.Ordinal));
    }

    [Fact]
    public void BoundedTextStripsControlsCollapsesWhitespaceAndTruncatesByTextElement()
    {
        var normalized = OpenCodeToolPresentation.BoundText("  alpha\r\n\u200Dbeta\t gamma  ", 160);
        var graphemes = string.Concat(Enumerable.Repeat("e\u0301", 161));
        var bounded = OpenCodeToolPresentation.BoundText(graphemes, 160)!;

        Assert.Equal("alpha beta gamma", normalized);
        Assert.Equal(160, new StringInfo(bounded).LengthInTextElements);
        Assert.EndsWith("…", bounded, StringComparison.Ordinal);
        Assert.False(bounded.EndsWith("\u0301", StringComparison.Ordinal));
    }

    [Fact]
    public void ExactForegroundTaskUsesCanonicalAgentAndDescription()
    {
        var task = CreateTask(OpenCodeTaskBindingAuthority.ExactLiveOrigin, "code-reviewer", false) with
        {
            Title = "child title",
        };
        var presentation = Create(
            "task",
            OpenCodeToolStatus.Running,
            facts: new()
            {
                Description = "review changes",
                SubagentType = "code-reviewer",
                TaskInputClassification = OpenCodeTaskInputClassification.Fresh,
            },
            task: task);

        Assert.Equal("Code-Reviewer Task — review changes", presentation.BodyText);
        Assert.Equal(" — Running", presentation.StatusText);
    }

    [Fact]
    public void TaskAgentConflictAndInferredBindingRemainGeneric()
    {
        var exactConflict = Create(
            "task",
            OpenCodeToolStatus.Running,
            fallbackTitle: "visible fallback",
            facts: new() { Description = "private description", SubagentType = "scout" },
            task: CreateTask(OpenCodeTaskBindingAuthority.ExactLiveOrigin, "investigate", false));
        var inferred = Create(
            "task",
            OpenCodeToolStatus.Completed,
            fallbackTitle: "visible fallback",
            facts: new() { Description = "private description", SubagentType = "scout" },
            task: CreateTask(OpenCodeTaskBindingAuthority.Inferred, "scout", false));

        Assert.Equal("Tool — task: visible fallback", exactConflict.BodyText);
        Assert.Equal("Tool — task: visible fallback", inferred.BodyText);
        Assert.DoesNotContain("private description", exactConflict.BodyText, StringComparison.Ordinal);
    }

    [Fact]
    public void VerifiedReceiptUsesFrozenDescriptionAndBoundedSummary()
    {
        var task = CreateTask(OpenCodeTaskBindingAuthority.VerifiedCompletedReceipt, "general", false) with
        {
            VerifiedDescription = "frozen description",
            Title = "mutable title",
        };
        var activity = new OpenCodeTaskActivitySummary("", OpenCodeToolStatus.Completed, null, DateTimeOffset.UnixEpoch)
        {
            Kind = OpenCodeTaskActivitySummaryKind.FinalSummary,
            ToolCallCount = 12,
            Duration = TimeSpan.FromSeconds(65.9),
        };
        var presentation = Create(
            "task",
            OpenCodeToolStatus.Completed,
            facts: new() { Description = "new description", SubagentType = "later-agent" },
            task: task,
            activity: activity);

        Assert.Equal("General Task — frozen description", presentation.BodyText);
        Assert.Equal("↳ 12 tool calls · 1m 5s", presentation.SecondaryText);
        Assert.Contains("↳ 12 tool calls · 1m 5s", presentation.ToolTipText, StringComparison.Ordinal);
    }

    [Fact]
    public void ExactTaskRejectsAnOriginAgentThatNormalizesToEmpty()
    {
        var presentation = Create(
            "task",
            OpenCodeToolStatus.Running,
            fallbackTitle: "safe fallback",
            facts: new() { Description = "private description" },
            task: CreateTask(OpenCodeTaskBindingAuthority.ExactLiveOrigin, "\u200D\u0001", false));

        Assert.Equal("Tool — task: safe fallback", presentation.BodyText);
        Assert.DoesNotContain("private description", presentation.BodyText, StringComparison.Ordinal);
    }

    [Fact]
    public void ExpansionChangesAutomationStateWithoutChangingVisibleText()
    {
        var collapsed = Create("bash", OpenCodeToolStatus.Completed, facts: new() { Description = "build" });
        var expanded = collapsed.WithExpansion(true);

        Assert.Equal(collapsed.BodyText, expanded.BodyText);
        Assert.Equal(collapsed.StatusText, expanded.StatusText);
        Assert.EndsWith("; expanded", expanded.AutomationName, StringComparison.Ordinal);
    }

    private static OpenCodeToolPresentation Create(
        string toolName,
        OpenCodeToolStatus status,
        string? fallbackTitle = null,
        string? input = null,
        OpenCodeToolPresentationFacts? facts = null,
        OpenCodeSessionBoundTask? task = null,
        OpenCodeTaskActivitySummary? activity = null)
    {
        var part = new OpenCodeToolMessagePart("call", toolName, status, fallbackTitle, null, null)
        {
            Input = input,
            PresentationFacts = facts,
        };
        return OpenCodeToolPresentation.Create(part, toolName, fallbackTitle, task, activity, todoDetails: null);
    }

    private static OpenCodeSessionBoundTask CreateTask(
        OpenCodeTaskBindingAuthority authority,
        string? agent,
        bool? background)
    {
        return new OpenCodeSessionBoundTask(
            new OpenCodeSessionBoundTaskKey("parent", "message", "call"),
            new OpenCodeSessionReference("child", "parent", "child title", null, agent, null, "message", "call"),
            OpenCodeToolStatus.Completed,
            "child title",
            null,
            null,
            null,
            DateTimeOffset.UnixEpoch)
        {
            Authority = authority,
            OriginAgent = agent,
            OriginBackground = background,
            InputClassification = OpenCodeTaskInputClassification.Fresh,
        };
    }
}
