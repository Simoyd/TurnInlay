using OpenCodeAvalonia.Core;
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
    public void SessionSnapshotRoundTripsThroughJsonWithTypedMessageParts()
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
            new OpenCodeMessage[]
            {
                new(
                    "msg-1",
                    OpenCodeMessageRole.Assistant,
                    DateTimeOffset.UtcNow,
                    new OpenCodeMessagePart[]
                    {
                        new OpenCodeTextMessagePart("hello", OpenCodeTextFormat.Markdown),
                        new OpenCodeReasoningMessagePart("because"),
                        new OpenCodeToolMessagePart("tool-1", "grep", OpenCodeToolStatus.Completed, "Grep", "done", null)
                        {
                            Input = "{\"pattern\":\"hello\"}",
                            Details = new Dictionary<string, string>
                            {
                                ["duration"] = "10ms",
                            },
                        },
                    },
                    new OpenCodeMessageMetadata(new OpenCodeModelSelection("openai", "gpt-5.4-mini-fast", "high"), "agent"),
                    new OpenCodeDiagnosticItem[]
                    {
                        new("cost", "1"),
                    },
                    OpenCodeMessageActionAvailability.Copy),
            },
            new OpenCodeToolActivity[]
            {
                new("tool-1", "grep", OpenCodeToolStatus.Completed, "Grep", "done", DateTimeOffset.UtcNow),
            },
            new OpenCodeSessionCapabilities
            {
                SupportsModelSelection = true,
                CurrentModel = new OpenCodeModelSelection("openai", "gpt-5.4-mini-fast", "high"),
            },
            new OpenCodeModelSelection("openai", "gpt-5.4-mini-fast", "high"),
            "high",
            "agent",
            null,
            null,
            new OpenCodeSnapshotCheckpointReference[]
            {
                new(OpenCodeSnapshotCheckpointKind.Workspace, "C:/repo", false, null),
            },
            new OpenCodeSnapshotNotice[]
            {
                new("notice", "restored"),
            });

        var json = JsonSerializer.Serialize(snapshot);
        var restored = JsonSerializer.Deserialize<OpenCodeSessionSnapshot>(json);

        Assert.NotNull(restored);
        Assert.Equal(OpenCodeSessionSnapshot.CurrentSchemaVersion, restored!.SchemaVersion);
        Assert.Equal(OpenCodeSessionState.Ready, restored.RestoredState);
        Assert.Single(restored.Messages);
        Assert.Collection(
            restored.Messages[0].Parts,
            part =>
            {
                var text = Assert.IsType<OpenCodeTextMessagePart>(part);
                Assert.Equal(OpenCodeTextFormat.Markdown, text.Format);
            },
            part => Assert.IsType<OpenCodeReasoningMessagePart>(part),
            part =>
            {
                var tool = Assert.IsType<OpenCodeToolMessagePart>(part);
                Assert.Contains("hello", tool.Input ?? string.Empty);
                Assert.Equal("10ms", tool.Details["duration"]);
            });
        Assert.Single(restored.CheckpointReferences);
        Assert.Single(restored.RestoreNotices);
    }
}
