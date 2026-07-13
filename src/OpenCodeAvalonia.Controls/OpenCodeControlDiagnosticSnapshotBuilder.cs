using OpenCodeAvalonia.Core;
using OpenCodeAvalonia.Runtime;

namespace OpenCodeAvalonia.Controls;

internal static class OpenCodeControlDiagnosticSnapshotBuilder
{
    internal static OpenCodeControlDiagnosticSnapshot Build(
        IOpenCodeSession session,
        IReadOnlyList<OpenCodeMessage> messages,
        IReadOnlyList<OpenCodeTranscriptWorkBoundary> workBoundaries,
        OpenCodeProjectionDiagnosticSnapshot projection,
        OpenCodeRuntimeDiagnosticSnapshot? runtime,
        IReadOnlyList<OpenCodeControlSyncDiagnosticEvent> syncEvents,
        IReadOnlyList<OpenCodeControlPresentationDiagnosticEvent> presentationEvents,
        IReadOnlyList<OpenCodeControlTranscriptScrollDiagnosticEvent> transcriptScrollEvents,
        OpenCodeDiagnosticCaptureOptions options)
    {
        var identifierTokens = new OpenCodeTaskTruthDiagnosticTokenMap();
        return new OpenCodeControlDiagnosticSnapshot(
            DateTimeOffset.UtcNow,
            BuildSessionSummary(session, messages.Count, workBoundaries.Count),
            messages.Select((message, index) => BuildMessageView(index, message, options, identifierTokens)).ToArray(),
            BuildWorkBoundaryViews(workBoundaries, messages, options),
            projection,
            BuildRuntimeDiagnosticView(runtime),
            syncEvents,
            presentationEvents,
            transcriptScrollEvents);
    }

    private static OpenCodeSessionDiagnosticSummary BuildSessionSummary(
        IOpenCodeSession session,
        int messageCount,
        int workBoundaryCount)
    {
        return new OpenCodeSessionDiagnosticSummary(
            string.IsNullOrWhiteSpace(session.SessionId) ? null : session.SessionId,
            session.Title,
            session.State,
            session.StatusText,
            session.IsBusy,
            session.CanCancel,
            session.LastError,
            messageCount,
            session.ToolActivities.Count,
            workBoundaryCount,
            session.Capabilities.SupportsAuthoritativeWorkBoundaries,
            session.Capabilities.SupportsDiagnostics,
            session.Capabilities.SupportsRuntimeActions,
            session.Capabilities.SupportsTaskProgress,
            session.PendingApproval?.RequestId,
            session.PendingQuestion?.RequestId,
            session.Capabilities.CurrentModel,
            session.Capabilities.CurrentVariant,
            session.Capabilities.CurrentAgent);
    }

    private static OpenCodeMessageDiagnosticView BuildMessageView(
        int index,
        OpenCodeMessage message,
        OpenCodeDiagnosticCaptureOptions options,
        OpenCodeTaskTruthDiagnosticTokenMap identifierTokens)
    {
        return new OpenCodeMessageDiagnosticView(
            index,
            message.Id,
            message.Role,
            message.CreatedAt,
            message.Metadata.ParentMessageId,
            message.Metadata.FinishReason,
            message.Metadata.IsSummaryMessage,
            message.Parts.Select((part, partIndex) => BuildPartView(partIndex, part, options, identifierTokens)).ToArray(),
            message.Diagnostics.Count,
            message.Diagnostics.ToArray());
    }

    private static OpenCodeMessagePartDiagnosticView BuildPartView(
        int index,
        OpenCodeMessagePart part,
        OpenCodeDiagnosticCaptureOptions options,
        OpenCodeTaskTruthDiagnosticTokenMap identifierTokens)
    {
        return part switch
        {
            OpenCodeTextMessagePart text => new OpenCodeMessagePartDiagnosticView(index, "text")
            {
                Text = OpenCodeDiagnosticTextRedactor.RedactText(text.Text, options),
                Format = text.Format.ToString(),
                IsSynthetic = text.IsSynthetic,
                IsCompactionContinue = text.IsCompactionContinue,
                IsCompactionReplay = text.IsCompactionReplay,
            },
            OpenCodeReasoningMessagePart reasoning => new OpenCodeMessagePartDiagnosticView(index, "reasoning")
            {
                Text = OpenCodeDiagnosticTextRedactor.RedactText(reasoning.Text, options),
                Format = reasoning.Format.ToString(),
                ReasoningStartedAt = reasoning.StartedAt,
                ReasoningCompletedAt = reasoning.CompletedAt,
            },
            OpenCodeToolMessagePart tool => new OpenCodeMessagePartDiagnosticView(index, "tool")
            {
                ToolCallId = tool.CallId,
                ToolName = tool.ToolName,
                ToolStatus = tool.Status,
                ToolTitle = tool.Title,
                ToolSummary = OpenCodeDiagnosticTextRedactor.RedactText(tool.Summary, options),
                HasToolInput = !string.IsNullOrWhiteSpace(tool.Input),
                ToolInput = options.IncludeToolInputs ? OpenCodeDiagnosticTextRedactor.RedactText(tool.Input, options) : null,
                HasToolOutput = !string.IsNullOrWhiteSpace(tool.Summary),
                HasToolError = !string.IsNullOrWhiteSpace(tool.ErrorText),
            },
            OpenCodeCompactionMessagePart compaction => new OpenCodeMessagePartDiagnosticView(index, "compaction")
            {
                CompactionMarkerId = compaction.MarkerId,
                IsAutomaticCompaction = compaction.IsAutomatic,
                IsOverflowCompaction = compaction.IsOverflow,
            },
            OpenCodeFileMessagePart file => new OpenCodeMessagePartDiagnosticView(index, "file")
            {
                FileName = file.FileName,
                FileTarget = options.IncludePaths ? file.Target : null,
            },
            OpenCodeChildSessionMessagePart child => new OpenCodeMessagePartDiagnosticView(index, "child-session")
            {
                ChildSessionId = identifierTokens.Get("childSession", child.Reference.SessionId),
            },
            _ => new OpenCodeMessagePartDiagnosticView(index, part.GetType().Name),
        };
    }

    private static IReadOnlyList<OpenCodeWorkBoundaryDiagnosticView> BuildWorkBoundaryViews(
        IReadOnlyList<OpenCodeTranscriptWorkBoundary> boundaries,
        IReadOnlyList<OpenCodeMessage> messages,
        OpenCodeDiagnosticCaptureOptions options)
    {
        var indexById = messages
            .Select((message, index) => new { message.Id, Index = index })
            .ToDictionary(item => item.Id, item => item.Index, StringComparer.Ordinal);
        return boundaries.Select((boundary, index) => new OpenCodeWorkBoundaryDiagnosticView(
                index,
                boundary.WorkId,
                boundary.Status,
                boundary.StartMessageId,
                boundary.IntermediateMessageIds.ToArray(),
                boundary.CompactionBoundaryMessageIds.ToArray(),
                boundary.FinalOutputMessageId,
                indexById.ContainsKey(boundary.StartMessageId),
                boundary.FinalOutputMessageId is not null && indexById.ContainsKey(boundary.FinalOutputMessageId),
                indexById.TryGetValue(boundary.StartMessageId, out var startIndex) ? startIndex : null,
                boundary.FinalOutputMessageId is not null && indexById.TryGetValue(boundary.FinalOutputMessageId, out var finalIndex) ? finalIndex : null,
                BuildCompactionCollapseView(boundary.CompactionCollapse, options)))
            .ToArray();
    }

    private static OpenCodeCompactionCollapseDiagnosticView? BuildCompactionCollapseView(
        OpenCodeTranscriptCompactionCollapse? compaction,
        OpenCodeDiagnosticCaptureOptions options)
    {
        return compaction is null
            ? null
            : new OpenCodeCompactionCollapseDiagnosticView(
                compaction.CompactionMessageId,
                compaction.SummaryMessageId,
                OpenCodeDiagnosticTextRedactor.RedactText(compaction.SummaryPreview, options)!,
                OpenCodeDiagnosticTextRedactor.RedactText(compaction.FullSummary, options)!,
                compaction.PreCompactionMessageIds.ToArray(),
                compaction.PostCompactionMessageIds.ToArray(),
                compaction.SyntheticPromptMessageIds.ToArray(),
                compaction.ReplayPromptMessageIds.ToArray(),
                compaction.RecallMarkerId,
                compaction.RecallTailStartMessageId,
                compaction.IsComplete);
    }

    private static OpenCodeRuntimeDiagnosticView BuildRuntimeDiagnosticView(OpenCodeRuntimeDiagnosticSnapshot? runtime)
    {
        return runtime is null
            ? OpenCodeRuntimeDiagnosticView.Empty
            : new OpenCodeRuntimeDiagnosticView(true, runtime.Events, runtime.Refreshes);
    }
}
