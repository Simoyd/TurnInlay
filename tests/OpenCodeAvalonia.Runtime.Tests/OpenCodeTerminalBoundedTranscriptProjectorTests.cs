using OpenCodeAvalonia.Core;
using OpenCodeAvalonia.Runtime;

namespace OpenCodeAvalonia.Runtime.Tests;

public sealed class OpenCodeTerminalBoundedTranscriptProjectorTests
{
    [Fact]
    public void CompletedMultiPromptIntervalCollapsesWhileUnfinishedSuffixStaysRaw()
    {
        var promptA = Row("prompt-a", OpenCodeTranscriptSemanticRowKind.Ordinary, OpenCodeMessageRole.User, Text("Prompt A"));
        var workingA = Row("working-a", OpenCodeTranscriptSemanticRowKind.Working, OpenCodeMessageRole.Assistant, Tool("call-a"));
        var promptB = Row("prompt-b", OpenCodeTranscriptSemanticRowKind.Ordinary, OpenCodeMessageRole.User, Text("Prompt B"));
        var workingB = Row("working-b", OpenCodeTranscriptSemanticRowKind.Working, OpenCodeMessageRole.Assistant, Text("Working B"));
        var finalB = Row("final-b", OpenCodeTranscriptSemanticRowKind.Final, OpenCodeMessageRole.Assistant, Text("Final B"));
        var promptC = Row("prompt-c", OpenCodeTranscriptSemanticRowKind.Ordinary, OpenCodeMessageRole.User, Text("Prompt C"));
        var workingC = Row("working-c", OpenCodeTranscriptSemanticRowKind.Working, OpenCodeMessageRole.Assistant, Text("Working C"));
        OpenCodeTranscriptSemanticRow[] source = [promptA, workingA, promptB, workingB, finalB, promptC, workingC];

        var projected = OpenCodeTerminalBoundedTranscriptProjector.Project(source);
        var reopened = OpenCodeTerminalBoundedTranscriptProjector.Project(source);

        Assert.Equal(
            ["prompt-a", "working-a", "Continued with follow-up", "prompt-b", "working-b", "final-b", "prompt-c", "working-c"],
            projected.Select(DisplayIdentity));
        Assert.Equal(
            [
                OpenCodeTranscriptSemanticRowKind.Ordinary,
                OpenCodeTranscriptSemanticRowKind.Working,
                OpenCodeTranscriptSemanticRowKind.Ordinary,
                OpenCodeTranscriptSemanticRowKind.Ordinary,
                OpenCodeTranscriptSemanticRowKind.Working,
                OpenCodeTranscriptSemanticRowKind.Final,
                OpenCodeTranscriptSemanticRowKind.Ordinary,
                OpenCodeTranscriptSemanticRowKind.Ordinary,
            ],
            projected.Select(static row => row.Kind));
        Assert.Same(workingA.Message, projected[1].Message);
        Assert.Same(workingB.Message, projected[4].Message);
        Assert.Same(finalB.Message, projected[5].Message);
        Assert.Same(workingC.Message, projected[7].Message);
        Assert.Equal(
            projected.Select(ProjectionIdentity),
            reopened.Select(ProjectionIdentity));
    }

    [Fact]
    public void NoFinalLeavesEveryWorkingRowRawWithoutContinuation()
    {
        OpenCodeTranscriptSemanticRow[] source =
        [
            Row("prompt-a", OpenCodeTranscriptSemanticRowKind.Ordinary, OpenCodeMessageRole.User, Text("Prompt A")),
            Row("working-a", OpenCodeTranscriptSemanticRowKind.Working, OpenCodeMessageRole.Assistant, Text("Working A")),
            Row("prompt-b", OpenCodeTranscriptSemanticRowKind.Ordinary, OpenCodeMessageRole.User, Text("Prompt B")),
            Row("working-b", OpenCodeTranscriptSemanticRowKind.Working, OpenCodeMessageRole.Assistant, Tool("call-b")),
        ];

        var projected = OpenCodeTerminalBoundedTranscriptProjector.Project(source);

        Assert.Equal(source.Select(static row => row.StableId), projected.Select(static row => row.StableId));
        Assert.All(projected, static row => Assert.Equal(OpenCodeTranscriptSemanticRowKind.Ordinary, row.Kind));
        Assert.DoesNotContain(projected, static row => OpenCodeTerminalBoundedTranscriptProjector.IsContinuationMessage(row.Message));
        Assert.Equal(OpenCodeTranscriptSemanticRowKind.Working, source[1].Kind);
        Assert.Equal(OpenCodeTranscriptSemanticRowKind.Working, source[3].Kind);
    }

    [Fact]
    public void LaterFinalClosesTheCompletePreviouslyRawSuffix()
    {
        OpenCodeTranscriptSemanticRow[] unfinished =
        [
            Row("prompt-a", OpenCodeTranscriptSemanticRowKind.Ordinary, OpenCodeMessageRole.User, Text("Prompt A")),
            Row("working-a", OpenCodeTranscriptSemanticRowKind.Working, OpenCodeMessageRole.Assistant, Text("Working A")),
            Row("prompt-b", OpenCodeTranscriptSemanticRowKind.Ordinary, OpenCodeMessageRole.User, Text("Prompt B")),
            Row("working-b", OpenCodeTranscriptSemanticRowKind.Working, OpenCodeMessageRole.Assistant, Text("Working B")),
        ];

        var raw = OpenCodeTerminalBoundedTranscriptProjector.Project(unfinished);
        var completed = OpenCodeTerminalBoundedTranscriptProjector.Project(
            [.. unfinished, Row("final-b", OpenCodeTranscriptSemanticRowKind.Final, OpenCodeMessageRole.Assistant, Text("Final B"))]);

        Assert.Equal(
            [
                OpenCodeTranscriptSemanticRowKind.Ordinary,
                OpenCodeTranscriptSemanticRowKind.Ordinary,
                OpenCodeTranscriptSemanticRowKind.Ordinary,
                OpenCodeTranscriptSemanticRowKind.Ordinary,
            ],
            raw.Select(static row => row.Kind));
        Assert.Equal(
            ["prompt-a", "working-a", "Continued with follow-up", "prompt-b", "working-b", "final-b"],
            completed.Select(DisplayIdentity));
        Assert.Equal(OpenCodeTranscriptSemanticRowKind.Working, completed[1].Kind);
        Assert.Equal(OpenCodeTranscriptSemanticRowKind.Working, completed[4].Kind);
        Assert.Equal(OpenCodeTranscriptSemanticRowKind.Final, completed[5].Kind);
    }

    [Fact]
    public void MultipleFinalsCloseIndependentIntervals()
    {
        OpenCodeTranscriptSemanticRow[] source =
        [
            Row("prompt-a", OpenCodeTranscriptSemanticRowKind.Ordinary, OpenCodeMessageRole.User, Text("Prompt A")),
            Row("working-a", OpenCodeTranscriptSemanticRowKind.Working, OpenCodeMessageRole.Assistant, Text("Working A")),
            Row("final-a", OpenCodeTranscriptSemanticRowKind.Final, OpenCodeMessageRole.Assistant, Text("Final A")),
            Row("prompt-b", OpenCodeTranscriptSemanticRowKind.Ordinary, OpenCodeMessageRole.User, Text("Prompt B")),
            Row("working-b", OpenCodeTranscriptSemanticRowKind.Working, OpenCodeMessageRole.Assistant, Text("Working B")),
            Row("prompt-c", OpenCodeTranscriptSemanticRowKind.Ordinary, OpenCodeMessageRole.User, Text("Prompt C")),
            Row("working-c", OpenCodeTranscriptSemanticRowKind.Working, OpenCodeMessageRole.Assistant, Text("Working C")),
            Row("final-c", OpenCodeTranscriptSemanticRowKind.Final, OpenCodeMessageRole.Assistant, Text("Final C")),
            Row("prompt-d", OpenCodeTranscriptSemanticRowKind.Ordinary, OpenCodeMessageRole.User, Text("Prompt D")),
            Row("working-d", OpenCodeTranscriptSemanticRowKind.Working, OpenCodeMessageRole.Assistant, Text("Working D")),
        ];

        var projected = OpenCodeTerminalBoundedTranscriptProjector.Project(source);

        Assert.Equal(
            ["prompt-a", "working-a", "final-a", "prompt-b", "working-b", "Continued with follow-up", "prompt-c", "working-c", "final-c", "prompt-d", "working-d"],
            projected.Select(DisplayIdentity));
        Assert.Equal(OpenCodeTranscriptSemanticRowKind.Final, projected[2].Kind);
        Assert.Equal(OpenCodeTranscriptSemanticRowKind.Final, projected[8].Kind);
        Assert.Equal(OpenCodeTranscriptSemanticRowKind.Ordinary, projected[10].Kind);
    }

    [Fact]
    public void EmptyPromptSegmentsDoNotCreateOrphanContinuationRows()
    {
        OpenCodeTranscriptSemanticRow[] source =
        [
            Row("prompt-empty-a", OpenCodeTranscriptSemanticRowKind.Ordinary, OpenCodeMessageRole.User, Text("Prompt A")),
            Row("prompt-with-work", OpenCodeTranscriptSemanticRowKind.Ordinary, OpenCodeMessageRole.User, Text("Prompt B")),
            Row("working-b", OpenCodeTranscriptSemanticRowKind.Working, OpenCodeMessageRole.Assistant, Text("Visible work")),
            Row("prompt-empty-c", OpenCodeTranscriptSemanticRowKind.Ordinary, OpenCodeMessageRole.User, Text("Prompt C")),
            Row("final-c", OpenCodeTranscriptSemanticRowKind.Final, OpenCodeMessageRole.Assistant, Text("Final C")),
        ];

        var projected = OpenCodeTerminalBoundedTranscriptProjector.Project(source);

        Assert.Equal(
            ["prompt-empty-a", "prompt-with-work", "working-b", "Continued with follow-up", "prompt-empty-c", "final-c"],
            projected.Select(DisplayIdentity));
        Assert.Single(projected, static row => OpenCodeTerminalBoundedTranscriptProjector.IsContinuationMessage(row.Message));
    }

    [Fact]
    public void ContentlessWorkingDoesNotAuthorizeContinuation()
    {
        var contentless = Row("working-empty", OpenCodeTranscriptSemanticRowKind.Working, OpenCodeMessageRole.Assistant, Text("   "));
        OpenCodeTranscriptSemanticRow[] source =
        [
            Row("prompt-a", OpenCodeTranscriptSemanticRowKind.Ordinary, OpenCodeMessageRole.User, Text("Prompt A")),
            contentless,
            Row("prompt-b", OpenCodeTranscriptSemanticRowKind.Ordinary, OpenCodeMessageRole.User, Text("Prompt B")),
            Row("final-b", OpenCodeTranscriptSemanticRowKind.Final, OpenCodeMessageRole.Assistant, Text("Final B")),
        ];

        var projected = OpenCodeTerminalBoundedTranscriptProjector.Project(source);

        Assert.Equal(source.Select(static row => row.StableId), projected.Select(static row => row.StableId));
        Assert.Same(contentless.Message, projected[1].Message);
        Assert.Equal(OpenCodeTranscriptSemanticRowKind.Working, projected[1].Kind);
        Assert.DoesNotContain(projected, static row => OpenCodeTerminalBoundedTranscriptProjector.IsContinuationMessage(row.Message));
    }

    [Fact]
    public void RealTextAndFilePromptsDivideCompletedIntervals()
    {
        var textPrompt = Row("prompt-text", OpenCodeTranscriptSemanticRowKind.Ordinary, OpenCodeMessageRole.User, Text("Prompt text"));
        var filePrompt = Row(
            "prompt-file",
            OpenCodeTranscriptSemanticRowKind.Ordinary,
            OpenCodeMessageRole.User,
            new OpenCodeFileMessagePart("file:///repo/README.md", "text/markdown", "README.md"));
        var projected = OpenCodeTerminalBoundedTranscriptProjector.Project(
        [
            textPrompt,
            Row("working-a", OpenCodeTranscriptSemanticRowKind.Working, OpenCodeMessageRole.Assistant, Text("Working A")),
            filePrompt,
            Row("working-b", OpenCodeTranscriptSemanticRowKind.Working, OpenCodeMessageRole.Assistant, Text("Working B")),
            Row("final-b", OpenCodeTranscriptSemanticRowKind.Final, OpenCodeMessageRole.Assistant, Text("Final B")),
        ]);

        Assert.True(OpenCodeTerminalBoundedTranscriptProjector.IsRealPrompt(textPrompt));
        Assert.True(OpenCodeTerminalBoundedTranscriptProjector.IsRealPrompt(filePrompt));
        Assert.Equal(
            ["prompt-text", "working-a", "Continued with follow-up", "prompt-file", "working-b", "final-b"],
            projected.Select(DisplayIdentity));
    }

    [Fact]
    public void ReplayAndHostVisibleContextRowsDoNotBecomePromptBoundaries()
    {
        var hostContextText = Text("Host context") with
        {
            Metadata = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["source"] = "host_visible_context",
            },
        };
        var hostContext = Row("host-context", OpenCodeTranscriptSemanticRowKind.Ordinary, OpenCodeMessageRole.User, hostContextText);
        var replay = Row("replay-user", OpenCodeTranscriptSemanticRowKind.Replay, OpenCodeMessageRole.User, Text("Replay"));
        var projected = OpenCodeTerminalBoundedTranscriptProjector.Project(
        [
            Row("prompt-a", OpenCodeTranscriptSemanticRowKind.Ordinary, OpenCodeMessageRole.User, Text("Prompt A")),
            Row("working-a", OpenCodeTranscriptSemanticRowKind.Working, OpenCodeMessageRole.Assistant, Text("Working A")),
            hostContext,
            replay,
            Row("working-b", OpenCodeTranscriptSemanticRowKind.Working, OpenCodeMessageRole.Assistant, Text("Working B")),
            Row("prompt-b", OpenCodeTranscriptSemanticRowKind.Ordinary, OpenCodeMessageRole.User, Text("Prompt B")),
            Row("final-b", OpenCodeTranscriptSemanticRowKind.Final, OpenCodeMessageRole.Assistant, Text("Final B")),
        ]);

        Assert.False(OpenCodeTerminalBoundedTranscriptProjector.IsRealPrompt(hostContext));
        Assert.False(OpenCodeTerminalBoundedTranscriptProjector.IsRealPrompt(replay));
        Assert.Equal(
            ["prompt-a", "working-a", "host-context", "replay-user", "working-b", "Continued with follow-up", "prompt-b", "final-b"],
            projected.Select(DisplayIdentity));
    }

    [Theory]
    [InlineData("stop")]
    [InlineData("cancelled")]
    [InlineData("error")]
    [InlineData("interrupted")]
    public void ExistingFinalOutcomeRemainsTopLevelAndUnchanged(string finishReason)
    {
        var final = Row("final", OpenCodeTranscriptSemanticRowKind.Final, OpenCodeMessageRole.Assistant, Text("Existing outcome"));
        final = final with
        {
            Message = final.Message with
            {
                Metadata = final.Message.Metadata with { FinishReason = finishReason },
            },
        };

        var projected = OpenCodeTerminalBoundedTranscriptProjector.Project(
        [
            Row("prompt", OpenCodeTranscriptSemanticRowKind.Ordinary, OpenCodeMessageRole.User, Text("Prompt")),
            Row("working", OpenCodeTranscriptSemanticRowKind.Working, OpenCodeMessageRole.Assistant, Text("Working")),
            final,
        ]);

        Assert.Same(final.Message, projected[2].Message);
        Assert.Equal(OpenCodeTranscriptSemanticRowKind.Final, projected[2].Kind);
        Assert.Equal(finishReason, projected[2].Message.Metadata.FinishReason);
    }

    [Fact]
    public void ProjectionIsPureDeterministicAndPreservesPhysicalIdentities()
    {
        var working = Row("stable-working", OpenCodeTranscriptSemanticRowKind.Working, OpenCodeMessageRole.Assistant, Tool("call-stable")) with
        {
            SourceMessageId = "source-working",
            OwnerMarkerId = "owner-marker",
        };
        OpenCodeTranscriptSemanticRow[] source =
        [
            Row("prompt", OpenCodeTranscriptSemanticRowKind.Ordinary, OpenCodeMessageRole.User, Text("Prompt")),
            working,
            Row("later-prompt", OpenCodeTranscriptSemanticRowKind.Ordinary, OpenCodeMessageRole.User, Text("Later")),
            Row("final", OpenCodeTranscriptSemanticRowKind.Final, OpenCodeMessageRole.Assistant, Text("Final")),
        ];

        var first = OpenCodeTerminalBoundedTranscriptProjector.Project(source);
        var second = OpenCodeTerminalBoundedTranscriptProjector.Project(source);

        Assert.Equal(first.Select(ProjectionIdentity), second.Select(ProjectionIdentity));
        Assert.Equal(OpenCodeTranscriptSemanticRowKind.Working, source[1].Kind);
        Assert.Same(working.Message, first[1].Message);
        Assert.Equal(working.StableId, first[1].StableId);
        Assert.Equal(working.SourceMessageId, first[1].SourceMessageId);
        Assert.Equal(working.OwnerMarkerId, first[1].OwnerMarkerId);
        var tool = Assert.IsType<OpenCodeToolMessagePart>(Assert.Single(first[1].Message.Parts));
        Assert.Equal("call-stable", tool.CallId);
        Assert.Equal(first[2].StableId, second[2].StableId);
        Assert.NotEqual(source.Select(static row => row.StableId), first.Select(static row => row.StableId));
    }

    private static OpenCodeTranscriptSemanticRow Row(
        string id,
        OpenCodeTranscriptSemanticRowKind kind,
        OpenCodeMessageRole role,
        params OpenCodeMessagePart[] parts) =>
        new(
            id,
            kind,
            new OpenCodeMessage(
                id,
                role,
                DateTimeOffset.UnixEpoch,
                parts,
                new OpenCodeMessageMetadata(null, null),
                Array.Empty<OpenCodeDiagnosticItem>(),
                OpenCodeMessageActionAvailability.Copy));

    private static OpenCodeTextMessagePart Text(string text) => new(text);

    private static OpenCodeToolMessagePart Tool(string callId) =>
        new(callId, "read", OpenCodeToolStatus.Completed, "Read", "output", null);

    private static string DisplayIdentity(OpenCodeTranscriptSemanticRow row) =>
        OpenCodeTerminalBoundedTranscriptProjector.IsContinuationMessage(row.Message)
            ? OpenCodeTerminalBoundedTranscriptProjector.ContinuationText
            : row.StableId;

    private static string ProjectionIdentity(OpenCodeTranscriptSemanticRow row) =>
        $"{row.StableId}|{row.Kind}|{row.Message.Id}|{DisplayIdentity(row)}";
}
