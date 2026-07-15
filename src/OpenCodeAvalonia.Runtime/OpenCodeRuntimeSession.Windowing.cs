using System.Collections.ObjectModel;
using System.Globalization;
using System.Text;
using System.Text.Json;
using OpenCodeAvalonia.Core;

namespace OpenCodeAvalonia.Runtime;

public sealed partial class OpenCodeRuntimeSession
{
    private const int TranscriptWindowDescriptorLimit = 512;
    private const int TranscriptWindowMessageLimit = 4_096;
    private const int TranscriptWindowPartLimit = 32_768;
    private const int TranscriptWindowTextLimit = 8_000_000;
    private const int TranscriptWindowBodyLimitBytes = 32 * 1024 * 1024;
    private const long TranscriptWindowNormalizedLimitBytes = 64L * 1024 * 1024;
    private const int TranscriptWindowIdentityLimit = 4_096;
    private const int TranscriptWindowSummaryLimit = 512;

    private async Task<LiveMessageSnapshot> LoadTranscriptWindowSnapshotAsync(CancellationToken cancellationToken)
    {
        await _transcriptWindowOperationLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            for (var attempt = 0; attempt < 3; attempt++)
            {
                var startedRevision = Interlocked.Read(ref _liveTranscriptRevision);
                var snapshot = await FetchTranscriptWindowSnapshotAsync(SessionId, cancellationToken).ConfigureAwait(false);
                if (Interlocked.Read(ref _liveTranscriptRevision) == startedRevision)
                {
                    return snapshot;
                }
            }

            return new LiveMessageSnapshot(
                Array.Empty<OpenCodeMessage>(),
                new Dictionary<string, List<string>>(StringComparer.Ordinal),
                TranscriptWindow with { Status = OpenCodeTranscriptWindowStatus.Stale });
        }
        finally
        {
            _transcriptWindowOperationLock.Release();
        }
    }

    private async Task<LiveMessageSnapshot> FetchTranscriptWindowSnapshotAsync(string expectedSessionId, CancellationToken cancellationToken)
    {
        using var document = await SendAndReadBoundedDocumentAsync(
            HttpMethod.Get,
            $"/session/{Uri.EscapeDataString(expectedSessionId)}/transcript_window",
            TranscriptWindowBodyLimitBytes,
            null,
            cancellationToken).ConfigureAwait(false);
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object)
        {
            throw new InvalidDataException("OpenCode transcript window response must be an object.");
        }

        var status = ParseTranscriptWindowStatus(GetOptionalString(root, "status"));
        var responseSessionId = RequireBoundedIdentity(GetOptionalString(root, "sessionID") ?? GetOptionalString(root, "sessionId"), "session ID");
        if (!string.Equals(responseSessionId, expectedSessionId, StringComparison.Ordinal))
        {
            throw new InvalidDataException("OpenCode transcript window returned a different session identity.");
        }

        var sourceGeneration = GetOptionalString(root, "sourceGeneration");
        var windowRevision = GetOptionalString(root, "windowRevision");
        var tailStartId = GetOptionalString(root, "tailStartID") ?? GetOptionalString(root, "tailStartId");
        ValidateOptionalIdentity(sourceGeneration, "source generation");
        ValidateOptionalIdentity(windowRevision, "window revision");
        ValidateOptionalIdentity(tailStartId, "tail start ID");

        var descriptors = ParseArchiveDescriptors(root);
        var messages = new List<OpenCodeMessage>();
        var partIdsByMessageId = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        var partCount = 0;
        var tailTextUnits = 2;
        var tailBytes = 2;
        if (root.TryGetProperty("tail", out var tail) && tail.ValueKind == JsonValueKind.Array)
        {
            var tailRaw = tail.GetRawText();
            tailTextUnits = tailRaw.Length;
            tailBytes = Encoding.UTF8.GetByteCount(tailRaw);
            if (tail.GetArrayLength() > TranscriptWindowMessageLimit)
            {
                throw new InvalidDataException("OpenCode transcript window exceeds the safe message limit.");
            }

            foreach (var item in tail.EnumerateArray())
            {
                var parsed = ParseMessageWithPartIds(item);
                ValidateOptionalIdentity(parsed.Message.Id, "message ID");
                messages.Add(parsed.Message);
                partIdsByMessageId[parsed.Message.Id] = parsed.PartIds.ToList();
                var rawPartCount = item.TryGetProperty("parts", out var rawParts) && rawParts.ValueKind == JsonValueKind.Array
                    ? rawParts.GetArrayLength()
                    : 0;
                partCount = checked(partCount + rawPartCount);
                if (partCount > TranscriptWindowPartLimit)
                {
                    throw new InvalidDataException("OpenCode transcript window exceeds the safe part limit.");
                }
            }
        }

        if (status != OpenCodeTranscriptWindowStatus.Complete && (descriptors.Count > 0 || messages.Count > 0))
        {
            throw new InvalidDataException("Incomplete OpenCode transcript windows must not contain transcript bodies.");
        }

        var counts = ParseTranscriptWindowCounts(root);
        var rawTextUnits = root.GetRawText().Length;
        var rawBytes = Encoding.UTF8.GetByteCount(root.GetRawText());
        if (rawTextUnits > TranscriptWindowTextLimit || rawBytes > TranscriptWindowBodyLimitBytes)
        {
            throw new InvalidDataException("OpenCode transcript window exceeds the safe text or body limit.");
        }

        if (counts.DescriptorCount != descriptors.Count
            || counts.MessageCount != messages.Count
            || counts.PartCount != partCount
            || counts.TextCodeUnits != tailTextUnits
            || counts.DecodedBytes != tailBytes)
        {
            throw new InvalidDataException("OpenCode transcript window counts did not match the received body.");
        }

        var normalizedEstimate = rawBytes * 2L + messages.Count * 512L + partCount * 256L;
        if (normalizedEstimate > TranscriptWindowNormalizedLimitBytes)
        {
            throw new InvalidDataException("OpenCode transcript window exceeds the safe normalized-memory limit.");
        }

        if (status == OpenCodeTranscriptWindowStatus.Complete
            && (string.IsNullOrWhiteSpace(sourceGeneration) || string.IsNullOrWhiteSpace(windowRevision)))
        {
            throw new InvalidDataException("Complete OpenCode transcript windows require source and revision fences.");
        }

        var window = new OpenCodeTranscriptWindow(
            status,
            responseSessionId,
            sourceGeneration,
            windowRevision,
            tailStartId,
            descriptors,
            messages.ToReadOnly(),
            counts);
        return new LiveMessageSnapshot(messages.ToReadOnly(), partIdsByMessageId, window);
    }

    private static IReadOnlyList<OpenCodeCompactionArchiveDescriptor> ParseArchiveDescriptors(JsonElement root)
    {
        if (!root.TryGetProperty("archiveDescriptors", out var descriptorsElement)
            || descriptorsElement.ValueKind != JsonValueKind.Array)
        {
            return Array.Empty<OpenCodeCompactionArchiveDescriptor>();
        }

        if (descriptorsElement.GetArrayLength() > TranscriptWindowDescriptorLimit)
        {
            throw new InvalidDataException("OpenCode transcript window exceeds the safe descriptor limit.");
        }

        var descriptors = new List<OpenCodeCompactionArchiveDescriptor>(descriptorsElement.GetArrayLength());
        foreach (var item in descriptorsElement.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Object)
            {
                throw new InvalidDataException("OpenCode transcript archive descriptor must be an object.");
            }

            var summary = GetOptionalString(item, "summaryPreview") ?? string.Empty;
            if (summary.Length > TranscriptWindowSummaryLimit)
            {
                throw new InvalidDataException("OpenCode transcript archive summary exceeds the safe preview limit.");
            }

            descriptors.Add(new OpenCodeCompactionArchiveDescriptor(
                RequireBoundedIdentity(GetOptionalString(item, "archiveID") ?? GetOptionalString(item, "archiveId"), "archive ID"),
                RequireBoundedIdentity(GetOptionalString(item, "archiveRevision"), "archive revision"),
                RequireBoundedIdentity(GetOptionalString(item, "markerID") ?? GetOptionalString(item, "markerId"), "marker ID"),
                ValidateOptionalIdentity(GetOptionalString(item, "tailStartID") ?? GetOptionalString(item, "tailStartId"), "tail start ID"),
                RequireBoundedIdentity(GetOptionalString(item, "sourceMessageID") ?? GetOptionalString(item, "sourceMessageId"), "source message ID"),
                summary,
                RequireNonNegativeInt(item, "messageCount"),
                RequireNonNegativeInt(item, "partCount"),
                RequireNonNegativeInt(item, "textUnits"),
                RequireNonNegativeInt(item, "decodedBytes")));
        }

        return new ReadOnlyCollection<OpenCodeCompactionArchiveDescriptor>(descriptors);
    }

    private static OpenCodeTranscriptWindowCounts ParseTranscriptWindowCounts(JsonElement root)
    {
        if (!root.TryGetProperty("counts", out var counts) || counts.ValueKind != JsonValueKind.Object)
        {
            throw new InvalidDataException("OpenCode transcript window omitted declared counts.");
        }

        return new OpenCodeTranscriptWindowCounts(
            RequireNonNegativeInt(counts, "descriptors"),
            RequireNonNegativeInt(counts, "messages"),
            RequireNonNegativeInt(counts, "parts"),
            RequireNonNegativeInt(counts, "textUnits"),
            RequireNonNegativeInt(counts, "decodedBytes"));
    }

    private static int RequireNonNegativeInt(JsonElement element, string propertyName)
    {
        if (!element.TryGetProperty(propertyName, out var value)
            || value.ValueKind != JsonValueKind.Number
            || !value.TryGetInt32(out var parsed)
            || parsed < 0)
        {
            throw new InvalidDataException(string.Format(CultureInfo.InvariantCulture, "OpenCode transcript field '{0}' is invalid.", propertyName));
        }

        return parsed;
    }

    private static OpenCodeTranscriptWindowStatus ParseTranscriptWindowStatus(string? value)
    {
        return value switch
        {
            "complete" => OpenCodeTranscriptWindowStatus.Complete,
            "index_required" => OpenCodeTranscriptWindowStatus.IndexRequired,
            "indexing" => OpenCodeTranscriptWindowStatus.Indexing,
            "index_failed" => OpenCodeTranscriptWindowStatus.IndexFailed,
            "stale" => OpenCodeTranscriptWindowStatus.Stale,
            "revert_unrepresentable" => OpenCodeTranscriptWindowStatus.RevertUnrepresentable,
            "too_large" => OpenCodeTranscriptWindowStatus.TooLarge,
            _ => throw new InvalidDataException("OpenCode transcript window returned an unknown status."),
        };
    }

    private static string RequireBoundedIdentity(string? value, string name)
    {
        return ValidateOptionalIdentity(value, name)
               ?? throw new InvalidDataException(string.Format(CultureInfo.InvariantCulture, "OpenCode transcript window omitted {0}.", name));
    }

    private static string? ValidateOptionalIdentity(string? value, string name)
    {
        if (value is null)
        {
            return null;
        }

        if (string.IsNullOrWhiteSpace(value) || value.Length > TranscriptWindowIdentityLimit)
        {
            throw new InvalidDataException(string.Format(CultureInfo.InvariantCulture, "OpenCode transcript {0} is invalid.", name));
        }

        return value;
    }
}
