using System.Text;
using OpenCodeAvalonia.Core;

namespace OpenCodeAvalonia.Runtime;

internal static class OpenCodeTerminalBoundedTranscriptProjector
{
    private const string ContinuationMessageIdPrefix = "oca-continuation:v1:";

    internal const string ContinuationText = "Continued with follow-up";

    public static IReadOnlyList<OpenCodeTranscriptSemanticRow> Project(
        IReadOnlyList<OpenCodeTranscriptSemanticRow> rows)
    {
        if (rows.Count == 0)
        {
            return rows;
        }

        var projected = new List<OpenCodeTranscriptSemanticRow>(rows.Count);
        var intervalStart = 0;
        for (var index = 0; index < rows.Count; index++)
        {
            if (rows[index].Kind != OpenCodeTranscriptSemanticRowKind.Final)
            {
                continue;
            }

            ProjectCompletedInterval(rows, intervalStart, index, projected);
            intervalStart = index + 1;
        }

        for (var index = intervalStart; index < rows.Count; index++)
        {
            projected.Add(DemoteWorking(rows[index]));
        }

        return projected.ToArray();
    }

    internal static bool IsContinuationMessage(OpenCodeMessage message) =>
        message.Id.StartsWith(ContinuationMessageIdPrefix, StringComparison.Ordinal)
        && message.Role == OpenCodeMessageRole.Assistant
        && message.Parts is [OpenCodeTextMessagePart
        {
            Text: ContinuationText,
            IsSynthetic: true,
        }];

    private static void ProjectCompletedInterval(
        IReadOnlyList<OpenCodeTranscriptSemanticRow> rows,
        int intervalStart,
        int terminalIndex,
        ICollection<OpenCodeTranscriptSemanticRow> projected)
    {
        OpenCodeTranscriptSemanticRow? prompt = null;
        var segmentHasWork = false;
        for (var index = intervalStart; index < terminalIndex; index++)
        {
            var row = rows[index];
            if (IsRealPrompt(row))
            {
                if (prompt is not null && segmentHasWork)
                {
                    projected.Add(CreateContinuationRow(prompt.StableId));
                }

                projected.Add(row);
                prompt = row;
                segmentHasWork = false;
                continue;
            }

            if (row.Kind != OpenCodeTranscriptSemanticRowKind.Working)
            {
                projected.Add(row);
                continue;
            }

            projected.Add(row);
            if (prompt is not null && HasVisibleWork(row.Message))
            {
                segmentHasWork = true;
            }
        }

        projected.Add(rows[terminalIndex]);
    }

    private static OpenCodeTranscriptSemanticRow CreateContinuationRow(string promptStableId)
    {
        var id = $"{ContinuationMessageIdPrefix}{EncodeComponent(promptStableId)}";
        var message = new OpenCodeMessage(
            id,
            OpenCodeMessageRole.Assistant,
            DateTimeOffset.UnixEpoch,
            [new OpenCodeTextMessagePart(ContinuationText) { IsSynthetic = true }],
            new OpenCodeMessageMetadata(null, null),
            Array.Empty<OpenCodeDiagnosticItem>(),
            OpenCodeMessageActionAvailability.None);
        return new OpenCodeTranscriptSemanticRow(
            id,
            OpenCodeTranscriptSemanticRowKind.Ordinary,
            message);
    }

    private static OpenCodeTranscriptSemanticRow DemoteWorking(OpenCodeTranscriptSemanticRow row) =>
        row.Kind == OpenCodeTranscriptSemanticRowKind.Working
            ? row with { Kind = OpenCodeTranscriptSemanticRowKind.Ordinary }
            : row;

    internal static bool IsRealPrompt(OpenCodeTranscriptSemanticRow row)
    {
        if (row.Kind != OpenCodeTranscriptSemanticRowKind.Ordinary
            || row.Message.Role != OpenCodeMessageRole.User
            || row.Message.Parts.OfType<OpenCodeCompactionMessagePart>().Any())
        {
            return false;
        }

        return row.Message.Parts.OfType<OpenCodeFileMessagePart>().Any()
               || row.Message.Parts.OfType<OpenCodeTextMessagePart>().Any(IsRealPromptTextPart);
    }

    private static bool IsRealPromptTextPart(OpenCodeTextMessagePart part) =>
        !string.IsNullOrWhiteSpace(part.Text)
        && !part.IsSynthetic
        && !part.IsCompactionContinue
        && !part.IsCompactionReplay
        && (!part.Metadata.TryGetValue("source", out var source)
            || !string.Equals(source, "host_visible_context", StringComparison.Ordinal));

    internal static bool HasVisibleWork(OpenCodeMessage message) =>
        message.Parts.Any(static part => part switch
        {
            OpenCodeTextMessagePart text => !string.IsNullOrWhiteSpace(text.Text),
            OpenCodeReasoningMessagePart reasoning => !string.IsNullOrWhiteSpace(reasoning.Text),
            OpenCodeToolMessagePart => true,
            OpenCodeChildSessionMessagePart => true,
            OpenCodeFileMessagePart => true,
            OpenCodeCompactionMessagePart => true,
            _ => false,
        });

    private static string EncodeComponent(string value)
    {
        var encoded = Convert.ToBase64String(Encoding.UTF8.GetBytes(value)).TrimEnd('=');
        return encoded.Replace('+', '-').Replace('/', '_');
    }
}
