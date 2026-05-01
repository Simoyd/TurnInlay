using System.Security.Cryptography;
using System.Text;
using Avalonia.Threading;
using OpenCodeAvalonia.Core;
using OpenCodeAvalonia.Runtime;

namespace OpenCodeAvalonia.Controls;

public partial class OpenCodeControl
{
    internal async Task<OpenCodeControlDiagnosticSnapshot> ExportDiagnosticSnapshotAsync(
        OpenCodeDiagnosticCaptureOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        options ??= new OpenCodeDiagnosticCaptureOptions();
        return await Dispatcher.UIThread.InvokeAsync(() =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            var session = _activeSession ?? EmptySessionInstance;
            var messages = session.Messages;
            var workBoundaries = session.Capabilities.SupportsAuthoritativeWorkBoundaries
                                 && session is IOpenCodeTranscriptWorkBoundarySession boundarySession
                ? boundarySession.WorkBoundaries
                : Array.Empty<OpenCodeTranscriptWorkBoundary>();
            var runtime = session is OpenCodeRuntimeSession runtimeSession
                ? runtimeSession.ExportDiagnosticSnapshot(options.HistoryLimit, options.IncludeRawPayload, options.MaxPayloadChars)
                : null;

            return new OpenCodeControlDiagnosticSnapshot(
                DateTimeOffset.UtcNow,
                BuildSessionSummary(session, messages.Count, workBoundaries.Count),
                messages.Select((message, index) => BuildMessageView(index, message, options)).ToArray(),
                BuildWorkBoundaryViews(workBoundaries, messages, options),
                _viewModel.ExportProjectionDiagnostics(options),
                runtime is null
                    ? OpenCodeRuntimeDiagnosticView.Empty
                    : new OpenCodeRuntimeDiagnosticView(true, runtime.Events, runtime.Refreshes));
        });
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
        OpenCodeDiagnosticCaptureOptions options)
    {
        return new OpenCodeMessageDiagnosticView(
            index,
            message.Id,
            message.Role,
            message.CreatedAt,
            message.Metadata.ParentMessageId,
            message.Metadata.FinishReason,
            message.Metadata.IsSummaryMessage,
            message.Parts.Select((part, partIndex) => BuildPartView(partIndex, part, options)).ToArray(),
            message.Diagnostics.Count,
            message.Diagnostics.ToArray());
    }

    private static OpenCodeMessagePartDiagnosticView BuildPartView(
        int index,
        OpenCodeMessagePart part,
        OpenCodeDiagnosticCaptureOptions options)
    {
        return part switch
        {
            OpenCodeTextMessagePart text => new OpenCodeMessagePartDiagnosticView(index, "text")
            {
                Text = RedactText(text.Text, options),
                Format = text.Format.ToString(),
                IsSynthetic = text.IsSynthetic,
                IsCompactionContinue = text.IsCompactionContinue,
                IsCompactionReplay = text.IsCompactionReplay,
            },
            OpenCodeReasoningMessagePart reasoning => new OpenCodeMessagePartDiagnosticView(index, "reasoning")
            {
                Text = RedactText(reasoning.Text, options),
                Format = reasoning.Format.ToString(),
            },
            OpenCodeToolMessagePart tool => new OpenCodeMessagePartDiagnosticView(index, "tool")
            {
                ToolCallId = tool.CallId,
                ToolName = tool.ToolName,
                ToolStatus = tool.Status,
                ToolTitle = tool.Title,
                ToolSummary = RedactText(tool.Summary, options),
                HasToolInput = !string.IsNullOrWhiteSpace(tool.Input),
                ToolInput = options.IncludeToolInputs ? RedactText(tool.Input, options) : null,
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
                ChildSessionId = child.Reference.SessionId,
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
                RedactText(compaction.SummaryPreview, options)!,
                RedactText(compaction.FullSummary, options)!,
                compaction.PreCompactionMessageIds.ToArray(),
                compaction.PostCompactionMessageIds.ToArray(),
                compaction.SyntheticPromptMessageIds.ToArray(),
                compaction.ReplayPromptMessageIds.ToArray(),
                compaction.RecallMarkerId,
                compaction.RecallTailStartMessageId,
                compaction.IsComplete);
    }

    internal static OpenCodeRedactedTextDiagnosticView? RedactText(string? text, OpenCodeDiagnosticCaptureOptions options)
    {
        if (string.IsNullOrEmpty(text))
        {
            return null;
        }

        var preview = options.IncludeText
            ? text[..Math.Min(text.Length, Math.Max(0, options.MaxTextChars))]
            : null;
        return new OpenCodeRedactedTextDiagnosticView(
            text.Length,
            Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text))).ToLowerInvariant()[..16],
            preview,
            preview is not null && preview.Length < text.Length);
    }
}
