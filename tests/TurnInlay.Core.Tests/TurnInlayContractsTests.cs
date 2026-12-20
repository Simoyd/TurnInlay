using TurnInlay.Core;
using System.ComponentModel;
using System.Globalization;
using System.Reflection;
using System.Text.Json;

namespace TurnInlay.Core.Tests;

public sealed class TurnInlayContractsTests
{
    [Fact]
    public void ModelSelectionToStringIncludesVariantOnlyWhenPresent()
    {
        var withoutVariant = new TurnInlayModelSelection("openai", "gpt-5.4-mini-fast");
        var withVariant = new TurnInlayModelSelection("nova", "nova-2-pro-v1", "high");

        Assert.Equal("openai/gpt-5.4-mini-fast", withoutVariant.ToString());
        Assert.Equal("nova/nova-2-pro-v1 (high)", withVariant.ToString());
    }

    [Fact]
    public void ToolPresentationFactsNormalizeAndBoundEveryTypedStringAtConstruction()
    {
        var oversized = new string('x', TurnInlayToolPresentationFacts.MaxStringSourceCodeUnits + 1000) + "unreachable";
        var facts = new TurnInlayToolPresentationFacts
        {
            Description = oversized,
            Command = oversized,
            Pattern = oversized,
            Path = oversized,
            FilePath = oversized,
            Url = oversized,
            Query = oversized,
            SearchProvider = oversized,
            Name = oversized,
            SubagentType = oversized,
            TaskChildSessionId = oversized,
            TaskParentSessionId = oversized,
            TaskMetadataTitle = oversized,
            TaskMetadataDescription = oversized,
            TaskMetadataAgent = oversized,
            TaskMetadataModel = new TurnInlayModelSelection(oversized, oversized, oversized),
        };
        var expected = new string('x', TurnInlayToolPresentationFacts.MaxStringTextElements - 1) + "…";
        var values = new[]
        {
            facts.Description,
            facts.Command,
            facts.Pattern,
            facts.Path,
            facts.FilePath,
            facts.Url,
            facts.Query,
            facts.SearchProvider,
            facts.Name,
            facts.SubagentType,
            facts.TaskChildSessionId,
            facts.TaskParentSessionId,
            facts.TaskMetadataTitle,
            facts.TaskMetadataDescription,
            facts.TaskMetadataAgent,
            facts.TaskMetadataModel?.ProviderId,
            facts.TaskMetadataModel?.ModelId,
            facts.TaskMetadataModel?.Variant,
        };

        Assert.All(values, value =>
        {
            Assert.NotNull(value);
            Assert.True(value!.Length <= TurnInlayToolPresentationFacts.MaxStringSourceCodeUnits + 1);
            Assert.Equal(TurnInlayToolPresentationFacts.MaxStringTextElements, new StringInfo(value).LengthInTextElements);
            Assert.Equal(expected, value);
            Assert.EndsWith("…", value, StringComparison.Ordinal);
            Assert.DoesNotContain("unreachable", value, StringComparison.Ordinal);
        });

        var beyondBudget = new TurnInlayToolPresentationFacts
        {
            Query = new string('\u200D', TurnInlayToolPresentationFacts.MaxStringSourceCodeUnits) + "not-scanned",
            Description = "  visible\r\ntext  ",
        };
        Assert.Null(beyondBudget.Query);
        Assert.Equal("visible text", beyondBudget.Description);
    }

    [Fact]
    public void ComparisonNormalizationProvesCompletenessBeforeDisplayTruncation()
    {
        var afterDisplayPrefix = new string('a', TurnInlayToolPresentationFacts.MaxStringTextElements - 1) + "x-tail";
        var complete = TurnInlayTextNormalization.NormalizeSingleLineForComparison(
            afterDisplayPrefix,
            TurnInlayToolPresentationFacts.MaxStringSourceCodeUnits);
        var overBudget = TurnInlayTextNormalization.NormalizeSingleLineForComparison(
            new string('b', TurnInlayToolPresentationFacts.MaxStringSourceCodeUnits) + "suffix",
            TurnInlayToolPresentationFacts.MaxStringSourceCodeUnits);
        var splitSurrogateBoundary = TurnInlayTextNormalization.NormalizeSingleLineForComparison(
            new string('c', TurnInlayToolPresentationFacts.MaxStringSourceCodeUnits - 1) + "😀suffix",
            TurnInlayToolPresentationFacts.MaxStringSourceCodeUnits);

        Assert.True(complete.SourceComplete);
        Assert.Equal(afterDisplayPrefix, complete.Value);
        Assert.True(new StringInfo(complete.Value!).LengthInTextElements > TurnInlayToolPresentationFacts.MaxStringTextElements);
        Assert.False(overBudget.SourceComplete);
        Assert.Equal(TurnInlayToolPresentationFacts.MaxStringSourceCodeUnits, overBudget.Value?.Length);
        Assert.False(splitSurrogateBoundary.SourceComplete);
        Assert.Equal(TurnInlayToolPresentationFacts.MaxStringSourceCodeUnits - 1, splitSurrogateBoundary.Value?.Length);
        Assert.DoesNotContain('�', splitSurrogateBoundary.Value!);

        var displayed = TurnInlayToolPresentationFacts.NormalizeString(afterDisplayPrefix);
        Assert.Equal(TurnInlayToolPresentationFacts.MaxStringTextElements, new StringInfo(displayed!).LengthInTextElements);
        Assert.EndsWith("…", displayed, StringComparison.Ordinal);
    }

    [Fact]
    public void DefaultSingleLineNormalizationStripsControlsWithoutSeparatingWords()
    {
        var normalized = TurnInlayTextNormalization.NormalizeSingleLine("current\u0001directory");

        Assert.Equal("currentdirectory", normalized);
    }

    [Fact]
    public void MessageDerivedFlagsReflectParts()
    {
        var message = new TurnInlayMessage(
            "msg-1",
            TurnInlayMessageRole.Assistant,
            DateTimeOffset.UtcNow,
            new TurnInlayMessagePart[]
            {
                new TurnInlayTextMessagePart("hello"),
                new TurnInlayReasoningMessagePart("because"),
                new TurnInlayCompactionMessagePart(true, false),
            },
            new TurnInlayMessageMetadata(new TurnInlayModelSelection("openai", "gpt-5.4-mini-fast"), "build"),
            Array.Empty<TurnInlayDiagnosticItem>(),
            TurnInlayMessageActionAvailability.Copy);

        Assert.False(message.HasMarkdownContent);
        Assert.True(message.HasReasoning);
        Assert.True(message.HasCompactionMarker);
    }

    [Fact]
    public void MessageDetectsExplicitMarkdownFormattedText()
    {
        var message = new TurnInlayMessage(
            "msg-markdown",
            TurnInlayMessageRole.Assistant,
            DateTimeOffset.UtcNow,
            new TurnInlayMessagePart[]
            {
                new TurnInlayTextMessagePart("# Heading", TurnInlayTextFormat.Markdown),
            },
            new TurnInlayMessageMetadata(null, null),
            Array.Empty<TurnInlayDiagnosticItem>(),
            TurnInlayMessageActionAvailability.Copy);

        Assert.True(message.HasMarkdownContent);
    }

    [Fact]
    public void MessageMetadataCarriesAssistantCompletionFact()
    {
        var completedAt = DateTimeOffset.UtcNow;
        var metadata = new TurnInlayMessageMetadata(null, "build")
        {
            CompletedAt = completedAt,
        };

        Assert.Equal(completedAt, metadata.CompletedAt);
    }

    [Fact]
    public void ReasoningTimingRoundTripsWithoutChangingPositionalConstruction()
    {
        var startedAt = DateTimeOffset.FromUnixTimeMilliseconds(1_750_000_000_000);
        var completedAt = startedAt.AddMilliseconds(13_700);
        var part = new TurnInlayReasoningMessagePart("because")
        {
            StartedAt = startedAt,
            CompletedAt = completedAt,
        };

        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        var json = JsonSerializer.Serialize<TurnInlayMessagePart>(part, options);
        var restored = Assert.IsType<TurnInlayReasoningMessagePart>(JsonSerializer.Deserialize<TurnInlayMessagePart>(json, options));

        Assert.Equal("because", restored.Text);
        Assert.Equal(startedAt, restored.StartedAt);
        Assert.Equal(completedAt, restored.CompletedAt);
    }

    [Fact]
    public void TimingFreeReasoningJsonRemainsCompatible()
    {
        const string json = """
        { "type": "reasoning", "text": "legacy", "format": 0 }
        """;

        var restored = Assert.IsType<TurnInlayReasoningMessagePart>(JsonSerializer.Deserialize<TurnInlayMessagePart>(json, new JsonSerializerOptions(JsonSerializerDefaults.Web)));

        Assert.Equal("legacy", restored.Text);
        Assert.Null(restored.StartedAt);
        Assert.Null(restored.CompletedAt);
    }

    [Fact]
    public void SessionChangeKindSupportsMultiLaneFlags()
    {
        var kind = TurnInlaySessionChangeKind.Transcript | TurnInlaySessionChangeKind.Approval | TurnInlaySessionChangeKind.State;
        var args = new TurnInlaySessionChangedEventArgs(kind);

        Assert.True(args.HasChange(TurnInlaySessionChangeKind.Transcript));
        Assert.True(args.HasChange(TurnInlaySessionChangeKind.Approval));
        Assert.True(args.HasChange(TurnInlaySessionChangeKind.State));
        Assert.False(args.HasChange(TurnInlaySessionChangeKind.Question));
        Assert.False(args.HasChange(TurnInlaySessionChangeKind.None));
    }

    [Fact]
    public void NavigationCompactionAndRuntimeActionModelsCarryNormalizedReferences()
    {
        var reference = new TurnInlaySessionReference(
            "ses-child",
            "ses-parent",
            "Child session",
            "Investigate failing test",
            "explore",
            new TurnInlayModelSelection("openai", "gpt-5.5"),
            "msg-1",
            "call-1");
        var request = new TurnInlaySessionNavigationRequest(reference, TurnInlaySessionNavigationDirection.Specific, "test");
        var region = new TurnInlayCompactionRegionDescriptor(
            "msg-start",
            DateTimeOffset.UnixEpoch,
            "marker-1",
            DateTimeOffset.UnixEpoch.AddMilliseconds(1),
            3,
            2,
            "msg-summary",
            "summary");
        var action = new TurnInlayRuntimeActionOption(TurnInlayRuntimeActionKind.Share, "Share", RequiresHostPolicy: true)
        {
            DisabledReason = "Host policy has not allowed sharing.",
            ShareUri = new Uri("https://share.example/ses-child"),
            SupportedSourceMessageIds = ["msg-1"],
        };
        var externalOpen = new TurnInlayExternalOpenRequest(TurnInlayExternalOpenKind.Url, "https://example.test", "Example")
        {
            SessionId = "ses-parent",
            MessageId = "msg-1",
            MessagePartId = "part-1",
            ToolCallId = "call-1",
            SourceSurface = "MarkdownLink",
            DisplayContext = "Example docs",
        };

        Assert.Equal("ses-child", request.Target.SessionId);
        Assert.Equal("Child session", reference.DisplayTitle);
        Assert.Equal(3, region.PhysicalMessageCount);
        Assert.True(action.RequiresHostPolicy);
        Assert.True(action.IsDisabled);
        Assert.True(action.SupportsSourceMessage);
        Assert.Equal(["msg-1"], action.SupportedSourceMessageIds);
        Assert.Equal("https://share.example/ses-child", action.ShareUri!.ToString());
        Assert.Equal("MarkdownLink", externalOpen.SourceSurface);
        Assert.Equal("msg-1", externalOpen.MessageId);
        Assert.Equal("call-1", externalOpen.ToolCallId);
    }

    [Fact]
    public void CommandSourceDoesNotExposeFutureOnlyHostOrControlPlaceholders()
    {
        var names = Enum.GetNames<TurnInlayCommandSource>();

        Assert.DoesNotContain("Host", names);
        Assert.DoesNotContain("ControlBuiltin", names);
    }

    [Fact]
    public void DiscoveryListMethodsAreNotPublicOptionalSessionContracts()
    {
        Assert.DoesNotContain(typeof(ITurnInlayAgentSession).GetMethods(), method => method.Name == "ListAgentsAsync");
        Assert.DoesNotContain(typeof(ITurnInlayCommandSession).GetMethods(), method => method.Name == "ListCommandsAsync");
        Assert.Null(typeof(ITurnInlaySession).Assembly.GetType("TurnInlay.Core.ITurnInlaySessionNavigationSession"));
    }

    [Fact]
    public void TurnInlayCollectionsIsNotPublicContractSurface()
    {
        var assembly = typeof(TurnInlayRuntimeConfiguration).Assembly;

        Assert.Null(assembly.GetType("TurnInlay.Core.TurnInlayCollections"));
        Assert.DoesNotContain(assembly.GetExportedTypes(), type => type.Name == "TurnInlayCollections");
    }

    [Fact]
    public void AdvancedSessionContractTypesAreEditorBrowsableAdvanced()
    {
        Type[] advancedTypes =
        [
            typeof(ITurnInlaySession),
            typeof(TurnInlaySessionChangedEventArgs),
            typeof(TurnInlaySessionChangeKind),
            typeof(TurnInlayStagedContext),
            typeof(TurnInlayStagedContextStatus),
            typeof(ITurnInlayPromptSubmissionSession),
            typeof(ITurnInlayActiveRunPromptSession),
            typeof(ITurnInlayStagedContextSession),
            typeof(ITurnInlayStagedContextStatusSession),
            typeof(ITurnInlayVisibleContextSession),
            typeof(ITurnInlayAgentSession),
            typeof(ITurnInlayCommandSession),
            typeof(ITurnInlayShellCommandSession),
            typeof(ITurnInlayFileMentionSession),
            typeof(ITurnInlayConversationLifecycleSession),
            typeof(ITurnInlaySessionCatalogSession),
            typeof(ITurnInlayTranscriptHistorySession),
            typeof(ITurnInlayRuntimeActionSession),
            typeof(ITurnInlayTaskProgressSession),
            typeof(ITurnInlaySnapshotSession),
        ];

        foreach (var type in advancedTypes)
        {
            AssertEditorBrowsable(type, EditorBrowsableState.Advanced);
        }
    }

    [Fact]
    public void MainlineCoreContractsRemainEditorBrowsableByDefault()
    {
        Type[] mainlineTypes =
        [
            typeof(TurnInlayRuntimeConfiguration),
            typeof(TurnInlayPersistenceOptions),
            typeof(TurnInlayFeatureToggles),
            typeof(TurnInlaySessionCapabilities),
            typeof(TurnInlayVisibleContext),
            typeof(TurnInlayRuntimeActionOption),
        ];

        foreach (var type in mainlineTypes)
        {
            AssertNoEditorBrowsableOverride(type);
        }
    }

    [Fact]
    public void TodoProgressContractsCarryReadOnlyContentStatusAndPriority()
    {
        var todo = new TurnInlayTodoItem("Run tests", TurnInlayTodoStatus.InProgress, TurnInlayTodoPriority.High)
        {
            RawStatus = "in_progress",
            RawPriority = "high",
        };
        var capabilities = new TurnInlaySessionCapabilities
        {
            SupportsTaskProgress = true,
            SupportsSessionCatalog = true,
            SupportsActiveRunPromptFollowUp = true,
            TaskProgressRouteState = TurnInlayRuntimeRouteSupport.Supported,
            SessionCatalogRouteState = TurnInlayRuntimeRouteSupport.Supported,
            VisibleContextHistoryRouteState = TurnInlayRuntimeRouteSupport.Unsupported,
            TodoItems = [todo],
        };

        var json = JsonSerializer.Serialize(capabilities);
        var restored = JsonSerializer.Deserialize<TurnInlaySessionCapabilities>(json);

        Assert.NotNull(restored);
        Assert.True(restored!.SupportsTaskProgress);
        Assert.True(restored.SupportsSessionCatalog);
        Assert.True(restored.SupportsActiveRunPromptFollowUp);
        Assert.Equal(TurnInlayRuntimeRouteSupport.Supported, restored.TaskProgressRouteState);
        Assert.Equal(TurnInlayRuntimeRouteSupport.Supported, restored.SessionCatalogRouteState);
        Assert.Equal(TurnInlayRuntimeRouteSupport.Unsupported, restored.VisibleContextHistoryRouteState);
        Assert.Equal(TurnInlayRuntimeRouteSupport.Unknown, restored.StagedContextRouteState);
        var restoredTodo = Assert.Single(restored.TodoItems);
        Assert.Equal("Run tests", restoredTodo.Content);
        Assert.Equal(TurnInlayTodoStatus.InProgress, restoredTodo.Status);
        Assert.Equal(TurnInlayTodoPriority.High, restoredTodo.Priority);
        Assert.Equal("in_progress", restoredTodo.RawStatus);
        Assert.Equal("high", restoredTodo.RawPriority);
    }

    [Fact]
    public void BodyFreeSessionSnapshotRoundTripsThroughJson()
    {
        var snapshot = new TurnInlaySessionSnapshot(
            TurnInlaySessionSnapshot.CurrentSchemaVersion,
            "ses-1",
            DateTimeOffset.UtcNow,
            "C:/repo",
            TurnInlaySessionState.Ready,
            TurnInlaySessionState.Ready,
            "Ready",
            null,
            new TurnInlayModelSelection("openai", "gpt-5.4-mini-fast", "high"),
            "high",
            "agent",
            new TurnInlaySnapshotCheckpointReference[]
            {
                new(TurnInlaySnapshotCheckpointKind.Workspace, "C:/repo", false, null),
            },
            new TurnInlaySnapshotNotice[]
            {
                new("notice", "restored"),
            });

        snapshot = snapshot with
        {
            TranscriptPresentationState = new TurnInlayTranscriptPresentationState(
            [
                new TurnInlayTranscriptDetailExpansionState("v2:tool|m:bXNnLTE|c:dG9vbC0x", true, DateTimeOffset.UtcNow),
            ]),
        };

        var json = JsonSerializer.Serialize(snapshot);
        var restored = JsonSerializer.Deserialize<TurnInlaySessionSnapshot>(json);

        Assert.NotNull(restored);
        Assert.Equal(TurnInlaySessionSnapshot.CurrentSchemaVersion, restored!.SchemaVersion);
        Assert.Equal(TurnInlaySessionState.Ready, restored.RestoredState);
        Assert.DoesNotContain("\"messages\"", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("\"toolActivities\"", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("\"capabilities\"", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("\"pendingApproval\"", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("\"pendingQuestion\"", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("\"workBoundaries\"", json, StringComparison.OrdinalIgnoreCase);
        Assert.Single(restored.CheckpointReferences);
        Assert.Single(restored.RestoreNotices);
        Assert.NotNull(restored.TranscriptPresentationState);
        var detailState = Assert.Single(restored.TranscriptPresentationState!.DetailExpansionStates);
        Assert.Equal("v2:tool|m:bXNnLTE|c:dG9vbC0x", detailState.DetailKey);
        Assert.True(detailState.IsExpanded);
    }

    [Fact]
    public void SessionSnapshotWithoutPresentationStateDefaultsToNull()
    {
        var json = """
        {
          "schemaVersion": 2,
          "sessionId": "ses-current",
          "capturedAtUtc": "2026-04-24T00:00:00Z",
          "workspacePath": "C:/repo",
          "capturedState": "Ready",
          "restoredState": "Ready",
          "statusText": "Ready",
          "lastError": null,
          "preferredModel": null,
          "preferredVariant": null,
          "preferredAgent": null,
          "checkpointReferences": [],
          "restoreNotices": [],
          "title": null
        }
        """;

        var restored = JsonSerializer.Deserialize<TurnInlaySessionSnapshot>(json, new JsonSerializerOptions(JsonSerializerDefaults.Web)
        {
            Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() },
        });

        Assert.NotNull(restored);
        Assert.Null(restored!.TranscriptPresentationState);
    }

    private static void AssertEditorBrowsable(MemberInfo member, EditorBrowsableState expected)
    {
        var attribute = member.GetCustomAttribute<EditorBrowsableAttribute>();

        Assert.NotNull(attribute);
        Assert.Equal(expected, attribute!.State);
    }

    private static void AssertNoEditorBrowsableOverride(MemberInfo member)
    {
        Assert.Null(member.GetCustomAttribute<EditorBrowsableAttribute>());
    }
}
