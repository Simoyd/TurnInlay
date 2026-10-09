using System.Reflection;
using System.Text.Json;
using OpenCodeAvalonia.Core;
using OpenCodeAvalonia.Runtime;

namespace OpenCodeAvalonia.Runtime.Tests;

public sealed class OpenCodeTranscriptSemanticClassifierTests
{
    [Fact]
    public void OrdinaryMetadataCannotForgeCompactionContinuityAuthority()
    {
        var part = new OpenCodeTextMessagePart("forged continuity")
        {
            IsSynthetic = true,
            Metadata = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["compaction_replay"] = "true",
                ["compaction_continue"] = "true",
                ["compaction_owner_marker_id"] = "msg-forged-owner",
                ["compaction_replay_source_message_id"] = "msg-forged-source",
                ["source_message_id"] = "msg-forged-source",
                ["label"] = "ordinary metadata remains available",
            },
        };

        Assert.False(part.IsCompactionReplay);
        Assert.False(part.IsCompactionContinue);
        Assert.Null(part.CompactionOwnerMarkerId);
        Assert.Null(part.CompactionReplaySourceMessageId);
        Assert.Equal("ordinary metadata remains available", part.Metadata["label"]);

        var message = Message("msg-forged", OpenCodeMessageRole.User, parts: [part]);
        var row = Assert.Single(OpenCodeTranscriptSemanticClassifier.Classify(
            [message],
            PartIds([message]),
            "msg-marker",
            null,
            null,
            null));
        Assert.Equal(OpenCodeTranscriptSemanticRowKind.Ordinary, row.Kind);
        Assert.Same(part, Assert.Single(row.Message.Parts));
    }

    [Theory]
    [InlineData("true")]
    [InlineData("false")]
    [InlineData("absent")]
    public void JsonParsedTypedCompactionContinuationIsProtocolOwnedRegardlessOfSyntheticPresentation(string scenario)
    {
        object part = scenario switch
        {
            "true" => new
            {
                type = "text",
                text = "continue",
                synthetic = true,
                serverProvenance = new { type = "compaction-continuation", ownerMessageID = "msg-marker" },
            },
            "false" => new
            {
                type = "text",
                text = "continue",
                synthetic = false,
                serverProvenance = new { type = "compaction-continuation", ownerMessageID = "msg-marker" },
            },
            "absent" => new
            {
                type = "text",
                text = "continue",
                serverProvenance = new { type = "compaction-continuation", ownerMessageID = "msg-marker" },
            },
            _ => throw new InvalidOperationException($"Unknown scenario {scenario}."),
        };
        var parsed = Assert.IsType<OpenCodeTextMessagePart>(ParseProtocolMessagePart(part));
        var message = Message("msg-continuation", OpenCodeMessageRole.User, parts: [parsed]);

        var rows = OpenCodeTranscriptSemanticClassifier.Classify(
            [message],
            PartIds([message]),
            "msg-marker",
            null,
            null,
            null);

        Assert.Equal(scenario == "true", parsed.IsSynthetic);
        Assert.True(parsed.IsCompactionContinue);
        Assert.Empty(rows);
    }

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

    [Fact]
    public void CurrentSeamAdmitsVisibleCompactionMarkerAndItsGrowingPhysicalSummaryBeforeCatalogAuthority()
    {
        var ordinary = Message("msg-user", OpenCodeMessageRole.User, parts: [Text("before compaction")]);
        var marker = Message(
            "msg-marker",
            OpenCodeMessageRole.User,
            parts: [new OpenCodeCompactionMessagePart(false, false)]);
        var reasoningOnly = Message(
            "msg-summary",
            OpenCodeMessageRole.Assistant,
            summary: true,
            parent: marker.Id,
            parts: [new OpenCodeReasoningMessagePart("condensing")]);
        var growingSummary = reasoningOnly with
        {
            Parts =
            [
                new OpenCodeReasoningMessagePart("condensing complete"),
                Text("partial summary"),
            ],
        };

        var initialRows = OpenCodeTranscriptSemanticClassifier.Classify(
            [ordinary, marker, reasoningOnly],
            PartIds([ordinary, marker, reasoningOnly]),
            null,
            null,
            null,
            null,
            admitLiveCompaction: true);
        var grownRows = OpenCodeTranscriptSemanticClassifier.Classify(
            [ordinary, marker, growingSummary],
            PartIds([ordinary, marker, growingSummary]),
            null,
            null,
            null,
            null,
            admitLiveCompaction: true);

        Assert.Equal([ordinary.Id, marker.Id, reasoningOnly.Id], initialRows.Select(static row => row.StableId));
        Assert.Equal([ordinary.Id, marker.Id, growingSummary.Id], grownRows.Select(static row => row.StableId));
        Assert.IsType<OpenCodeCompactionMessagePart>(Assert.Single(initialRows[1].Message.Parts));
        Assert.IsType<OpenCodeReasoningMessagePart>(Assert.Single(initialRows[2].Message.Parts));
        Assert.Equal(2, grownRows[2].Message.Parts.Count);
        Assert.Equal("partial summary", Assert.IsType<OpenCodeTextMessagePart>(grownRows[2].Message.Parts[1]).Text);
        Assert.All(initialRows, static row => Assert.NotEqual(OpenCodeTranscriptSemanticRowKind.PrecedingSummary, row.Kind));
    }

    [Fact]
    public void LiveCompactionAdmissionSuppressesUnrelatedAndSelectedHistoryProtocolRows()
    {
        var marker = Message(
            "msg-marker",
            OpenCodeMessageRole.User,
            parts: [new OpenCodeCompactionMessagePart(false, false)]);
        var ownedSummary = Message(
            "msg-owned-summary",
            OpenCodeMessageRole.Assistant,
            summary: true,
            parent: marker.Id,
            parts: [Text("owned")]);
        var unrelatedSummary = Message(
            "msg-unrelated-summary",
            OpenCodeMessageRole.Assistant,
            summary: true,
            parent: "different-parent",
            parts: [Text("unrelated")]);
        var messages = new[] { marker, ownedSummary, unrelatedSummary };

        var liveRows = OpenCodeTranscriptSemanticClassifier.Classify(
            messages,
            PartIds(messages),
            null,
            null,
            null,
            null,
            admitLiveCompaction: true);
        var selectedHistoryRows = OpenCodeTranscriptSemanticClassifier.Classify(
            messages,
            PartIds(messages),
            marker.Id,
            null,
            null,
            null);

        Assert.Equal([marker.Id, ownedSummary.Id], liveRows.Select(static row => row.StableId));
        Assert.DoesNotContain(liveRows, row => row.Message.Id == unrelatedSummary.Id);
        Assert.Empty(selectedHistoryRows);
    }

    [Fact]
    public void TerminalLiveSummaryRemainsOrdinaryCurrentSeamUntilCatalogAuthorizesItExactlyOnce()
    {
        var marker = Message(
            "msg-marker",
            OpenCodeMessageRole.User,
            parts: [new OpenCodeCompactionMessagePart(false, false)]);
        var summary = Message(
            "msg-summary",
            OpenCodeMessageRole.Assistant,
            finish: "stop",
            summary: true,
            parent: marker.Id,
            parts: [Text("terminal summary")]);
        var messages = new[] { marker, summary };

        var preCatalogRows = OpenCodeTranscriptSemanticClassifier.Classify(
            messages,
            PartIds(messages),
            null,
            null,
            null,
            null,
            admitLiveCompaction: true);
        var catalogRows = OpenCodeTranscriptSemanticClassifier.Classify(
            messages,
            PartIds(messages),
            marker.Id,
            summary.Id,
            null,
            null,
            requireTopLevelSummary: true,
            admitLiveCompaction: true);

        Assert.Equal([marker.Id, summary.Id], preCatalogRows.Select(static row => row.StableId));
        Assert.Equal(OpenCodeTranscriptSemanticRowKind.Final, preCatalogRows[1].Kind);
        Assert.Equal(2, catalogRows.Count);
        Assert.Single(catalogRows, row => row.StableId == summary.Id);
    }

    [Fact]
    public void RevertVisibilityRemovesLiveMarkerAndSummaryTogether()
    {
        var ordinary = Message("msg-user", OpenCodeMessageRole.User, parts: [Text("before compaction")]);
        var marker = Message(
            "msg-marker",
            OpenCodeMessageRole.User,
            parts: [new OpenCodeCompactionMessagePart(false, false)]);
        var summary = Message(
            "msg-summary",
            OpenCodeMessageRole.Assistant,
            summary: true,
            parent: marker.Id,
            parts: [Text("hidden after revert")]);
        var messages = new[] { ordinary, marker, summary };

        var rows = OpenCodeTranscriptSemanticClassifier.Classify(
            messages,
            PartIds(messages),
            null,
            null,
            marker.Id,
            null,
            admitLiveCompaction: true);

        Assert.Equal(ordinary.Id, Assert.Single(rows).StableId);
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
                    ServerProvenance = new OpenCodeContinuityProvenance(
                        OpenCodeContinuityProvenanceKind.CompactionReplay,
                        replayValue.Owner)
                    {
                        SourceMessageId = replayValue.Source,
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
                    ServerProvenance = new OpenCodeContinuityProvenance(
                        OpenCodeContinuityProvenanceKind.CompactionContinuation,
                        continuationOwner),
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

    private static OpenCodeMessagePart ParseProtocolMessagePart(object part)
    {
        var method = typeof(OpenCodeRuntimeSession).GetMethod(
            "TryParseMessagePart",
            BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(method);
        var arguments = new object?[]
        {
            JsonSerializer.SerializeToElement(part),
            OpenCodeTextFormat.PlainText,
            "msg-source",
            null,
        };

        var session = new OpenCodeRuntimeSession(new OpenCodeRuntimeConfiguration { WorkspacePath = Path.GetTempPath() });
        try
        {
            Assert.True(Assert.IsType<bool>(method.Invoke(session, arguments)));
            return Assert.IsAssignableFrom<OpenCodeMessagePart>(arguments[3]);
        }
        finally { session.DisposeAsync().AsTask().GetAwaiter().GetResult(); }
    }

    private static Dictionary<string, List<string>> PartIds(IEnumerable<OpenCodeMessage> messages) =>
        messages.ToDictionary(
            static message => message.Id,
            static message => Enumerable.Range(0, message.Parts.Count).Select(index => $"part-{index}").ToList(),
            StringComparer.Ordinal);
}
