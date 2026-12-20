using TurnInlay.Core;
using TurnInlay.Runtime;

namespace TurnInlay.Controls;

internal static class AgentSessionViewDiagnosticSnapshotBuilder
{
    internal static AgentSessionViewDiagnosticSnapshot Build(
        ITurnInlaySession session,
        IReadOnlyList<TurnInlayMessage> messages,
        TurnInlayProjectionDiagnosticSnapshot projection,
        TurnInlayRuntimeDiagnosticSnapshot? runtime,
        IReadOnlyList<AgentSessionViewSyncDiagnosticEvent> syncEvents,
        IReadOnlyList<AgentSessionViewPresentationDiagnosticEvent> presentationEvents,
        IReadOnlyList<AgentSessionViewTranscriptScrollDiagnosticEvent> transcriptScrollEvents,
        TurnInlayDiagnosticCaptureOptions options)
    {
        var identifierTokens = new TurnInlayTaskTruthDiagnosticTokenMap();
        return new AgentSessionViewDiagnosticSnapshot(
            DateTimeOffset.UtcNow,
            BuildSessionSummary(session, messages.Count),
            messages.Select((message, index) => BuildMessageView(index, message, options, identifierTokens)).ToArray(),
            projection,
            BuildRuntimeDiagnosticView(runtime),
            syncEvents,
            presentationEvents,
            transcriptScrollEvents);
    }

    private static TurnInlaySessionDiagnosticSummary BuildSessionSummary(
        ITurnInlaySession session,
        int messageCount)
    {
        return new TurnInlaySessionDiagnosticSummary(
            string.IsNullOrWhiteSpace(session.SessionId) ? null : session.SessionId,
            session.Title,
            session.State,
            session.StatusText,
            session.IsBusy,
            session.CanCancel,
            session.LastError,
            messageCount,
            session.ToolActivities.Count,
            session.Capabilities.SupportsDiagnostics,
            session.Capabilities.SupportsRuntimeActions,
            session.Capabilities.SupportsTaskProgress,
            session.PendingApproval?.RequestId,
            session.PendingQuestion?.RequestId,
            session.Capabilities.CurrentModel,
            session.Capabilities.CurrentVariant,
            session.Capabilities.CurrentAgent);
    }

    private static TurnInlayMessageDiagnosticView BuildMessageView(
        int index,
        TurnInlayMessage message,
        TurnInlayDiagnosticCaptureOptions options,
        TurnInlayTaskTruthDiagnosticTokenMap identifierTokens)
    {
        return new TurnInlayMessageDiagnosticView(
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

    private static TurnInlayMessagePartDiagnosticView BuildPartView(
        int index,
        TurnInlayMessagePart part,
        TurnInlayDiagnosticCaptureOptions options,
        TurnInlayTaskTruthDiagnosticTokenMap identifierTokens)
    {
        return part switch
        {
            TurnInlayTextMessagePart text => new TurnInlayMessagePartDiagnosticView(index, "text")
            {
                Text = TurnInlayDiagnosticTextRedactor.RedactText(text.Text, options),
                Format = text.Format.ToString(),
                IsSynthetic = text.IsSynthetic,
                IsCompactionContinue = text.IsCompactionContinue,
                IsCompactionReplay = text.IsCompactionReplay,
            },
            TurnInlayReasoningMessagePart reasoning => new TurnInlayMessagePartDiagnosticView(index, "reasoning")
            {
                Text = TurnInlayDiagnosticTextRedactor.RedactText(reasoning.Text, options),
                Format = reasoning.Format.ToString(),
                ReasoningStartedAt = reasoning.StartedAt,
                ReasoningCompletedAt = reasoning.CompletedAt,
            },
            TurnInlayToolMessagePart tool => new TurnInlayMessagePartDiagnosticView(index, "tool")
            {
                ToolCallId = tool.CallId,
                ToolName = tool.ToolName,
                ToolStatus = tool.Status,
                ToolTitle = tool.Title,
                ToolSummary = TurnInlayDiagnosticTextRedactor.RedactText(tool.Summary, options),
                HasToolInput = !string.IsNullOrWhiteSpace(tool.Input),
                ToolInput = options.IncludeToolInputs ? TurnInlayDiagnosticTextRedactor.RedactText(tool.Input, options) : null,
                HasToolOutput = !string.IsNullOrWhiteSpace(tool.Summary),
                HasToolError = !string.IsNullOrWhiteSpace(tool.ErrorText),
            },
            TurnInlayCompactionMessagePart compaction => new TurnInlayMessagePartDiagnosticView(index, "compaction")
            {
                CompactionMarkerId = compaction.MarkerId,
                IsAutomaticCompaction = compaction.IsAutomatic,
                IsOverflowCompaction = compaction.IsOverflow,
            },
            TurnInlayFileMessagePart file => new TurnInlayMessagePartDiagnosticView(index, "file")
            {
                FileName = file.FileName,
                FileTarget = options.IncludePaths ? file.Target : null,
            },
            TurnInlayChildSessionMessagePart child => new TurnInlayMessagePartDiagnosticView(index, "child-session")
            {
                ChildSessionId = identifierTokens.Get("childSession", child.Reference.SessionId),
            },
            _ => new TurnInlayMessagePartDiagnosticView(index, part.GetType().Name),
        };
    }

    private static TurnInlayRuntimeDiagnosticView BuildRuntimeDiagnosticView(TurnInlayRuntimeDiagnosticSnapshot? runtime)
    {
        return runtime is null
            ? TurnInlayRuntimeDiagnosticView.Empty
            : new TurnInlayRuntimeDiagnosticView(true, runtime.Events, runtime.Refreshes);
    }
}
