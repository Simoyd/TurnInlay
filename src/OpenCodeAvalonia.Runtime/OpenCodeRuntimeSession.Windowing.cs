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
    private const int TranscriptWindowTextLimit = 80_000_000;
    private const int TranscriptWindowBodyLimitBytes = 80 * 1024 * 1024;
    private const long TranscriptWindowNormalizedLimitBytes = 192L * 1024 * 1024;
    private const int TranscriptWindowIdentityLimit = 4_096;
    private const int TranscriptWindowSummaryLimit = 512;
    private const int TranscriptWindowDescriptorBodyLimitBytes = 2 * 1024 * 1024;
    private static readonly TimeSpan TranscriptWindowOperationTimeout = TimeSpan.FromSeconds(30);

    private async Task<LiveMessageSnapshot> LoadTranscriptWindowSnapshotAsync(CancellationToken cancellationToken)
    {
        return await LoadTranscriptWindowSnapshotAsync(SessionId, cancellationToken).ConfigureAwait(false);
    }

    private async Task<LiveMessageSnapshot> LoadTranscriptWindowSnapshotAsync(
        string expectedSessionId,
        CancellationToken cancellationToken)
    {
        using var operationCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _disposeCts.Token);
        operationCts.CancelAfter(TranscriptWindowOperationTimeout);
        await _transcriptWindowOperationLock.WaitAsync(operationCts.Token).ConfigureAwait(false);
        try
        {
            for (var attempt = 0; attempt < 3; attempt++)
            {
                var startedRevision = Interlocked.Read(ref _liveTranscriptRevision);
                CurrentCompactionIncident?.Record("runtime.window", "attempt-started", new Dictionary<string, object?>
                {
                    ["attempt"] = attempt + 1,
                    ["liveRevision"] = startedRevision,
                });
                var snapshot = await FetchTranscriptWindowSnapshotAsync(expectedSessionId, operationCts.Token).ConfigureAwait(false);
                var completedRevision = Interlocked.Read(ref _liveTranscriptRevision);
                CurrentCompactionIncident?.Record("runtime.window", "attempt-returned", new Dictionary<string, object?>
                {
                    ["attempt"] = attempt + 1,
                    ["status"] = snapshot.Window?.Status ?? OpenCodeTranscriptWindowStatus.Stale,
                    ["descriptors"] = snapshot.Window?.ArchiveDescriptors.Count ?? 0,
                    ["messages"] = snapshot.Messages.Count,
                    ["revisionChanged"] = completedRevision != startedRevision,
                });
                if (completedRevision == startedRevision)
                {
                    CurrentCompactionIncident?.Record("runtime.window", "attempt-accepted", new Dictionary<string, object?>
                    {
                        ["attempt"] = attempt + 1,
                    });
                    return snapshot;
                }

                CurrentCompactionIncident?.Record("runtime.window", "attempt-retried", new Dictionary<string, object?>
                {
                    ["attempt"] = attempt + 1,
                    ["reason"] = "live-revision-changed",
                });
            }

            CurrentCompactionIncident?.Record("runtime.window", "downgraded", new Dictionary<string, object?>
            {
                ["reason"] = "retry-exhausted",
                ["attempts"] = 3,
            });
            return new LiveMessageSnapshot(
                Array.Empty<OpenCodeMessage>(),
                new Dictionary<string, List<string>>(StringComparer.Ordinal),
                TranscriptWindow with { Status = OpenCodeTranscriptWindowStatus.Stale },
                Array.Empty<OpenCodeTranscriptWorkBoundary>());
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested
                                                 && !_disposeCts.IsCancellationRequested
                                                 && operationCts.IsCancellationRequested)
        {
            throw new TimeoutException("OpenCode transcript window loading exceeded the 30 second safety deadline.");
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
                foreach (var partId in parsed.PartIds)
                {
                    _ = RequireBoundedIdentity(partId, "part ID");
                }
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
        var turnFacts = PreflightTurnFacts(root);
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
            || counts.DecodedBytes != tailBytes
            || counts.TurnCount != turnFacts.TurnCount
            || counts.TurnIdentityCount != turnFacts.IdentityCount
            || counts.TurnTextCodeUnits != turnFacts.TextCodeUnits
            || counts.TurnDecodedBytes != turnFacts.DecodedBytes)
        {
            throw new InvalidDataException(string.Format(
                CultureInfo.InvariantCulture,
                "OpenCode transcript window counts did not match the received body. descriptors={0}/{1}; messages={2}/{3}; parts={4}/{5}; tailTextUnits={6}/{7}; tailBytes={8}/{9}; turns={10}/{11}; turnIdentities={12}/{13}; turnTextUnits={14}/{15}; turnBytes={16}/{17}.",
                counts.DescriptorCount,
                descriptors.Count,
                counts.MessageCount,
                messages.Count,
                counts.PartCount,
                partCount,
                counts.TextCodeUnits,
                tailTextUnits,
                counts.DecodedBytes,
                tailBytes,
                counts.TurnCount,
                turnFacts.TurnCount,
                counts.TurnIdentityCount,
                turnFacts.IdentityCount,
                counts.TurnTextCodeUnits,
                turnFacts.TextCodeUnits,
                counts.TurnDecodedBytes,
                turnFacts.DecodedBytes));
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

        var workBoundaryFactsValid = TryParseAuthoritativeWorkBoundaries(root, messages, out var workBoundaries);
        RecordDiagnosticEvent(
            "transcript-window",
            null,
            true,
            workBoundaryFactsValid
                ? $"loaded:{workBoundaries.Count.ToString(CultureInfo.InvariantCulture)}"
                : "facts-invalid",
            null,
            null,
            null,
            null);

        var window = new OpenCodeTranscriptWindow(
            status,
            responseSessionId,
            sourceGeneration,
            windowRevision,
            tailStartId,
            descriptors,
            messages.ToReadOnly(),
            counts);
        return new LiveMessageSnapshot(messages.ToReadOnly(), partIdsByMessageId, window, workBoundaries, workBoundaryFactsValid);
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
        var descriptorBytes = 2;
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

            descriptorBytes = checked(descriptorBytes + Encoding.UTF8.GetByteCount(item.GetRawText()) + (descriptors.Count == 0 ? 0 : 1));
            if (descriptorBytes > TranscriptWindowDescriptorBodyLimitBytes)
            {
                throw new InvalidDataException("OpenCode transcript archive descriptors exceed the safe body limit.");
            }

            var descriptor = new OpenCodeCompactionArchiveDescriptor(
                RequireBoundedIdentity(GetOptionalString(item, "archiveID") ?? GetOptionalString(item, "archiveId"), "archive ID"),
                RequireBoundedIdentity(GetOptionalString(item, "archiveRevision"), "archive revision"),
                RequireBoundedIdentity(GetOptionalString(item, "markerID") ?? GetOptionalString(item, "markerId"), "marker ID"),
                ValidateOptionalIdentity(GetOptionalString(item, "tailStartID") ?? GetOptionalString(item, "tailStartId"), "tail start ID"),
                RequireBoundedIdentity(GetOptionalString(item, "sourceMessageID") ?? GetOptionalString(item, "sourceMessageId"), "source message ID"),
                RequireBoundedIdentity(GetOptionalString(item, "summaryMessageID") ?? GetOptionalString(item, "summaryMessageId"), "summary message ID"),
                summary,
                RequireNonNegativeInt(item, "messageCount"),
                RequireNonNegativeInt(item, "partCount"),
                RequireNonNegativeInt(item, "textUnits"),
                RequireNonNegativeInt(item, "decodedBytes"))
            {
                PrecedingSummaryMessageId = descriptors.Count > 0 ? descriptors[^1].SummaryMessageId : null,
                PrecedingSummaryMarkerId = descriptors.Count > 0 ? descriptors[^1].MarkerId : null,
            };
            if (descriptor.MessageCount > TranscriptWindowMessageLimit
                || descriptor.PartCount > TranscriptWindowPartLimit
                || descriptor.TextCodeUnits > TranscriptWindowTextLimit
                || descriptor.DecodedBytes > TranscriptWindowBodyLimitBytes)
            {
                throw new InvalidDataException("OpenCode transcript archive descriptor exceeds the safe archive limits.");
            }

            descriptors.Add(descriptor);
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
            RequireNonNegativeInt(counts, "decodedBytes"))
        {
            TurnCount = RequireNonNegativeInt(counts, "turns"),
            TurnIdentityCount = RequireNonNegativeInt(counts, "turnIdentities"),
            TurnTextCodeUnits = RequireNonNegativeInt(counts, "turnTextUnits"),
            TurnDecodedBytes = RequireNonNegativeInt(counts, "turnDecodedBytes"),
        };
    }

    private static TurnFactCounts PreflightTurnFacts(JsonElement root)
    {
        if (!root.TryGetProperty("turns", out var turns) || turns.ValueKind != JsonValueKind.Array)
        {
            throw new InvalidDataException("OpenCode transcript window omitted bounded turn facts.");
        }

        if (turns.GetArrayLength() > TranscriptWindowMessageLimit)
        {
            throw new InvalidDataException("OpenCode transcript window exceeds the safe turn limit.");
        }

        var identities = 0;
        foreach (var turn in turns.EnumerateArray())
        {
            if (turn.ValueKind != JsonValueKind.Object)
            {
                throw new InvalidDataException("OpenCode transcript turn must be an object.");
            }

            identities = checked(identities + ValidateRequiredTurnIdentity(turn, "id") + ValidateRequiredTurnIdentity(turn, "startMessageID"));
            identities = checked(identities + ValidateOptionalTurnIdentityArray(turn, "messageIDs"));
            identities = checked(identities + ValidateTurnIdentityArray(turn, "intermediateMessageIDs"));
            identities = checked(identities + ValidateTurnIdentityArray(turn, "compactionBoundaryMessageIDs"));
            identities = checked(identities + ValidateOptionalTurnIdentity(turn, "finalOutputMessageID"));
            if (turn.TryGetProperty("compaction", out var compaction) && compaction.ValueKind == JsonValueKind.Object)
            {
                identities = checked(identities + ValidateRequiredTurnIdentity(compaction, "compactionMessageID"));
                identities = checked(identities + ValidateRequiredTurnIdentity(compaction, "summaryMessageID"));
                var preview = GetOptionalString(compaction, "summaryPreview");
                if (preview is null || preview.Length > TranscriptWindowSummaryLimit)
                {
                    throw new InvalidDataException("OpenCode transcript compaction preview is invalid.");
                }

                identities = checked(identities + ValidateTurnIdentityArray(compaction, "preCompactionMessageIDs"));
                identities = checked(identities + ValidateTurnIdentityArray(compaction, "postCompactionMessageIDs"));
                identities = checked(identities + ValidateTurnIdentityArray(compaction, "syntheticPromptMessageIDs"));
                identities = checked(identities + ValidateTurnIdentityArray(compaction, "replayPromptMessageIDs"));
                identities = checked(identities + ValidateOptionalTurnIdentity(compaction, "recallMarkerID"));
                identities = checked(identities + ValidateOptionalTurnIdentity(compaction, "recallTailStartMessageID"));
            }

            if (identities > TranscriptWindowPartLimit)
            {
                throw new InvalidDataException("OpenCode transcript window exceeds the safe turn identity limit.");
            }
        }

        var raw = turns.GetRawText();
        return new TurnFactCounts(turns.GetArrayLength(), identities, raw.Length, Encoding.UTF8.GetByteCount(raw));
    }

    private static int ValidateRequiredTurnIdentity(JsonElement element, string propertyName)
    {
        _ = RequireBoundedIdentity(GetOptionalString(element, propertyName), propertyName);
        return 1;
    }

    private static int ValidateOptionalTurnIdentity(JsonElement element, string propertyName)
    {
        if (!element.TryGetProperty(propertyName, out var value))
        {
            return 0;
        }

        if (value.ValueKind == JsonValueKind.Null)
        {
            return 0;
        }

        if (value.ValueKind != JsonValueKind.String)
        {
            throw new InvalidDataException($"OpenCode transcript turn field '{propertyName}' is invalid.");
        }

        _ = RequireBoundedIdentity(value.GetString(), propertyName);
        return 1;
    }

    private static int ValidateTurnIdentityArray(JsonElement element, string propertyName)
    {
        if (!element.TryGetProperty(propertyName, out var values) || values.ValueKind != JsonValueKind.Array)
        {
            throw new InvalidDataException($"OpenCode transcript turn field '{propertyName}' is invalid.");
        }

        if (values.GetArrayLength() > TranscriptWindowPartLimit)
        {
            throw new InvalidDataException("OpenCode transcript turn identity array exceeds the safe limit.");
        }

        foreach (var value in values.EnumerateArray())
        {
            if (value.ValueKind != JsonValueKind.String)
            {
                throw new InvalidDataException($"OpenCode transcript turn field '{propertyName}' is invalid.");
            }

            _ = RequireBoundedIdentity(value.GetString(), propertyName);
        }

        return values.GetArrayLength();
    }

    private static int ValidateOptionalTurnIdentityArray(JsonElement element, string propertyName)
    {
        return element.TryGetProperty(propertyName, out _)
            ? ValidateTurnIdentityArray(element, propertyName)
            : 0;
    }

    private readonly record struct TurnFactCounts(int TurnCount, int IdentityCount, int TextCodeUnits, int DecodedBytes);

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

    private void PublishBoundedStaleLiveTranscriptWindow()
    {
        var partCount = 0;
        foreach (var message in _liveMessages)
        {
            partCount = checked(partCount + message.Parts.Count);
        }

        var encoded = JsonSerializer.Serialize(_liveMessages);
        var decodedBytes = Encoding.UTF8.GetByteCount(encoded);
        var normalizedEstimate = decodedBytes * 2L + _liveMessages.Count * 512L + partCount * 256L;
        if (_liveMessages.Count > TranscriptWindowMessageLimit
            || partCount > TranscriptWindowPartLimit
            || encoded.Length > TranscriptWindowTextLimit
            || decodedBytes > TranscriptWindowBodyLimitBytes
            || normalizedEstimate > TranscriptWindowNormalizedLimitBytes)
        {
            _liveMessages = Array.Empty<OpenCodeMessage>();
            _livePartIdsByMessageId.Clear();
            TranscriptWindow = OpenCodeTranscriptWindow.Empty(SessionId, OpenCodeTranscriptWindowStatus.TooLarge);
            throw new InvalidDataException("OpenCode live transcript exceeded the safe current-tail limit.");
        }

        TranscriptWindow = TranscriptWindow with
        {
            Status = OpenCodeTranscriptWindowStatus.Stale,
            Tail = _liveMessages,
            Counts = new OpenCodeTranscriptWindowCounts(
                TranscriptWindow.ArchiveDescriptors.Count,
                _liveMessages.Count,
                partCount,
                encoded.Length,
                decodedBytes),
        };
    }

    private static bool FitsBoundedLiveTail(IReadOnlyList<OpenCodeMessage> messages)
    {
        if (messages.Count > TranscriptWindowMessageLimit)
        {
            return false;
        }

        var partCount = 0;
        long estimatedBytes = 2;
        foreach (var message in messages)
        {
            partCount = checked(partCount + message.Parts.Count);
            if (partCount > TranscriptWindowPartLimit)
            {
                return false;
            }

            estimatedBytes = checked(estimatedBytes + 512L + EstimateStringBytes(message.Id));
            foreach (var part in message.Parts)
            {
                estimatedBytes = checked(estimatedBytes + 256L + EstimatePartBytes(part));
            }

            if (estimatedBytes > TranscriptWindowBodyLimitBytes)
            {
                return false;
            }
        }

        return estimatedBytes * 2L + messages.Count * 512L + partCount * 256L <= TranscriptWindowNormalizedLimitBytes;
    }

    private static long EstimatePartBytes(OpenCodeMessagePart part)
    {
        return part switch
        {
            OpenCodeTextMessagePart text => EstimateStringBytes(text.Text)
                                                + text.Metadata.Sum(static pair => EstimateStringBytes(pair.Key) + EstimateStringBytes(pair.Value)),
            OpenCodeReasoningMessagePart reasoning => EstimateStringBytes(reasoning.Text),
            OpenCodeCompactionMessagePart compaction => EstimateStringBytes(compaction.MarkerId) + EstimateStringBytes(compaction.TailStartMessageId),
            OpenCodeFileMessagePart file => EstimateStringBytes(file.Target) + EstimateStringBytes(file.MimeType) + EstimateStringBytes(file.FileName),
            OpenCodeToolMessagePart tool => EstimateStringBytes(tool.CallId)
                                                + EstimateStringBytes(tool.ToolName)
                                                + EstimateStringBytes(tool.Title)
                                                + EstimateStringBytes(tool.Summary)
                                                + EstimateStringBytes(tool.ErrorText)
                                                + EstimateStringBytes(tool.Input)
                                                + tool.Details.Sum(static pair => EstimateStringBytes(pair.Key) + EstimateStringBytes(pair.Value)),
            OpenCodeChildSessionMessagePart child => EstimateStringBytes(child.Reference.SessionId)
                                                      + EstimateStringBytes(child.Reference.ParentSessionId)
                                                      + EstimateStringBytes(child.Reference.Title),
            _ => 0,
        };
    }

    private static long EstimateStringBytes(string? value)
    {
        return value is null ? 0 : checked((long)value.Length * 4L + 8L);
    }
}
