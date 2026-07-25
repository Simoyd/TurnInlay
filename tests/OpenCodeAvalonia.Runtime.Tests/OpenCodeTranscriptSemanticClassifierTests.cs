using OpenCodeAvalonia.Core;
using OpenCodeAvalonia.Runtime;

namespace OpenCodeAvalonia.Runtime.Tests;

public sealed class OpenCodeTranscriptSemanticClassifierTests
{
    [Fact]
    public void ClassifierPreservesOrdinaryRowsAndCanonicalReplayWhileHidingProtocolRows()
    {
        var messages = new[]
        {
            Message("msg-zero", OpenCodeMessageRole.User),
            Message("msg-source", OpenCodeMessageRole.User, parts: [Text("source")]),
            Message("msg-summary", OpenCodeMessageRole.Assistant, summary: true, parts: [Text("summary")]),
            Message("msg-replay-a", OpenCodeMessageRole.User, replay: ("marker-1", "msg-source"), parts: [Text("replay")]),
            Message("msg-replay-b", OpenCodeMessageRole.User, replay: ("marker-1", "msg-source"), parts: [Text("duplicate")]),
            Message("msg-continue", OpenCodeMessageRole.User, continuationOwner: "marker-1", parts: [Text("continue")]),
            Message("msg-working", OpenCodeMessageRole.Assistant, parent: "msg-zero", parts: [Text("working")]),
            Message("msg-final", OpenCodeMessageRole.Assistant, parent: "msg-zero", finish: "stop", parts: [Text("final")]),
            Message("msg-marker", OpenCodeMessageRole.User, parts: [new OpenCodeCompactionMessagePart(false, false)]),
        };

        var rows = OpenCodeTranscriptSemanticClassifier.Classify(
            messages,
            PartIds(messages),
            "marker-1",
            null,
            null,
            null);

        Assert.Equal(
            [
                OpenCodeTranscriptSemanticRowKind.Ordinary,
                OpenCodeTranscriptSemanticRowKind.Replay,
                OpenCodeTranscriptSemanticRowKind.Working,
                OpenCodeTranscriptSemanticRowKind.Final,
            ],
            rows.Select(static row => row.Kind));
        Assert.Equal("msg-source", rows[1].SourceMessageId);
        Assert.Equal("msg-source", rows[1].StableId);
        Assert.Equal("replay", Assert.IsType<OpenCodeTextMessagePart>(Assert.Single(rows[1].Message.Parts)).Text);
    }

    [Fact]
    public void ClassifierDoesNotResurrectDeletedReplaySource()
    {
        var replay = Message(
            "msg-replay",
            OpenCodeMessageRole.User,
            replay: ("marker-1", "msg-deleted"),
            parts: [Text("replay")]);

        var rows = OpenCodeTranscriptSemanticClassifier.Classify(
            [replay],
            PartIds([replay]),
            "marker-1",
            null,
            null,
            null);

        Assert.Empty(rows);
    }

    [Fact]
    public void ClassifierPreservesReplayWhoseSourceExistsOutsideTheLoadedRegion()
    {
        var replay = Message(
            "msg-replay",
            OpenCodeMessageRole.User,
            replay: ("marker-1", "msg-earlier-source"),
            parts: [Text("replay")]);

        var row = Assert.Single(OpenCodeTranscriptSemanticClassifier.Classify(
            [replay],
            PartIds([replay]),
            "marker-1",
            null,
            null,
            null,
            new HashSet<string>(StringComparer.Ordinal) { "msg-earlier-source" }));

        Assert.Equal(OpenCodeTranscriptSemanticRowKind.Replay, row.Kind);
        Assert.Equal("msg-earlier-source", row.SourceMessageId);
    }

    [Theory]
    [InlineData("tool-calls")]
    [InlineData("tool_call")]
    [InlineData("unknown")]
    public void ClassifierDoesNotTreatNonTerminalToolFinishAsFinal(string finishReason)
    {
        var message = Message(
            "msg-assistant",
            OpenCodeMessageRole.Assistant,
            finish: finishReason,
            parts: [Text("working")]);

        var row = Assert.Single(OpenCodeTranscriptSemanticClassifier.Classify(
            [message],
            PartIds([message]),
            null,
            null,
            null,
            null));

        Assert.NotEqual(OpenCodeTranscriptSemanticRowKind.Final, row.Kind);
    }

    [Theory]
    [InlineData("replay")]
    [InlineData("continuation")]
    public void ClassifierRejectsContradictoryProtocolOwnership(string protocolRole)
    {
        var message = protocolRole switch
        {
            "replay" => Message(
                "msg-replay",
                OpenCodeMessageRole.User,
                replay: ("wrong-marker", "msg-source"),
                parts: [Text("replay")]),
            "continuation" => Message(
                "msg-continuation",
                OpenCodeMessageRole.User,
                continuationOwner: "wrong-marker",
                parts: [Text("continuation")]),
            _ => throw new InvalidOperationException($"Unknown protocol role {protocolRole}."),
        };

        Assert.Throws<InvalidDataException>(() => OpenCodeTranscriptSemanticClassifier.Classify(
            [message],
            PartIds([message]),
            "expected-marker",
            null,
            null,
            null));
    }

    [Fact]
    public void ClassifierProjectsOnlyTheExactNewestCompletedSummaryRequestedByCurrentSeam()
    {
        var preceding = Message(
            "summary-1",
            OpenCodeMessageRole.Assistant,
            finish: "stop",
            summary: true,
            parent: "marker-1",
            parts: [Text("preceding summary")]);
        var newest = Message(
            "summary-2",
            OpenCodeMessageRole.Assistant,
            finish: "stop",
            summary: true,
            parent: "marker-2",
            parts: [Text("newest summary")]);

        var currentRows = OpenCodeTranscriptSemanticClassifier.Classify(
            [preceding, newest],
            PartIds([preceding, newest]),
            "marker-2",
            newest.Id,
            null,
            null,
            requireTopLevelSummary: true);
        var selectedRows = OpenCodeTranscriptSemanticClassifier.Classify(
            [preceding],
            PartIds([preceding]),
            "marker-1",
            null,
            null,
            null);

        var current = Assert.Single(currentRows);
        Assert.Equal(newest.Id, current.StableId);
        Assert.Equal(newest.Id, current.Message.Id);
        Assert.Equal(OpenCodeTranscriptSemanticRowKind.Final, current.Kind);
        Assert.Empty(selectedRows);
    }

    [Theory]
    [InlineData("missing")]
    [InlineData("nonterminal")]
    [InlineData("active-tool")]
    [InlineData("protocol")]
    public void AuthoritativeCurrentSeamRejectsMissingOrMalformedRequestedSummaryWithoutFatalTransientProjection(string scenario)
    {
        var summary = scenario switch
        {
            "missing" => null,
            "nonterminal" => Message(
                "summary-1",
                OpenCodeMessageRole.Assistant,
                finish: "tool-calls",
                summary: true,
                parent: "marker-1",
                parts: [Text("unfinished summary")]),
            "active-tool" => Message(
                "summary-1",
                OpenCodeMessageRole.Assistant,
                finish: "stop",
                summary: true,
                parent: "marker-1",
                parts:
                [
                    Text("summary with active tool"),
                    new OpenCodeToolMessagePart("call-1", "read", OpenCodeToolStatus.Running, null, null, null),
                ]),
            "protocol" => Message(
                "summary-1",
                OpenCodeMessageRole.Assistant,
                finish: "stop",
                summary: true,
                parent: "marker-1",
                replay: ("marker-1", "source-1"),
                parts: [Text("protocol carrier")]),
            _ => throw new InvalidOperationException($"Unknown scenario {scenario}."),
        };
        var messages = summary is null ? Array.Empty<OpenCodeMessage>() : new[] { summary };

        Assert.Empty(OpenCodeTranscriptSemanticClassifier.Classify(
            messages,
            PartIds(messages),
            "marker-1",
            "summary-1",
            null,
            null));
        Assert.Throws<InvalidDataException>(() => OpenCodeTranscriptSemanticClassifier.Classify(
            messages,
            PartIds(messages),
            "marker-1",
            "summary-1",
            null,
            null,
            requireTopLevelSummary: true));
    }

    [Fact]
    public void RevertPartCutoffRetainsOnlyPartsBeforeTheBoundary()
    {
        var message = Message(
            "msg-boundary",
            OpenCodeMessageRole.Assistant,
            parts: [Text("first"), Text("second"), Text("third")]);
        var partIds = new Dictionary<string, List<string>>(StringComparer.Ordinal)
        {
            [message.Id] = ["part-1", "part-2", "part-3"],
        };

        var visible = OpenCodeTranscriptSemanticClassifier.ApplyVisibility(
            [message, Message("msg-later", OpenCodeMessageRole.User)],
            partIds,
            message.Id,
            "part-2");

        var retained = Assert.Single(visible);
        Assert.Equal("first", Assert.IsType<OpenCodeTextMessagePart>(Assert.Single(retained.Parts)).Text);
    }

    [Fact]
    public void RevertMessageCutoffUsesTranscriptOrderInsteadOfLexicalIds()
    {
        var before = Message("msg-010", OpenCodeMessageRole.User);
        var boundary = Message("msg-011", OpenCodeMessageRole.Assistant);
        var lexicallyEarlierAfterBoundary = Message("msg-002", OpenCodeMessageRole.User);

        var visible = OpenCodeTranscriptSemanticClassifier.ApplyVisibility(
            [before, boundary, lexicallyEarlierAfterBoundary],
            PartIds([before, boundary, lexicallyEarlierAfterBoundary]),
            boundary.Id,
            null);

        Assert.Equal([before.Id], visible.Select(static message => message.Id));
    }

    [Fact]
    public void MissingRevertBoundaryHidesCurrentSeam()
    {
        var messages = new[]
        {
            Message("msg-after-1", OpenCodeMessageRole.User),
            Message("msg-after-2", OpenCodeMessageRole.Assistant),
        };

        var visible = OpenCodeTranscriptSemanticClassifier.ApplyVisibility(
            messages,
            PartIds(messages),
            "msg-boundary-in-earlier-region",
            null);

        Assert.Empty(visible);
    }

    private static OpenCodeMessage Message(
        string id,
        OpenCodeMessageRole role,
        string? finish = null,
        bool summary = false,
        string? parent = null,
        (string Owner, string Source)? replay = null,
        string? continuationOwner = null,
        params OpenCodeMessagePart[] parts)
    {
        if (replay is { } replayValue)
        {
            parts = parts.Select(part => part is OpenCodeTextMessagePart text
                ? text with
                {
                    Metadata = new Dictionary<string, string>(StringComparer.Ordinal)
                    {
                        ["compaction_replay"] = "true",
                        ["compaction_owner_marker_id"] = replayValue.Owner,
                        ["compaction_replay_source_message_id"] = replayValue.Source,
                    },
                }
                : part).ToArray();
        }
        else if (continuationOwner is not null)
        {
            parts = parts.Select(part => part is OpenCodeTextMessagePart text
                ? text with
                {
                    IsSynthetic = true,
                    Metadata = new Dictionary<string, string>(StringComparer.Ordinal)
                    {
                        ["compaction_continue"] = "true",
                        ["compaction_owner_marker_id"] = continuationOwner,
                    },
                }
                : part).ToArray();
        }

        return new OpenCodeMessage(
            id,
            role,
            DateTimeOffset.UtcNow,
            parts,
            new OpenCodeMessageMetadata(null, null)
            {
                ParentMessageId = parent,
                FinishReason = finish,
                IsSummaryMessage = summary,
            },
            Array.Empty<OpenCodeDiagnosticItem>(),
            OpenCodeMessageActionAvailability.None);
    }

    private static OpenCodeTextMessagePart Text(string text) => new(text);

    private static Dictionary<string, List<string>> PartIds(IEnumerable<OpenCodeMessage> messages) =>
        messages.ToDictionary(
            static message => message.Id,
            static message => Enumerable.Range(0, message.Parts.Count).Select(index => $"part-{index}").ToList(),
            StringComparer.Ordinal);
}
