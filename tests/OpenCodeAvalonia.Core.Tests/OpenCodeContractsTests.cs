using OpenCodeAvalonia.Core;
using System.ComponentModel;
using System.Globalization;
using System.Reflection;
using System.Text.Json;

namespace OpenCodeAvalonia.Core.Tests;

public sealed class OpenCodeContractsTests
{
    [Fact]
    public void ModelSelectionToStringIncludesVariantOnlyWhenPresent()
    {
        var withoutVariant = new OpenCodeModelSelection("openai", "gpt-5.4-mini-fast");
        var withVariant = new OpenCodeModelSelection("nova", "nova-2-pro-v1", "high");

        Assert.Equal("openai/gpt-5.4-mini-fast", withoutVariant.ToString());
        Assert.Equal("nova/nova-2-pro-v1 (high)", withVariant.ToString());
    }

    [Fact]
    public void ToolPresentationFactsNormalizeAndBoundEveryTypedStringAtConstruction()
    {
        var oversized = new string('x', OpenCodeToolPresentationFacts.MaxStringSourceCodeUnits + 1000) + "unreachable";
        var facts = new OpenCodeToolPresentationFacts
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
            TaskMetadataModel = new OpenCodeModelSelection(oversized, oversized, oversized),
        };
        var expected = new string('x', OpenCodeToolPresentationFacts.MaxStringTextElements - 1) + "…";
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
            Assert.True(value!.Length <= OpenCodeToolPresentationFacts.MaxStringSourceCodeUnits + 1);
            Assert.Equal(OpenCodeToolPresentationFacts.MaxStringTextElements, new StringInfo(value).LengthInTextElements);
            Assert.Equal(expected, value);
            Assert.EndsWith("…", value, StringComparison.Ordinal);
            Assert.DoesNotContain("unreachable", value, StringComparison.Ordinal);
        });

        var beyondBudget = new OpenCodeToolPresentationFacts
        {
            Query = new string('\u200D', OpenCodeToolPresentationFacts.MaxStringSourceCodeUnits) + "not-scanned",
            Description = "  visible\r\ntext  ",
        };
        Assert.Null(beyondBudget.Query);
        Assert.Equal("visible text", beyondBudget.Description);
    }

    [Fact]
    public void ComparisonNormalizationProvesCompletenessBeforeDisplayTruncation()
    {
        var afterDisplayPrefix = new string('a', OpenCodeToolPresentationFacts.MaxStringTextElements - 1) + "x-tail";
        var complete = OpenCodeTextNormalization.NormalizeSingleLineForComparison(
            afterDisplayPrefix,
            OpenCodeToolPresentationFacts.MaxStringSourceCodeUnits);
        var overBudget = OpenCodeTextNormalization.NormalizeSingleLineForComparison(
            new string('b', OpenCodeToolPresentationFacts.MaxStringSourceCodeUnits) + "suffix",
            OpenCodeToolPresentationFacts.MaxStringSourceCodeUnits);
        var splitSurrogateBoundary = OpenCodeTextNormalization.NormalizeSingleLineForComparison(
            new string('c', OpenCodeToolPresentationFacts.MaxStringSourceCodeUnits - 1) + "😀suffix",
            OpenCodeToolPresentationFacts.MaxStringSourceCodeUnits);

        Assert.True(complete.SourceComplete);
        Assert.Equal(afterDisplayPrefix, complete.Value);
        Assert.True(new StringInfo(complete.Value!).LengthInTextElements > OpenCodeToolPresentationFacts.MaxStringTextElements);
        Assert.False(overBudget.SourceComplete);
        Assert.Equal(OpenCodeToolPresentationFacts.MaxStringSourceCodeUnits, overBudget.Value?.Length);
        Assert.False(splitSurrogateBoundary.SourceComplete);
        Assert.Equal(OpenCodeToolPresentationFacts.MaxStringSourceCodeUnits - 1, splitSurrogateBoundary.Value?.Length);
        Assert.DoesNotContain('�', splitSurrogateBoundary.Value!);

        var displayed = OpenCodeToolPresentationFacts.NormalizeString(afterDisplayPrefix);
        Assert.Equal(OpenCodeToolPresentationFacts.MaxStringTextElements, new StringInfo(displayed!).LengthInTextElements);
        Assert.EndsWith("…", displayed, StringComparison.Ordinal);
    }

    [Fact]
    public void DefaultSingleLineNormalizationStripsControlsWithoutSeparatingWords()
    {
        var normalized = OpenCodeTextNormalization.NormalizeSingleLine("current\u0001directory");

        Assert.Equal("currentdirectory", normalized);
    }

    [Fact]
    public void MessageDerivedFlagsReflectParts()
    {
        var message = new OpenCodeMessage(
            "msg-1",
            OpenCodeMessageRole.Assistant,
            DateTimeOffset.UtcNow,
            new OpenCodeMessagePart[]
            {
                new OpenCodeTextMessagePart("hello"),
                new OpenCodeReasoningMessagePart("because"),
                new OpenCodeCompactionMessagePart(true, false),
            },
            new OpenCodeMessageMetadata(new OpenCodeModelSelection("openai", "gpt-5.4-mini-fast"), "build"),
            Array.Empty<OpenCodeDiagnosticItem>(),
            OpenCodeMessageActionAvailability.Copy);

        Assert.False(message.HasMarkdownContent);
        Assert.True(message.HasReasoning);
        Assert.True(message.HasCompactionMarker);
    }

    [Fact]
    public void MessageDetectsExplicitMarkdownFormattedText()
    {
        var message = new OpenCodeMessage(
            "msg-markdown",
            OpenCodeMessageRole.Assistant,
            DateTimeOffset.UtcNow,
            new OpenCodeMessagePart[]
            {
                new OpenCodeTextMessagePart("# Heading", OpenCodeTextFormat.Markdown),
            },
            new OpenCodeMessageMetadata(null, null),
            Array.Empty<OpenCodeDiagnosticItem>(),
            OpenCodeMessageActionAvailability.Copy);

        Assert.True(message.HasMarkdownContent);
    }

    [Fact]
    public void MessageMetadataCarriesAssistantCompletionFact()
    {
        var completedAt = DateTimeOffset.UtcNow;
        var metadata = new OpenCodeMessageMetadata(null, "build")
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
        var part = new OpenCodeReasoningMessagePart("because")
        {
            StartedAt = startedAt,
            CompletedAt = completedAt,
        };

        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        var json = JsonSerializer.Serialize<OpenCodeMessagePart>(part, options);
        var restored = Assert.IsType<OpenCodeReasoningMessagePart>(JsonSerializer.Deserialize<OpenCodeMessagePart>(json, options));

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

        var restored = Assert.IsType<OpenCodeReasoningMessagePart>(JsonSerializer.Deserialize<OpenCodeMessagePart>(json, new JsonSerializerOptions(JsonSerializerDefaults.Web)));

        Assert.Equal("legacy", restored.Text);
        Assert.Null(restored.StartedAt);
        Assert.Null(restored.CompletedAt);
    }

    [Fact]
    public void SessionChangeKindSupportsMultiLaneFlags()
    {
        var kind = OpenCodeSessionChangeKind.Transcript | OpenCodeSessionChangeKind.Approval | OpenCodeSessionChangeKind.State;
        var args = new OpenCodeSessionChangedEventArgs(kind);

        Assert.True(args.HasChange(OpenCodeSessionChangeKind.Transcript));
        Assert.True(args.HasChange(OpenCodeSessionChangeKind.Approval));
        Assert.True(args.HasChange(OpenCodeSessionChangeKind.State));
        Assert.False(args.HasChange(OpenCodeSessionChangeKind.Question));
        Assert.False(args.HasChange(OpenCodeSessionChangeKind.None));
    }

    [Fact]
    public void NavigationCompactionAndRuntimeActionModelsCarryNormalizedReferences()
    {
        var reference = new OpenCodeSessionReference(
            "ses-child",
            "ses-parent",
            "Child session",
            "Investigate failing test",
            "explore",
            new OpenCodeModelSelection("openai", "gpt-5.5"),
            "msg-1",
            "call-1");
        var request = new OpenCodeSessionNavigationRequest(reference, OpenCodeSessionNavigationDirection.Specific, "test");
        var region = new OpenCodeCompactionRegionDescriptor(
            "msg-start",
            DateTimeOffset.UnixEpoch,
            "marker-1",
            DateTimeOffset.UnixEpoch.AddMilliseconds(1),
            3,
            2,
            "msg-summary",
            "summary");
        var action = new OpenCodeRuntimeActionOption(OpenCodeRuntimeActionKind.Share, "Share", RequiresHostPolicy: true)
        {
            DisabledReason = "Host policy has not allowed sharing.",
            ShareUri = new Uri("https://share.example/ses-child"),
            SupportedSourceMessageIds = ["msg-1"],
        };
        var externalOpen = new OpenCodeExternalOpenRequest(OpenCodeExternalOpenKind.Url, "https://example.test", "Example")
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
        var names = Enum.GetNames<OpenCodeCommandSource>();

        Assert.DoesNotContain("Host", names);
        Assert.DoesNotContain("ControlBuiltin", names);
    }

    [Fact]
    public void DiscoveryListMethodsAreNotPublicOptionalSessionContracts()
    {
        Assert.DoesNotContain(typeof(IOpenCodeAgentSession).GetMethods(), method => method.Name == "ListAgentsAsync");
        Assert.DoesNotContain(typeof(IOpenCodeCommandSession).GetMethods(), method => method.Name == "ListCommandsAsync");
        Assert.Null(typeof(IOpenCodeSession).Assembly.GetType("OpenCodeAvalonia.Core.IOpenCodeSessionNavigationSession"));
    }

    [Fact]
    public void OpenCodeCollectionsIsNotPublicContractSurface()
    {
        var assembly = typeof(OpenCodeRuntimeConfiguration).Assembly;

        Assert.Null(assembly.GetType("OpenCodeAvalonia.Core.OpenCodeCollections"));
        Assert.DoesNotContain(assembly.GetExportedTypes(), type => type.Name == "OpenCodeCollections");
    }

    [Fact]
    public void AdvancedSessionContractTypesAreEditorBrowsableAdvanced()
    {
        Type[] advancedTypes =
        [
            typeof(IOpenCodeSession),
            typeof(OpenCodeSessionChangedEventArgs),
            typeof(OpenCodeSessionChangeKind),
            typeof(OpenCodeStagedContext),
            typeof(OpenCodeStagedContextStatus),
            typeof(IOpenCodePromptSubmissionSession),
            typeof(IOpenCodeActiveRunPromptSession),
            typeof(IOpenCodeStagedContextSession),
            typeof(IOpenCodeStagedContextStatusSession),
            typeof(IOpenCodeVisibleContextSession),
            typeof(IOpenCodeAgentSession),
            typeof(IOpenCodeCommandSession),
            typeof(IOpenCodeShellCommandSession),
            typeof(IOpenCodeFileMentionSession),
            typeof(IOpenCodeConversationLifecycleSession),
            typeof(IOpenCodeSessionCatalogSession),
            typeof(IOpenCodeTranscriptHistorySession),
            typeof(IOpenCodeRuntimeActionSession),
            typeof(IOpenCodeTaskProgressSession),
            typeof(IOpenCodeSnapshotSession),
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
            typeof(OpenCodeRuntimeConfiguration),
            typeof(OpenCodePersistenceOptions),
            typeof(OpenCodeFeatureToggles),
            typeof(OpenCodeSessionCapabilities),
            typeof(OpenCodeVisibleContext),
            typeof(OpenCodeRuntimeActionOption),
        ];

        foreach (var type in mainlineTypes)
        {
            AssertNoEditorBrowsableOverride(type);
        }
    }

    [Fact]
    public void TodoProgressContractsCarryReadOnlyContentStatusAndPriority()
    {
        var todo = new OpenCodeTodoItem("Run tests", OpenCodeTodoStatus.InProgress, OpenCodeTodoPriority.High)
        {
            RawStatus = "in_progress",
            RawPriority = "high",
        };
        var capabilities = new OpenCodeSessionCapabilities
        {
            SupportsTaskProgress = true,
            SupportsSessionCatalog = true,
            SupportsActiveRunPromptFollowUp = true,
            TaskProgressRouteState = OpenCodeRuntimeRouteSupport.Supported,
            SessionCatalogRouteState = OpenCodeRuntimeRouteSupport.Supported,
            VisibleContextHistoryRouteState = OpenCodeRuntimeRouteSupport.Unsupported,
            TodoItems = [todo],
        };

        var json = JsonSerializer.Serialize(capabilities);
        var restored = JsonSerializer.Deserialize<OpenCodeSessionCapabilities>(json);

        Assert.NotNull(restored);
        Assert.True(restored!.SupportsTaskProgress);
        Assert.True(restored.SupportsSessionCatalog);
        Assert.True(restored.SupportsActiveRunPromptFollowUp);
        Assert.Equal(OpenCodeRuntimeRouteSupport.Supported, restored.TaskProgressRouteState);
        Assert.Equal(OpenCodeRuntimeRouteSupport.Supported, restored.SessionCatalogRouteState);
        Assert.Equal(OpenCodeRuntimeRouteSupport.Unsupported, restored.VisibleContextHistoryRouteState);
        Assert.Equal(OpenCodeRuntimeRouteSupport.Unknown, restored.StagedContextRouteState);
        var restoredTodo = Assert.Single(restored.TodoItems);
        Assert.Equal("Run tests", restoredTodo.Content);
        Assert.Equal(OpenCodeTodoStatus.InProgress, restoredTodo.Status);
        Assert.Equal(OpenCodeTodoPriority.High, restoredTodo.Priority);
        Assert.Equal("in_progress", restoredTodo.RawStatus);
        Assert.Equal("high", restoredTodo.RawPriority);
    }

    [Fact]
    public void BodyFreeSessionSnapshotRoundTripsThroughJson()
    {
        var snapshot = new OpenCodeSessionSnapshot(
            OpenCodeSessionSnapshot.CurrentSchemaVersion,
            "ses-1",
            DateTimeOffset.UtcNow,
            "C:/repo",
            OpenCodeSessionState.Ready,
            OpenCodeSessionState.Ready,
            "Ready",
            null,
            new OpenCodeModelSelection("openai", "gpt-5.4-mini-fast", "high"),
            "high",
            "agent",
            new OpenCodeSnapshotCheckpointReference[]
            {
                new(OpenCodeSnapshotCheckpointKind.Workspace, "C:/repo", false, null),
            },
            new OpenCodeSnapshotNotice[]
            {
                new("notice", "restored"),
            });

        snapshot = snapshot with
        {
            TranscriptPresentationState = new OpenCodeTranscriptPresentationState(
            [
                new OpenCodeTranscriptDetailExpansionState("v2:tool|m:bXNnLTE|c:dG9vbC0x", true, DateTimeOffset.UtcNow),
            ]),
        };

        var json = JsonSerializer.Serialize(snapshot);
        var restored = JsonSerializer.Deserialize<OpenCodeSessionSnapshot>(json);

        Assert.NotNull(restored);
        Assert.Equal(OpenCodeSessionSnapshot.CurrentSchemaVersion, restored!.SchemaVersion);
        Assert.Equal(OpenCodeSessionState.Ready, restored.RestoredState);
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

        var restored = JsonSerializer.Deserialize<OpenCodeSessionSnapshot>(json, new JsonSerializerOptions(JsonSerializerDefaults.Web)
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
