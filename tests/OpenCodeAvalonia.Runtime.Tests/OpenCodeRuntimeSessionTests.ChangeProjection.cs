using System.Collections;
using System.Reflection;
using OpenCodeAvalonia.Core;
using OpenCodeAvalonia.Runtime;

namespace OpenCodeAvalonia.Runtime.Tests;

public sealed partial class OpenCodeRuntimeSessionTests
{
    [Fact]
    public async Task ProjectionCommitDoesNotReadUnchangedPublishedBodies()
    {
        await using var session = CreateProjectionSession();
        var message = ProjectionMessage();
        var messages = new ProjectionReadCounter<OpenCodeMessage>([message]);
        var rows = new ProjectionReadCounter<OpenCodeTranscriptSemanticRow>([ProjectionRow(message)]);
        var parts = new ProjectionReadCounter<OpenCodeMessagePart>(message.Parts);
        var sourceIds = new ProjectionReadCounter<string>([message.Id]);
        SetNonPublicProperty(session, nameof(session.Messages), messages);
        SetNonPublicProperty(session, nameof(session.TranscriptBaseline), new OpenCodeTranscriptBaseline([]) { CurrentRows = rows });
        SetNonPublicProperty(session, nameof(session.SelectedCompactionRegion),
            new OpenCodeCompactionRegionBody(ProjectionDescriptor(), OpenCodeCompactionRegionBodyStatus.Complete, messages)
            {
                Rows = rows,
                PrecedingSummaryRow = ProjectionRow(message with { Parts = parts }),
            });
        SetNonPublicProperty(session, nameof(session.Capabilities), session.Capabilities with
        {
            RuntimeActions = [new(OpenCodeRuntimeActionKind.Undo, "Undo") { SupportedSourceMessageIds = sourceIds }],
        });

        Assert.Equal(OpenCodeSessionChangeKind.Capabilities, CommitProjectionMutation(session, () =>
        {
            SetNonPublicProperty(session, nameof(session.Capabilities), session.Capabilities with { SupportsMarkdown = true });
            return true;
        }));
        Assert.Equal(0, messages.Reads);
        Assert.Equal(0, rows.Reads);
        Assert.Equal(0, parts.Reads);
        Assert.Equal(0, sourceIds.Reads);
    }

    [Theory]
    [InlineData("messages")]
    [InlineData("current")]
    [InlineData("selected-messages")]
    [InlineData("selected-rows")]
    [InlineData("predecessor")]
    public async Task ProjectionCommitComparesEquivalentAndNestedReplacementsInEveryBodyLane(string lane)
    {
        await using var session = CreateProjectionSession();
        var original = ProjectionMessage();
        SetBody(original);
        Assert.Equal(OpenCodeSessionChangeKind.None, CommitProjectionMutation(session, () =>
        {
            SetBody(ProjectionMessage()); // Fresh nested lists/dictionaries, same values.
            return true;
        }));

        OpenCodeMessage WithPart(int index, OpenCodeMessagePart replacement)
        {
            var parts = original.Parts.ToArray();
            parts[index] = replacement;
            return original with { Parts = parts };
        }
        var text = (OpenCodeTextMessagePart)original.Parts[0];
        var tool = (OpenCodeToolMessagePart)original.Parts[1];
        var retry = (OpenCodeRetryMessagePart)original.Parts[2];
        OpenCodeMessage[] replacements =
        [
            WithPart(0, text with { Text = "changed" }),
            WithPart(0, text with { Metadata = new Dictionary<string, string> { ["source"] = "changed" } }),
            WithPart(1, tool with { Details = new Dictionary<string, string> { ["output"] = "changed" } }),
            WithPart(1, tool with { DisplayDescriptor = tool.DisplayDescriptor! with { Details = [new("detail", "changed")] } }),
            WithPart(1, tool with { DisplayDescriptor = tool.DisplayDescriptor! with
            {
                PatchProgress = tool.DisplayDescriptor.PatchProgress! with { Files = [new("other.cs", "edit", 2, 1)] },
            } }),
            WithPart(1, tool with { PresentationFacts = tool.PresentationFacts! with { Command = "changed" } }),
            WithPart(2, retry with { Attempt = 2 }),
            original with { Metadata = original.Metadata with { Agent = "changed" } },
            original with { Diagnostics = [new("tokens", "2")] },
            original with { AvailableActions = OpenCodeMessageActionAvailability.None },
        ];
        foreach (var replacement in replacements)
        {
            SetBody(original);
            Assert.Equal(OpenCodeSessionChangeKind.Transcript, CommitProjectionMutation(session, () =>
            {
                SetBody(replacement);
                return true;
            }));
        }

        void SetBody(OpenCodeMessage value)
        {
            var row = ProjectionRow(value);
            switch (lane)
            {
                case "messages":
                    SetNonPublicProperty(session, nameof(session.Messages), new[] { value });
                    break;
                case "current":
                    SetNonPublicProperty(session, nameof(session.TranscriptBaseline), new OpenCodeTranscriptBaseline([]) { CurrentRows = [row] });
                    break;
                default:
                    SetNonPublicProperty(session, nameof(session.SelectedCompactionRegion),
                        new OpenCodeCompactionRegionBody(ProjectionDescriptor(), OpenCodeCompactionRegionBodyStatus.Complete,
                            lane == "selected-messages" ? [value] : [])
                        {
                            Rows = lane == "selected-rows" ? [row] : [],
                            PrecedingSummaryRow = lane == "predecessor" ? row : null,
                        });
                    break;
            }
        }
    }

    [Fact]
    public async Task ProjectionCommitPreservesDescriptorRowRetirementAndIdentityFacts()
    {
        await using var session = CreateProjectionSession();
        var descriptor = ProjectionDescriptor();
        var row = ProjectionRow(ProjectionMessage());
        var baseline = new OpenCodeTranscriptBaseline([descriptor]) { CurrentRows = [row] };
        SetNonPublicProperty(session, nameof(session.TranscriptBaseline), baseline);
        OpenCodeCompactionRegionDescriptor[] descriptors =
        [
            descriptor with { StartMessageId = "other" }, descriptor with { StartCreatedAt = DateTimeOffset.UnixEpoch.AddDays(1) },
            descriptor with { MarkerId = "other" }, descriptor with { MarkerCreatedAt = DateTimeOffset.UnixEpoch.AddDays(2) },
            descriptor with { PhysicalMessageCount = 2 }, descriptor with { SemanticMessageCount = 2 },
            descriptor with { SummaryMessageId = "other" }, descriptor with { SummaryPreview = "other" },
            descriptor with { PrecedingSummaryMessageId = "other" },
        ];
        foreach (var replacement in descriptors)
        {
            SetNonPublicProperty(session, nameof(session.TranscriptBaseline), baseline);
            Assert.Equal(OpenCodeSessionChangeKind.Transcript, CommitProjectionMutation(session, () =>
            {
                SetNonPublicProperty(session, nameof(session.TranscriptBaseline), baseline with { Regions = [replacement] });
                return true;
            }));
        }
        foreach (var replacement in new[]
        {
            row with { StableId = "other" }, row with { Kind = OpenCodeTranscriptSemanticRowKind.Final },
            row with { OwnerMarkerId = "other" }, row with { SourceMessageId = "other" },
        })
        {
            SetNonPublicProperty(session, nameof(session.TranscriptBaseline), baseline);
            Assert.Equal(OpenCodeSessionChangeKind.Transcript, CommitProjectionMutation(session, () =>
            {
                SetNonPublicProperty(session, nameof(session.TranscriptBaseline), baseline with { CurrentRows = [replacement] });
                return true;
            }));
        }
        var selected = new OpenCodeCompactionRegionBody(descriptor, OpenCodeCompactionRegionBodyStatus.Complete, []);
        foreach (var replacement in new[]
        {
            selected with { Descriptor = descriptor with { PrecedingSummaryMessageId = "other" } },
            selected with { Status = OpenCodeCompactionRegionBodyStatus.Loading },
            selected with { Error = "error" },
        })
        {
            SetNonPublicProperty(session, nameof(session.SelectedCompactionRegion), selected);
            Assert.Equal(OpenCodeSessionChangeKind.Transcript, CommitProjectionMutation(session, () =>
            {
                SetNonPublicProperty(session, nameof(session.SelectedCompactionRegion), replacement);
                return true;
            }));
        }
        Assert.Equal(OpenCodeSessionChangeKind.Transcript, CommitProjectionMutation(session, () =>
        {
            GetPrivateField<Dictionary<string, long>>(session, "_removedLiveMessageRevisions")!.Add("retired", 1);
            InvokeProjectionProducer(session, "PublishPhysicalRetirementSnapshot");
            return true;
        }));
        Assert.Equal(OpenCodeSessionChangeKind.None, CommitProjectionMutation(session, () =>
        {
            InvokeProjectionProducer(session, "PublishPhysicalRetirementSnapshot");
            return true;
        }));
        var all = OpenCodeSessionChangeKind.State | OpenCodeSessionChangeKind.Transcript
            | OpenCodeSessionChangeKind.Approval | OpenCodeSessionChangeKind.Question | OpenCodeSessionChangeKind.ToolActivity
            | OpenCodeSessionChangeKind.Children | OpenCodeSessionChangeKind.Capabilities | OpenCodeSessionChangeKind.TaskProgress
            | OpenCodeSessionChangeKind.Error | OpenCodeSessionChangeKind.Title;
        Assert.Equal(all, CommitProjectionMutation(session, () =>
        {
            SetNonPublicProperty(session, nameof(session.SessionId), "replacement");
            return true;
        }));
    }

    [Fact]
    public async Task ProjectionCommitRuntimeActionReplacementUsesValuesNotArrayIdentity()
    {
        await using var session = CreateProjectionSession();
        var original = new OpenCodeRuntimeActionOption(OpenCodeRuntimeActionKind.Undo, "Undo")
        {
            SupportedSourceMessageIds = ["first", "second"],
        };
        SetNonPublicProperty(session, nameof(session.Capabilities), session.Capabilities with { RuntimeActions = [original] });
        Assert.Equal(OpenCodeSessionChangeKind.None, CommitProjectionMutation(session, () =>
        {
            SetNonPublicProperty(session, nameof(session.Capabilities), session.Capabilities with
            {
                RuntimeActions = [original with { SupportedSourceMessageIds = original.SupportedSourceMessageIds.ToArray() }],
            });
            return true;
        }));
        Assert.Equal(OpenCodeSessionChangeKind.Capabilities, CommitProjectionMutation(session, () =>
        {
            SetNonPublicProperty(session, nameof(session.Capabilities), session.Capabilities with
            {
                RuntimeActions = [original with { SupportedSourceMessageIds = ["second", "first"] }],
            });
            return true;
        }));
    }

    [Fact]
    public async Task ProjectionCommitLiveReplacementPublishesNestedMetadataAndLeavesPriorBodyUnchanged()
    {
        using var server = new FakeOpenCodeServer();
        server.SetMessages(server.SessionId,
            [server.CreateAssistantMessage("message", "before", "user", "stop", DateTimeOffset.UnixEpoch)]);
        await using var session = await server.CreateSessionAsync();
        var prior = Assert.Single(session.Messages);
        var priorText = Assert.IsType<OpenCodeTextMessagePart>(Assert.Single(prior.Parts));
        var partId = GetPrivateField<Dictionary<string, List<string>>>(session, "_livePartIdsByMessageId")![prior.Id][0];
        var observed = new System.Collections.Concurrent.ConcurrentQueue<OpenCodeSessionChangeKind>();
        var replaced = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var sentinel = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        session.Changed += (_, args) =>
        {
            observed.Enqueue(args.Kind);
            if (args.HasChange(OpenCodeSessionChangeKind.Transcript)
                && session.Messages[0].Parts[0] is OpenCodeTextMessagePart { Text: "after" } text
                && text.Metadata.GetValueOrDefault("label") == "replacement")
                replaced.TrySetResult();
            if (args.HasChange(OpenCodeSessionChangeKind.Title) && session.Title == "projection sentinel")
                sentinel.TrySetResult();
        };
        void SendPart() => server.PushEventWithoutTranscriptProjection("message.part.updated", new
        {
            sessionID = session.SessionId,
            part = new
            {
                id = partId, messageID = prior.Id, sessionID = session.SessionId, type = "text", text = "after",
                metadata = new { label = "replacement" },
            },
        });
        SendPart();
        await replaced.Task.WaitAsync(TimeSpan.FromSeconds(3));
        Assert.Equal("before", priorText.Text);
        Assert.False(priorText.Metadata.ContainsKey("label"));
        Assert.NotSame(prior, session.Messages[0]);
        Assert.Contains(observed, kind => kind.HasFlag(OpenCodeSessionChangeKind.Transcript));
        observed.Clear();
        SendPart(); // Equivalent, freshly parsed nested graph must not publish Transcript.
        server.SetSessionTitle("projection sentinel");
        server.PushCurrentSessionInfoEvent();
        await sentinel.Task.WaitAsync(TimeSpan.FromSeconds(3));
        Assert.DoesNotContain(observed, kind => kind.HasFlag(OpenCodeSessionChangeKind.Transcript));
    }

    [Fact]
    public async Task ProjectionCommitStillSnapshotsMutableLanesAndIgnoresObservationTimestamps()
    {
        await using var session = CreateProjectionSession();
        var metadata = new Dictionary<string, string> { ["source"] = "before" };
        var options = new List<OpenCodeQuestionOption> { new("yes", "before") };
        var variants = new List<string> { "before" };
        var key = new OpenCodeSessionBoundTaskKey("parent", "message", "call");
        var summaries = new Dictionary<OpenCodeSessionBoundTaskKey, OpenCodeTaskActivitySummary>
        {
            [key] = new("bash", OpenCodeToolStatus.Running, "title", DateTimeOffset.UnixEpoch),
        };
        SetNonPublicProperty(session, nameof(session.PendingApproval), new OpenCodeApprovalRequest("a", "s", "edit", ["*"], null, null, metadata));
        SetNonPublicProperty(session, nameof(session.PendingQuestion), new OpenCodeQuestionRequest("q", "s", [new("header", "question", options, false, false)], null, null));
        SetNonPublicProperty(session, nameof(session.Capabilities), session.Capabilities with { AvailableVariants = variants });
        SetNonPublicProperty(session, nameof(session.ChildTaskActivitySummaries), summaries);
        SetNonPublicProperty(session, nameof(session.Title), " title ");
        Assert.Equal(OpenCodeSessionChangeKind.None, CommitProjectionMutation(session, () =>
        {
            summaries[key] = summaries[key] with { Timestamp = DateTimeOffset.UnixEpoch.AddDays(1) };
            SetNonPublicProperty(session, nameof(session.Title), "title");
            return true;
        }));
        Assert.Equal(OpenCodeSessionChangeKind.State | OpenCodeSessionChangeKind.Approval
            | OpenCodeSessionChangeKind.Question | OpenCodeSessionChangeKind.Capabilities | OpenCodeSessionChangeKind.ToolActivity,
            CommitProjectionMutation(session, () =>
            {
                metadata["source"] = "after";
                options[0] = options[0] with { Description = "after" };
                variants[0] = "after";
                summaries[key] = summaries[key] with { Title = "after" };
                return true;
            }));
        // Tool activity timestamps, unlike child observation timestamps, are visible facts.
        var activity = new OpenCodeToolActivity("call", "bash", OpenCodeToolStatus.Running, null, null, DateTimeOffset.UnixEpoch);
        SetNonPublicProperty(session, nameof(session.ToolActivities), new[] { activity });
        Assert.Equal(OpenCodeSessionChangeKind.ToolActivity, CommitProjectionMutation(session, () =>
        {
            SetNonPublicProperty(session, nameof(session.ToolActivities), new[] { activity with { Timestamp = activity.Timestamp.AddSeconds(1) } });
            return true;
        }));
    }

    [Fact]
    public async Task ProjectionCommitDetectsInPlacePartIdentityMutationUsedByChildVisibility()
    {
        await using var session = CreateProjectionSession();
        SetNonPublicProperty(session, nameof(session.SessionId), "parent");
        var message = ProjectionMessage() with
        {
            Parts = [new OpenCodeToolMessagePart("call", "task", OpenCodeToolStatus.Running, null, null, null)
            {
                PresentationFacts = new OpenCodeToolPresentationFacts { TaskChildSessionId = "child", TaskParentSessionId = "parent" },
            }, new OpenCodeTextMessagePart("boundary")],
        };
        SetPrivateField(session, "_liveMessages", new[] { message });
        SetPrivateField(session, "_revertMessageId", message.Id);
        SetPrivateField(session, "_revertPartId", "boundary");
        var partIds = GetPrivateField<Dictionary<string, List<string>>>(session, "_livePartIdsByMessageId")!;
        partIds[message.Id] = ["boundary", "task"];
        Assert.Empty(session.ChildTaskLifecycles);
        // This is the real mutable nested backing map used by GetLivePartIds and
        // lifecycle transitions; neither the dictionary nor its list is replaced.
        Assert.Equal(OpenCodeSessionChangeKind.Children, CommitProjectionMutation(session, () =>
        {
            partIds[message.Id][0] = "task";
            partIds[message.Id][1] = "boundary";
            return true;
        }));
        Assert.Single(session.ChildTaskLifecycles);
        Assert.Equal(OpenCodeSessionChangeKind.None, CommitProjectionMutation(session, () =>
        {
            SetPrivateField(session, "_liveMessages", new[] { message with { CreatedAt = message.CreatedAt.AddSeconds(1) } });
            return true; // Child lifecycle observation timestamp is intentionally excluded.
        }));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CapabilitiesOnlyCommitAllocationDoesNotGrowWithUntouchedTranscript(bool hasChildReference)
    {
        using var smallServer = new FakeOpenCodeServer();
        using var largeServer = new FakeOpenCodeServer();
        Seed(smallServer, 4, hasChildReference);
        Seed(largeServer, 40, hasChildReference);
        await using var small = await smallServer.CreateSessionAsync();
        await using var large = await largeServer.CreateSessionAsync();
        Assert.Equal(4, small.Messages.Count);
        Assert.Equal(40, large.Messages.Count);
        Assert.Equal(hasChildReference ? 1 : 0, small.Capabilities.ChildSessions.Count);
        Assert.Equal(hasChildReference ? 1 : 0, large.Capabilities.ChildSessions.Count);

        long Measure(OpenCodeRuntimeSession session)
        {
            var first = session.Capabilities;
            var second = first with { SupportsMarkdown = !first.SupportsMarkdown };
            var useSecond = false;
            Func<bool> mutate = () =>
            {
                useSecond = !useSecond;
                SetNonPublicProperty(session, nameof(session.Capabilities), useSecond ? second : first);
                return true;
            };
            // Exercise the same lock/commit mechanism used by route and event producers,
            // not a benchmark of the projection helper in isolation.
            for (var index = 0; index < 16; index++)
                Assert.Equal(OpenCodeSessionChangeKind.Capabilities, CommitProjectionMutation(session, mutate));
            var before = GC.GetAllocatedBytesForCurrentThread();
            for (var index = 0; index < 16; index++)
                Assert.Equal(OpenCodeSessionChangeKind.Capabilities, CommitProjectionMutation(session, mutate));
            return GC.GetAllocatedBytesForCurrentThread() - before;
        }

        _ = Measure(small);
        _ = Measure(large);
        var smallBytes = Measure(small);
        var largeBytes = Measure(large);
        Assert.True(largeBytes <= smallBytes,
            $"Untouched transcript allocation grew: small={smallBytes}, large={largeBytes} bytes for identical commits.");

        static void Seed(FakeOpenCodeServer server, int count, bool hasChildReference)
        {
            server.SetMessages(server.SessionId,
                Enumerable.Range(0, count).Select(index => server.CreateUserMessage(
                    $"msg-{index:D4}", new string('x', 1024), DateTimeOffset.UnixEpoch.AddSeconds(index + 1))).ToArray());
            if (hasChildReference)
                server.SetChildrenPayload(new[] { new { id = "child", parentSessionId = server.SessionId, title = "Child" } });
        }
    }

    private static readonly MethodInfo ProjectionMutationMethod = typeof(OpenCodeRuntimeSession)
        .GetMethod("MutatePublicStateUnderLock", BindingFlags.Instance | BindingFlags.NonPublic)!
        .MakeGenericMethod(typeof(bool));

    private static OpenCodeRuntimeSession CreateProjectionSession() => new(
        new OpenCodeRuntimeConfiguration { WorkspacePath = Path.GetTempPath() });

    private static void InvokeProjectionProducer(OpenCodeRuntimeSession session, string method) =>
        typeof(OpenCodeRuntimeSession).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(session, null);

    private static OpenCodeCompactionRegionDescriptor ProjectionDescriptor() =>
        new("start", DateTimeOffset.UnixEpoch, "marker", DateTimeOffset.UnixEpoch.AddSeconds(1), 1, 1, "summary", "preview")
        { PrecedingSummaryMessageId = "preceding" };

    private static OpenCodeTranscriptSemanticRow ProjectionRow(OpenCodeMessage message) =>
        new("row", OpenCodeTranscriptSemanticRowKind.Ordinary, message) { OwnerMarkerId = "marker", SourceMessageId = "source" };

    private static OpenCodeMessage ProjectionMessage() => new("message", OpenCodeMessageRole.Assistant, DateTimeOffset.UnixEpoch,
        [
            new OpenCodeTextMessagePart("body", OpenCodeTextFormat.Markdown) { Metadata = new Dictionary<string, string> { ["source"] = "fixture" } },
            new OpenCodeToolMessagePart("call", "bash", OpenCodeToolStatus.Completed, "title", "summary", null)
            {
                Details = new Dictionary<string, string> { ["output"] = "done" },
                DisplayDescriptor = new("header", "title", "done")
                {
                    Details = [new("detail", "value")],
                    PatchProgress = new("phase", "summary") { Files = [new("a.cs", "edit", 2, 1)] },
                },
                PresentationFacts = new() { Command = "build" },
            },
            new OpenCodeRetryMessagePart("retry", 1, 3, new("retryable", "reason", false), null, null, OpenCodeRetryDisposition.Completed),
        ],
        new OpenCodeMessageMetadata(new("provider", "model", "variant"), "agent"),
        [new("tokens", "1")], OpenCodeMessageActionAvailability.Copy);

    private sealed class ProjectionReadCounter<T>(IReadOnlyList<T> values) : IReadOnlyList<T>
    {
        public int Reads { get; private set; }
        public int Count { get { Reads++; return values.Count; } }
        public T this[int index] { get { Reads++; return values[index]; } }
        public IEnumerator<T> GetEnumerator() { Reads++; return values.GetEnumerator(); }
        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }

    private static OpenCodeSessionChangeKind CommitProjectionMutation(OpenCodeRuntimeSession session, Func<bool> mutation)
    {
        var stateLock = GetPrivateField<SemaphoreSlim>(session, "_stateLock")!;
        stateLock.Wait();
        try
        {
            var result = ProjectionMutationMethod.Invoke(session, [mutation])!;
            return (OpenCodeSessionChangeKind)result.GetType().GetProperty("ChangeKind")!.GetValue(result)!;
        }
        finally
        {
            stateLock.Release();
        }
    }
}
