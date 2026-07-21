using System.Collections.ObjectModel;
using System.Globalization;
using System.Text;
using System.Text.Json;
using OpenCodeAvalonia.Core;

namespace OpenCodeAvalonia.Runtime;

public sealed partial class OpenCodeRuntimeSession
{
    private static UpstreamSessionInfo ParseSessionInfo(JsonElement info)
    {
        Uri? shareUri = null;
        if (info.TryGetProperty("share", out var share)
            && share.ValueKind == JsonValueKind.Object
            && Uri.TryCreate(GetOptionalString(share, "url"), UriKind.Absolute, out var parsedShareUri))
        {
            shareUri = parsedShareUri;
        }

        var revertMessageId = info.TryGetProperty("revert", out var revert) && revert.ValueKind == JsonValueKind.Object
            ? GetOptionalString(revert, "messageID") ?? GetOptionalString(revert, "messageId")
            : null;

        return new UpstreamSessionInfo(
            GetOptionalString(info, "id") ?? throw new InvalidOperationException("OpenCode did not return a session id."),
            NormalizeUpstreamSessionTitle(GetOptionalString(info, "title")),
            shareUri,
            revertMessageId,
            GetOptionalString(info, "directory")
            ?? GetOptionalString(info, "workspace")
            ?? GetOptionalString(info, "workspacePath"));
    }

    private static string? NormalizeUpstreamSessionTitle(string? title)
    {
        if (string.IsNullOrWhiteSpace(title))
        {
            return null;
        }

        var trimmed = title.Trim();
        var match = DefaultSessionTitlePattern.Match(trimmed);
        return match.Success ? match.Groups[1].Value : trimmed;
    }

    private static bool TryParseUpstreamStatusFromProperties(JsonElement properties, out UpstreamSessionStatus status)
    {
        status = IdleStatus;
        return properties.TryGetProperty("status", out var statusElement)
               && TryParseUpstreamStatus(statusElement, out status);
    }

    private static bool TryParseUpstreamStatus(JsonElement statusElement, out UpstreamSessionStatus status)
    {
        status = IdleStatus;
        if (statusElement.ValueKind != JsonValueKind.Object
            || !statusElement.TryGetProperty("type", out var typeProperty)
            || typeProperty.ValueKind != JsonValueKind.String)
        {
            return false;
        }

        var type = typeProperty.GetString();
        if (string.IsNullOrWhiteSpace(type))
        {
            return false;
        }

        status = new UpstreamSessionStatus(
            type,
            statusElement.TryGetProperty("attempt", out var attempt) && attempt.ValueKind == JsonValueKind.Number
                ? attempt.GetInt32()
                : null,
            statusElement.TryGetProperty("message", out var message) && message.ValueKind == JsonValueKind.String
                ? message.GetString()
                : null);
        return true;
    }

    private static OpenCodeTodoItem ParseTodoItem(JsonElement item)
    {
        var rawStatus = GetOptionalString(item, "status");
        var rawPriority = GetOptionalString(item, "priority");
        return new OpenCodeTodoItem(
            GetOptionalString(item, "content") ?? string.Empty,
            ParseTodoStatus(rawStatus),
            ParseTodoPriority(rawPriority))
        {
            RawStatus = rawStatus,
            RawPriority = rawPriority,
        };
    }

    private static OpenCodeTodoStatus ParseTodoStatus(string? status)
    {
        return NormalizeToken(status) switch
        {
            "pending" or "todo" or "open" => OpenCodeTodoStatus.Pending,
            "inprogress" or "running" or "active" or "doing" => OpenCodeTodoStatus.InProgress,
            "completed" or "complete" or "done" => OpenCodeTodoStatus.Completed,
            "cancelled" or "canceled" or "skipped" => OpenCodeTodoStatus.Cancelled,
            "failed" or "error" => OpenCodeTodoStatus.Failed,
            _ => OpenCodeTodoStatus.Unknown,
        };
    }

    private static OpenCodeTodoPriority ParseTodoPriority(string? priority)
    {
        return NormalizeToken(priority) switch
        {
            "low" => OpenCodeTodoPriority.Low,
            "medium" or "normal" => OpenCodeTodoPriority.Medium,
            "high" or "urgent" => OpenCodeTodoPriority.High,
            _ => OpenCodeTodoPriority.Unknown,
        };
    }

    private static string NormalizeToken(string? value)
    {
        return string.IsNullOrWhiteSpace(value)
            ? string.Empty
            : value.Trim()
                .Replace("-", string.Empty, StringComparison.Ordinal)
                .Replace("_", string.Empty, StringComparison.Ordinal)
                .Replace(" ", string.Empty, StringComparison.Ordinal)
                .ToLowerInvariant();
    }

    private static OpenCodeAgentOption? ParseAgentOption(JsonElement agent)
    {
        var name = GetOptionalString(agent, "name");
        if (string.IsNullOrWhiteSpace(name))
        {
            return null;
        }

        return new OpenCodeAgentOption(
            name,
            GetOptionalString(agent, "description"),
            ParseAgentMode(GetOptionalString(agent, "mode")),
            GetOptionalBoolean(agent, "native") ?? false,
            GetOptionalBoolean(agent, "hidden") ?? false)
        {
            Color = GetOptionalString(agent, "color"),
            DefaultModel = TryParseAgentDefaultModel(agent, out var model) ? model : null,
            DefaultVariant = GetOptionalString(agent, "variant"),
        };
    }

    private static OpenCodeCommandOption? ParseCommandOption(JsonElement command)
    {
        var name = GetOptionalString(command, "name");
        if (string.IsNullOrWhiteSpace(name))
        {
            return null;
        }

        return new OpenCodeCommandOption(
            name,
            GetOptionalString(command, "description"),
            ParseCommandSource(GetOptionalString(command, "source")))
        {
            Agent = GetOptionalString(command, "agent"),
            Model = GetOptionalString(command, "model"),
            RunsAsSubtask = GetOptionalBoolean(command, "subtask"),
            Hints = command.TryGetProperty("hints", out var hints) && hints.ValueKind == JsonValueKind.Array
                ? hints.EnumerateArray().Select(value => value.GetString()).Where(value => !string.IsNullOrWhiteSpace(value)).Select(value => value!).ToReadOnly()
                : Array.Empty<string>(),
            DisabledReason = GetOptionalString(command, "disabledReason")
                ?? GetOptionalString(command, "disabled_reason")
                ?? (GetOptionalBoolean(command, "disabled") == true ? "Disabled by the runtime." : null),
        };
    }

    private static IReadOnlyList<OpenCodeFileMentionOption> ParseFileMentionOptions(JsonElement root)
    {
        if (root.ValueKind == JsonValueKind.Object && root.TryGetProperty("files", out var files))
        {
            return ParseFileMentionOptions(files);
        }

        if (root.ValueKind != JsonValueKind.Array)
        {
            return Array.Empty<OpenCodeFileMentionOption>();
        }

        return root.EnumerateArray()
            .Select(ParseFileMentionOption)
            .Where(option => option is not null)
            .Select(option => option!)
            .ToReadOnly();
    }

    private static OpenCodeFileMentionOption? ParseFileMentionOption(JsonElement item)
    {
        if (item.ValueKind == JsonValueKind.String)
        {
            var path = item.GetString();
            return string.IsNullOrWhiteSpace(path)
                ? null
                : new OpenCodeFileMentionOption(path, path, path.EndsWith("/", StringComparison.Ordinal) || path.EndsWith("\\", StringComparison.Ordinal));
        }

        if (item.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        var filePath = ReadFilePathSource(item, out var hasPath, out var malformedPath);
        if (malformedPath)
        {
            return null;
        }

        if (!hasPath)
        {
            filePath = GetOptionalString(item, "name");
        }

        if (string.IsNullOrWhiteSpace(filePath))
        {
            return null;
        }

        var kind = GetOptionalString(item, "type") ?? GetOptionalString(item, "kind");
        var directory = string.Equals(kind, "directory", StringComparison.OrdinalIgnoreCase)
                        || filePath.EndsWith("/", StringComparison.Ordinal)
                        || filePath.EndsWith("\\", StringComparison.Ordinal);
        return new OpenCodeFileMentionOption(filePath, GetOptionalString(item, "display") ?? filePath, directory);
    }

    private static IReadOnlyList<OpenCodeSessionReference> ParseSessionReferences(
        JsonElement root,
        string? parentSessionId,
        string? sourceMessageId,
        string? sourceToolCallId,
        string? normalizedWorkspacePath = null,
        OpenCodeWorkspaceIdentityComparer? workspaceIdentityComparer = null,
        bool exactWorkspacePath = false)
    {
        var items = root;
        if (root.ValueKind == JsonValueKind.Object
            && TryGetSingleProperty(root, "children", out var children, out var duplicateChildren)
            && !duplicateChildren)
        {
            items = children;
        }
        if (items.ValueKind != JsonValueKind.Array)
        {
            return Array.Empty<OpenCodeSessionReference>();
        }

        var parsed = items.EnumerateArray()
            .Where(item => IsExplicitWorkspaceMatch(item, normalizedWorkspacePath, workspaceIdentityComparer, exactWorkspacePath))
            .Select(item => ParseSessionReference(item, parentSessionId, sourceMessageId, sourceToolCallId))
            .Where(reference => reference is not null)
            .Select(reference => reference!)
            .ToArray();
        var duplicateSessionIds = parsed
            .Where(static reference => !string.IsNullOrWhiteSpace(reference.SessionId))
            .GroupBy(static reference => reference.SessionId.Trim(), StringComparer.Ordinal)
            .Where(static group => group.Count() > 1)
            .Select(static group => group.Key)
            .ToHashSet(StringComparer.Ordinal);
        return parsed
            .Select(reference => duplicateSessionIds.Contains(reference.SessionId.Trim())
                ? reference with { TaskOrigin = null, TaskOriginAmbiguous = true }
                : reference)
            .ToReadOnly();
    }

    private static OpenCodeSessionReference? ParseSessionReference(
        JsonElement item,
        string? parentSessionId,
        string? sourceMessageId,
        string? sourceToolCallId)
    {
        if (item.ValueKind == JsonValueKind.String)
        {
            var stringId = item.GetString();
            return string.IsNullOrWhiteSpace(stringId)
                ? null
                : new OpenCodeSessionReference(stringId, parentSessionId, null, null, null, null, sourceMessageId, sourceToolCallId);
        }

        if (item.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        var id = GetOptionalString(item, "id")
                 ?? GetOptionalString(item, "sessionID")
                 ?? GetOptionalString(item, "sessionId");
        if (string.IsNullOrWhiteSpace(id))
        {
            return null;
        }

        var taskOriginState = ParseExactTaskOrigin(item, id, parentSessionId, out var exactTaskOrigin);
        var hasExactTaskOrigin = taskOriginState == ExactTaskOriginParseState.Valid;
        var allowTopLevelSourceFields = !string.IsNullOrWhiteSpace(sourceMessageId)
            || !string.IsNullOrWhiteSpace(sourceToolCallId);
        var resolvedParentSessionId = GetOptionalString(item, "parentID")
            ?? GetOptionalString(item, "parentId")
            ?? GetOptionalString(item, "parentSessionID")
            ?? GetOptionalString(item, "parentSessionId")
            ?? (hasExactTaskOrigin ? exactTaskOrigin.ParentSessionId : null)
            ?? parentSessionId;
        var resolvedSourceMessageId = hasExactTaskOrigin
            ? exactTaskOrigin.SourceMessageId
            : allowTopLevelSourceFields
                ? GetOptionalString(item, "messageID") ?? GetOptionalString(item, "sourceMessageID") ?? sourceMessageId
                : sourceMessageId;
        var resolvedSourceToolCallId = hasExactTaskOrigin
            ? exactTaskOrigin.SourceToolCallId
            : allowTopLevelSourceFields
                ? GetOptionalString(item, "callID") ?? GetOptionalString(item, "toolCallID") ?? sourceToolCallId
                : sourceToolCallId;

        return new OpenCodeSessionReference(
            id,
            resolvedParentSessionId,
            NormalizeUpstreamSessionTitle(GetOptionalString(item, "title")),
            GetOptionalString(item, "description") ?? GetOptionalString(item, "summary"),
            GetOptionalString(item, "agent"),
            ParseModel(item),
            resolvedSourceMessageId,
            resolvedSourceToolCallId)
        {
            TaskOrigin = hasExactTaskOrigin
                ? new OpenCodeTaskOrigin(
                    exactTaskOrigin.ParentSessionId,
                    exactTaskOrigin.SourceMessageId,
                    exactTaskOrigin.SourceToolCallId,
                    exactTaskOrigin.ChildSessionId,
                    exactTaskOrigin.Agent,
                    exactTaskOrigin.Background)
                {
                    AgentProvenance = exactTaskOrigin.AgentProvenance,
                    ChildTurnMessageId = exactTaskOrigin.ChildTurnMessageId,
                }
                : null,
            TaskOriginAmbiguous = taskOriginState == ExactTaskOriginParseState.Malformed,
        };
    }

    private static ExactTaskOriginParseState ParseExactTaskOrigin(
        JsonElement sessionElement,
        string childSessionId,
        string? expectedParentSessionId,
        out ExactTaskOrigin origin)
    {
        origin = default;
        if (sessionElement.ValueKind != JsonValueKind.Object)
        {
            return ExactTaskOriginParseState.Absent;
        }

        if (!TryGetSingleProperty(sessionElement, "metadata", out var metadata, out var duplicateMetadata))
        {
            return ExactTaskOriginParseState.Absent;
        }

        if (duplicateMetadata || metadata.ValueKind != JsonValueKind.Object)
        {
            return ExactTaskOriginParseState.Malformed;
        }

        if (!TryGetSingleProperty(metadata, "taskOrigin", out var originElement, out var duplicateOrigin))
        {
            return ExactTaskOriginParseState.Absent;
        }

        if (duplicateOrigin
            || originElement.ValueKind != JsonValueKind.Object
            || !TryGetRequiredSingleAliasedString(sessionElement, out var exactChildSessionId, "id", "sessionID", "sessionId")
            || !string.Equals(exactChildSessionId.Trim(), childSessionId.Trim(), StringComparison.Ordinal))
        {
            return ExactTaskOriginParseState.Malformed;
        }

        if (TryGetSingleProperty(originElement, "background", out var backgroundValue, out var duplicateBackground)
            && (duplicateBackground || backgroundValue.ValueKind != JsonValueKind.False))
        {
            return ExactTaskOriginParseState.Malformed;
        }

        if (!TryGetRequiredSingleString(originElement, "parentSessionId", out var originParentSessionId)
            || !TryGetRequiredSingleString(originElement, "sourceMessageId", out var originSourceMessageId)
            || !TryGetRequiredSingleString(originElement, "toolCallId", out var originSourceToolCallId)
            || !TryGetRequiredSingleString(originElement, "childSessionId", out var originChildSessionId)
            || !TryReadOptionalSingleText(originElement, out var childTurnMessageId, "childTurnMessageId")
            || !TryReadExactTaskOriginAgent(originElement, out var originAgent, out var agentProvenance))
        {
            return ExactTaskOriginParseState.Malformed;
        }

        var normalizedParentSessionId = originParentSessionId.Trim();
        var normalizedExpectedParentSessionId = string.IsNullOrWhiteSpace(expectedParentSessionId)
            ? null
            : expectedParentSessionId.Trim();
        if (normalizedExpectedParentSessionId is not null
            && !string.Equals(normalizedParentSessionId, normalizedExpectedParentSessionId, StringComparison.Ordinal))
        {
            return ExactTaskOriginParseState.Malformed;
        }

        if (!string.Equals(originChildSessionId.Trim(), childSessionId.Trim(), StringComparison.Ordinal))
        {
            return ExactTaskOriginParseState.Malformed;
        }

        if (!TryGetOptionalSingleAliasedString(
                sessionElement,
                out var itemParentSessionId,
                "parentID",
                "parentId",
                "parentSessionID",
                "parentSessionId")
            || !string.IsNullOrWhiteSpace(itemParentSessionId)
                && !string.Equals(itemParentSessionId.Trim(), normalizedParentSessionId, StringComparison.Ordinal))
        {
            return ExactTaskOriginParseState.Malformed;
        }

        origin = new ExactTaskOrigin(
            normalizedParentSessionId,
            originSourceMessageId.Trim(),
            originSourceToolCallId.Trim(),
            originChildSessionId.Trim(),
            childTurnMessageId,
            originAgent,
            agentProvenance,
            Background: false);
        return ExactTaskOriginParseState.Valid;
    }

    private static bool TryReadExactTaskOriginAgent(
        JsonElement originElement,
        out string? agent,
        out OpenCodeTaskOriginAgentProvenance provenance)
    {
        agent = null;
        provenance = OpenCodeTaskOriginAgentProvenance.Absent;
        if (!TryGetSingleProperty(originElement, "agent", out var value, out var duplicate))
        {
            return true;
        }

        if (duplicate || value.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(value.GetString()))
        {
            provenance = OpenCodeTaskOriginAgentProvenance.Malformed;
            return false;
        }

        agent = value.GetString()!.Trim();
        provenance = OpenCodeTaskOriginAgentProvenance.Valid;
        return true;
    }

    private static bool TryGetRequiredSingleAliasedString(
        JsonElement source,
        out string value,
        params string[] propertyNames)
    {
        value = string.Empty;
        if (!TryGetOptionalSingleAliasedString(source, out var candidate, propertyNames)
            || string.IsNullOrWhiteSpace(candidate))
        {
            return false;
        }

        value = candidate;
        return true;
    }

    private static bool TryGetOptionalSingleAliasedString(
        JsonElement source,
        out string? value,
        params string[] propertyNames)
    {
        value = null;
        var found = false;
        foreach (var property in source.EnumerateObject())
        {
            if (!propertyNames.Any(name => string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase)))
            {
                continue;
            }

            if (found || property.Value.ValueKind != JsonValueKind.String)
            {
                value = null;
                return false;
            }

            found = true;
            value = property.Value.GetString();
        }

        return true;
    }

    private static bool TryGetRequiredSingleString(JsonElement source, string propertyName, out string value)
    {
        value = string.Empty;
        if (!TryGetSingleProperty(source, propertyName, out var element, out var duplicate)
            || duplicate
            || element.ValueKind != JsonValueKind.String
            || string.IsNullOrWhiteSpace(element.GetString()))
        {
            return false;
        }

        value = element.GetString()!;
        return true;
    }

    private static IReadOnlyList<OpenCodeSessionCatalogItem> ParseSessionCatalogItems(
        JsonElement root,
        string? normalizedWorkspacePath = null,
        OpenCodeWorkspaceIdentityComparer? workspaceIdentityComparer = null,
        bool exactWorkspacePath = false)
    {
        var items = root.ValueKind == JsonValueKind.Object && root.TryGetProperty("sessions", out var sessions)
            ? sessions
            : root;
        if (items.ValueKind != JsonValueKind.Array)
        {
            return Array.Empty<OpenCodeSessionCatalogItem>();
        }

        return items.EnumerateArray()
            .Select(item => ParseSessionCatalogItem(item, null, null, null))
            .Where(item => item is null
                           || string.IsNullOrWhiteSpace(item.WorkspacePath)
                            || WorkspacePathMatches(item.WorkspacePath, normalizedWorkspacePath, workspaceIdentityComparer, exactWorkspacePath))
            .Where(item => item is not null)
            .Select(item => item!)
            .ToReadOnly();
    }

    private static bool IsExplicitWorkspaceMatch(
        JsonElement item,
        string? normalizedWorkspacePath,
        OpenCodeWorkspaceIdentityComparer? workspaceIdentityComparer,
        bool exactWorkspacePath)
    {
        if (normalizedWorkspacePath is null || item.ValueKind != JsonValueKind.Object)
        {
            return true;
        }

        if (!TryGetOptionalSingleAliasedString(
                item,
                out var workspacePath,
                "directory",
                "workspace",
                "workspacePath"))
        {
            return false;
        }

        return string.IsNullOrWhiteSpace(workspacePath)
               || WorkspacePathMatches(workspacePath, normalizedWorkspacePath, workspaceIdentityComparer, exactWorkspacePath);
    }

    private static bool WorkspacePathMatches(
        string workspacePath,
        string? normalizedWorkspacePath,
        OpenCodeWorkspaceIdentityComparer? workspaceIdentityComparer,
        bool exactWorkspacePath)
    {
        if (normalizedWorkspacePath is null)
        {
            return true;
        }

        if (exactWorkspacePath)
        {
            return string.Equals(
                NormalizeExternalServerWorkspacePath(workspacePath),
                normalizedWorkspacePath,
                StringComparison.Ordinal);
        }

        return (workspaceIdentityComparer ?? OpenCodeWorkspaceIdentityComparer.Default).AreEquivalent(workspacePath, normalizedWorkspacePath);
    }

    private static OpenCodeSessionCatalogItem? ParseSessionCatalogItem(
        JsonElement item,
        string? parentSessionId,
        string? sourceMessageId,
        string? sourceToolCallId)
    {
        var reference = ParseSessionReference(item, parentSessionId, sourceMessageId, sourceToolCallId);
        if (reference is null)
        {
            return null;
        }

        Uri? shareUri = null;
        if (item.ValueKind == JsonValueKind.Object)
        {
            if (item.TryGetProperty("share", out var share) && share.ValueKind == JsonValueKind.Object)
            {
                Uri.TryCreate(GetOptionalString(share, "url"), UriKind.Absolute, out shareUri);
            }
            else
            {
                Uri.TryCreate(GetOptionalString(item, "shareUrl") ?? GetOptionalString(item, "shareURL"), UriKind.Absolute, out shareUri);
            }
        }

        return new OpenCodeSessionCatalogItem(
            reference,
            item.ValueKind == JsonValueKind.Object ? ParseOptionalTime(item, "created", "createdAt", "timeCreated") : null,
            item.ValueKind == JsonValueKind.Object ? ParseOptionalTime(item, "updated", "updatedAt", "timeUpdated") : null)
        {
            IsShared = shareUri is not null || (item.ValueKind == JsonValueKind.Object && GetOptionalBoolean(item, "shared") == true),
            ShareUri = shareUri,
            WorkspacePath = item.ValueKind == JsonValueKind.Object
                ? GetOptionalString(item, "directory") ?? GetOptionalString(item, "workspace") ?? GetOptionalString(item, "workspacePath")
                : null,
        };
    }

    private OpenCodeCompactedTranscriptRange ParseCompactedTranscriptRange(
        JsonElement root,
        OpenCodeCompactionArchiveDescriptor descriptor,
        string expectedSourceGeneration)
    {
        if (descriptor.MessageCount > TranscriptWindowMessageLimit
            || descriptor.PartCount > TranscriptWindowPartLimit
            || descriptor.TextCodeUnits > TranscriptWindowTextLimit
            || descriptor.DecodedBytes > TranscriptWindowBodyLimitBytes)
        {
            throw new InvalidDataException("OpenCode compacted transcript descriptor exceeds the safe recall limits.");
        }

        if (root.ValueKind != JsonValueKind.Object)
        {
            throw new InvalidDataException("OpenCode compacted transcript range recall must return an object.");
        }

        var status = GetOptionalString(root, "status") switch
        {
            "complete" => OpenCodeCompactedTranscriptRangeStatus.Complete,
            "stale" => OpenCodeCompactedTranscriptRangeStatus.Stale,
            "unavailable" => OpenCodeCompactedTranscriptRangeStatus.Unavailable,
            "too_large" => OpenCodeCompactedTranscriptRangeStatus.TooLarge,
            _ => throw new InvalidDataException("OpenCode compacted transcript range recall returned an unknown status."),
        };
        var messagesElement = root.ValueKind == JsonValueKind.Object && root.TryGetProperty("messages", out var messages)
            ? messages
            : root;
        var parsedMessages = new List<OpenCodeMessage>();
        var parsedPartCount = 0;
        if (messagesElement.ValueKind == JsonValueKind.Array)
        {
            if (messagesElement.GetArrayLength() > TranscriptWindowMessageLimit)
            {
                throw new InvalidDataException("OpenCode compacted transcript range exceeds the safe message limit.");
            }

            foreach (var item in messagesElement.EnumerateArray())
            {
                var rawPartCount = item.TryGetProperty("parts", out var rawParts) && rawParts.ValueKind == JsonValueKind.Array
                    ? rawParts.GetArrayLength()
                    : 0;
                parsedPartCount = checked(parsedPartCount + rawPartCount);
                if (parsedPartCount > TranscriptWindowPartLimit)
                {
                    throw new InvalidDataException("OpenCode compacted transcript range exceeds the safe message or part limit.");
                }

                if (item.TryGetProperty("info", out var info) && info.ValueKind == JsonValueKind.Object)
                {
                    _ = RequireBoundedIdentity(GetOptionalString(info, "id"), "archive message ID");
                }

                if (rawParts.ValueKind == JsonValueKind.Array)
                {
                    foreach (var rawPart in rawParts.EnumerateArray())
                    {
                        var rawPartId = GetOptionalString(rawPart, "id");
                        if (rawPartId is not null)
                        {
                            _ = RequireBoundedIdentity(rawPartId, "archive part ID");
                        }
                    }
                }

                var parsed = ParseMessageWithPartIds(item);
                foreach (var parsedPartId in parsed.PartIds)
                {
                    _ = RequireBoundedIdentity(parsedPartId, "archive part ID");
                }
                parsedMessages.Add(parsed.Message);
            }
        }

        OpenCodeMessage? precedingSummaryMessage = null;
        var precedingSummaryPartCount = 0;
        var precedingSummaryRaw = string.Empty;
        if (root.TryGetProperty("precedingSummary", out var precedingSummaryElement))
        {
            if (precedingSummaryElement.ValueKind != JsonValueKind.Object)
            {
                throw new InvalidDataException("OpenCode compacted transcript preceding summary must be a message object.");
            }

            precedingSummaryRaw = precedingSummaryElement.GetRawText();
            precedingSummaryPartCount = precedingSummaryElement.TryGetProperty("parts", out var precedingParts)
                                        && precedingParts.ValueKind == JsonValueKind.Array
                ? precedingParts.GetArrayLength()
                : 0;
            if (checked(parsedPartCount + precedingSummaryPartCount) > TranscriptWindowPartLimit)
            {
                throw new InvalidDataException("OpenCode compacted transcript range exceeds the safe message or part limit.");
            }

            if (precedingSummaryElement.TryGetProperty("info", out var precedingInfo) && precedingInfo.ValueKind == JsonValueKind.Object)
            {
                _ = RequireBoundedIdentity(GetOptionalString(precedingInfo, "id"), "preceding summary message ID");
            }

            if (precedingParts.ValueKind == JsonValueKind.Array)
            {
                foreach (var rawPart in precedingParts.EnumerateArray())
                {
                    var rawPartId = GetOptionalString(rawPart, "id");
                    if (rawPartId is not null)
                    {
                        _ = RequireBoundedIdentity(rawPartId, "preceding summary part ID");
                    }
                }
            }

            var parsed = ParseMessageWithPartIds(precedingSummaryElement);
            foreach (var parsedPartId in parsed.PartIds)
            {
                _ = RequireBoundedIdentity(parsedPartId, "preceding summary part ID");
            }

            precedingSummaryMessage = parsed.Message;
        }

        if (root.ValueKind != JsonValueKind.Object
            || !root.TryGetProperty("reference", out var referenceElement)
            || referenceElement.ValueKind != JsonValueKind.Object)
        {
            throw new InvalidOperationException("OpenCode compacted transcript range recall did not echo the requested compaction row reference.");
        }

        var weakMessageId = GetOptionalString(referenceElement, "messageID") ?? GetOptionalString(referenceElement, "messageId");
        var reference = new OpenCodeCompactionRangeReference(
            GetOptionalString(referenceElement, "markerID") ?? GetOptionalString(referenceElement, "markerId") ?? string.Empty,
            GetOptionalString(referenceElement, "tailStartID") ?? GetOptionalString(referenceElement, "tailStartId") ?? GetOptionalString(referenceElement, "tail_start_id"),
            GetOptionalString(referenceElement, "sourceMessageID") ?? GetOptionalString(referenceElement, "sourceMessageId") ?? string.Empty);
        var complete = root.TryGetProperty("complete", out var completeElement)
                       && completeElement.ValueKind == JsonValueKind.True;
        if (!complete || status != OpenCodeCompactedTranscriptRangeStatus.Complete)
        {
            if (parsedMessages.Count > 0 || precedingSummaryMessage is not null)
            {
                throw new InvalidDataException("Incomplete OpenCode compacted transcript recall returned a partial body.");
            }

            return new OpenCodeCompactedTranscriptRange(reference, Array.Empty<OpenCodeMessage>(), false, GetOptionalString(root, "notice"))
            {
                Status = status,
                SourceGeneration = GetOptionalString(root, "sourceGeneration"),
                ArchiveId = GetOptionalString(root, "archiveID") ?? GetOptionalString(root, "archiveId"),
                ArchiveRevision = GetOptionalString(root, "archiveRevision"),
            };
        }

        var messagesRaw = messagesElement.GetRawText();
        var messagesBytes = Encoding.UTF8.GetByteCount(messagesRaw);
        var precedingSummaryBytes = Encoding.UTF8.GetByteCount(precedingSummaryRaw);
        var totalTextUnits = checked(messagesRaw.Length + precedingSummaryRaw.Length);
        var totalBytes = checked(messagesBytes + precedingSummaryBytes);
        var normalizedEstimate = totalBytes * 2L
                                 + (parsedMessages.Count + (precedingSummaryMessage is null ? 0 : 1)) * 512L
                                 + (parsedPartCount + precedingSummaryPartCount) * 256L;
        if (totalTextUnits > TranscriptWindowTextLimit
            || totalBytes > TranscriptWindowBodyLimitBytes
            || normalizedEstimate > TranscriptWindowNormalizedLimitBytes)
        {
            throw new InvalidDataException("OpenCode compacted transcript range exceeds the safe normalized-memory limit.");
        }

        if (descriptor.MessageCount != parsedMessages.Count
            || descriptor.PartCount != parsedPartCount
            || descriptor.TextCodeUnits != messagesRaw.Length
            || descriptor.DecodedBytes != messagesBytes)
        {
            throw new InvalidDataException("OpenCode compacted transcript range counts did not match its archive descriptor.");
        }

        var sourceGeneration = GetOptionalString(root, "sourceGeneration");
        var archiveId = GetOptionalString(root, "archiveID") ?? GetOptionalString(root, "archiveId");
        var archiveRevision = GetOptionalString(root, "archiveRevision");
        if (!string.Equals(descriptor.MarkerId, reference.MarkerId, StringComparison.Ordinal)
            || !RequiredEchoMatches(descriptor.TailStartMessageId, reference.TailStartMessageId)
            || !string.Equals(descriptor.SourceMessageId, reference.SourceMessageId, StringComparison.Ordinal)
            || !string.Equals(descriptor.MarkerId, weakMessageId, StringComparison.Ordinal)
            || !string.Equals(expectedSourceGeneration, sourceGeneration, StringComparison.Ordinal)
            || !string.Equals(descriptor.ArchiveId, archiveId, StringComparison.Ordinal)
            || !string.Equals(descriptor.ArchiveRevision, archiveRevision, StringComparison.Ordinal))
        {
            throw new InvalidOperationException("OpenCode compacted transcript range recall returned a different compaction row reference.");
        }

        if (string.IsNullOrWhiteSpace(descriptor.PrecedingSummaryMessageId))
        {
            if (precedingSummaryMessage is not null)
            {
                throw new InvalidOperationException("The first compacted transcript range returned an unexpected preceding summary.");
            }
        }
        else if (precedingSummaryMessage is null
                 || !string.Equals(descriptor.PrecedingSummaryMessageId, precedingSummaryMessage.Id, StringComparison.Ordinal)
                 || precedingSummaryMessage.Role != OpenCodeMessageRole.Assistant
                 || !precedingSummaryMessage.Metadata.IsSummaryMessage
                 || !string.Equals(descriptor.PrecedingSummaryMarkerId, precedingSummaryMessage.Metadata.ParentMessageId, StringComparison.Ordinal)
                 || !precedingSummaryMessage.Parts.Any(static part => part is OpenCodeTextMessagePart { Text.Length: > 0 }))
        {
            throw new InvalidOperationException("OpenCode compacted transcript range returned a different preceding summary message.");
        }

        _ = PreflightTurnFacts(root);
        if (!TryParseAuthoritativeWorkBoundaries(root, parsedMessages, out var workBoundaries))
        {
            throw new InvalidDataException("OpenCode compacted transcript range returned invalid authoritative turn facts.");
        }

        return new OpenCodeCompactedTranscriptRange(
            reference,
            parsedMessages.ToReadOnly(),
            true,
            GetOptionalString(root, "notice"))
        {
            Status = status,
            SourceGeneration = sourceGeneration,
            ArchiveId = archiveId,
            ArchiveRevision = archiveRevision,
            PrecedingSummaryMessage = precedingSummaryMessage,
            WorkBoundaries = workBoundaries,
        };
    }

    private static bool RequiredEchoMatches(string? expected, string? actual)
    {
        return string.IsNullOrWhiteSpace(expected)
            ? string.IsNullOrWhiteSpace(actual)
            : !string.IsNullOrWhiteSpace(actual) && string.Equals(expected, actual, StringComparison.Ordinal);
    }

    private static OpenCodeRuntimeActionResult ParseRuntimeActionResult(
        OpenCodeRuntimeActionKind action,
        JsonElement root,
        string? parentSessionId,
        string? sourceMessageId)
    {
        var status = root.ValueKind == JsonValueKind.Object
            ? GetOptionalString(root, "status") ?? "Action completed"
            : "Action completed";
        var result = new OpenCodeRuntimeActionResult(action, status);
        if (root.ValueKind != JsonValueKind.Object)
        {
            return result;
        }

        var sessionElement = root.TryGetProperty("session", out var session) ? session : root;
        var reference = ParseSessionReference(sessionElement, parentSessionId, sourceMessageId, null);
        if (reference is not null && action == OpenCodeRuntimeActionKind.Fork)
        {
            result = result with { SessionReference = reference };
        }

        if (root.TryGetProperty("url", out var url) && url.ValueKind == JsonValueKind.String && Uri.TryCreate(url.GetString(), UriKind.Absolute, out var shareUri))
        {
            result = result with { ShareUri = shareUri };
        }
        else if (root.TryGetProperty("share", out var share)
            && share.ValueKind == JsonValueKind.Object
            && share.TryGetProperty("url", out var shareUrl)
            && shareUrl.ValueKind == JsonValueKind.String
            && Uri.TryCreate(shareUrl.GetString(), UriKind.Absolute, out var nestedShareUri))
        {
            result = result with { ShareUri = nestedShareUri };
        }

        return result;
    }

    private static OpenCodeAgentMode ParseAgentMode(string? mode)
    {
        return mode?.ToLowerInvariant() switch
        {
            "subagent" => OpenCodeAgentMode.Subagent,
            "all" => OpenCodeAgentMode.All,
            _ => OpenCodeAgentMode.Primary,
        };
    }

    private static OpenCodeCommandSource ParseCommandSource(string? source)
    {
        return source?.ToLowerInvariant() switch
        {
            "mcp" => OpenCodeCommandSource.Mcp,
            "skill" => OpenCodeCommandSource.Skill,
            _ => OpenCodeCommandSource.RuntimeCommand,
        };
    }

    private static bool TryParseAgentDefaultModel(JsonElement agent, out OpenCodeModelSelection? model)
    {
        model = null;
        if (!agent.TryGetProperty("model", out var value))
        {
            return false;
        }

        if (value.ValueKind == JsonValueKind.String)
        {
            return TryParseModelSelection(value.GetString(), out model);
        }

        if (value.ValueKind != JsonValueKind.Object)
        {
            return false;
        }

        var providerId = GetOptionalString(value, "providerID");
        var modelId = GetOptionalString(value, "modelID");
        if (string.IsNullOrWhiteSpace(providerId) || string.IsNullOrWhiteSpace(modelId))
        {
            return false;
        }

        model = new OpenCodeModelSelection(providerId, modelId, GetOptionalString(agent, "variant"));
        return true;
    }

    private static bool TryParseModelSelection(string? value, out OpenCodeModelSelection? model)
    {
        model = null;
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        var slash = value.IndexOf('/', StringComparison.Ordinal);
        if (slash <= 0 || slash >= value.Length - 1)
        {
            return false;
        }

        model = new OpenCodeModelSelection(value[..slash], value[(slash + 1)..]);
        return true;
    }

    private static HashSet<string> ReadConnectedProviderIds(JsonElement root, out bool hasConnectedProviderList)
    {
        hasConnectedProviderList = root.TryGetProperty("connected", out var connected) && connected.ValueKind == JsonValueKind.Array;
        if (!hasConnectedProviderList)
        {
            return new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        }

        return connected.EnumerateArray()
            .Select(provider => provider.GetString())
            .Where(provider => !string.IsNullOrWhiteSpace(provider))
            .Select(provider => provider!)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    private static Dictionary<string, string> ReadProviderDefaults(JsonElement root)
    {
        if (!root.TryGetProperty("default", out var defaults) || defaults.ValueKind != JsonValueKind.Object)
        {
            return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        }

        return defaults.EnumerateObject()
            .Where(property => property.Value.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(property.Value.GetString()))
            .ToDictionary(property => property.Name, property => property.Value.GetString()!, StringComparer.OrdinalIgnoreCase);
    }

    private static string? GetOptionalString(JsonElement element, string propertyName)
    {
        return element.TryGetProperty(propertyName, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
    }

    private static bool? GetOptionalBoolean(JsonElement element, string propertyName)
    {
        if (!element.TryGetProperty(propertyName, out var value))
        {
            return null;
        }

        return value.ValueKind switch
        {
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            _ => null,
        };
    }

    private static long? ReadContextWindowTokens(JsonElement model)
    {
        return GetOptionalLong(model, "context")
            ?? GetOptionalLong(model, "contextWindow")
            ?? GetOptionalLong(model, "contextWindowTokens")
            ?? GetOptionalLong(model, "context_length")
            ?? GetNestedOptionalLong(model, "limit", "context")
            ?? GetNestedOptionalLong(model, "limits", "context")
            ?? GetNestedOptionalLong(model, "tokens", "context");
    }

    private static long? GetNestedOptionalLong(JsonElement element, string propertyName, string nestedPropertyName)
    {
        return element.TryGetProperty(propertyName, out var nested) && nested.ValueKind == JsonValueKind.Object
            ? GetOptionalLong(nested, nestedPropertyName)
            : null;
    }

    private static long? GetOptionalLong(JsonElement element, string propertyName)
    {
        if (!element.TryGetProperty(propertyName, out var value))
        {
            return null;
        }

        return value.ValueKind switch
        {
            JsonValueKind.Number when value.TryGetInt64(out var number) && number > 0 => number,
            JsonValueKind.String when long.TryParse(value.GetString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var number) && number > 0 => number,
            _ => null,
        };
    }

    private static DateTimeOffset? ParseOptionalTime(JsonElement element, params string[] propertyNames)
    {
        foreach (var propertyName in propertyNames)
        {
            if (!element.TryGetProperty(propertyName, out var value))
            {
                continue;
            }

            if (value.ValueKind == JsonValueKind.Number && value.TryGetInt64(out var number))
            {
                return number > 10_000_000_000L
                    ? DateTimeOffset.FromUnixTimeMilliseconds(number)
                    : DateTimeOffset.FromUnixTimeSeconds(number);
            }

            if (value.ValueKind == JsonValueKind.String)
            {
                var text = value.GetString();
                if (DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var parsed))
                {
                    return parsed;
                }

                if (long.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsedNumber))
                {
                    return parsedNumber > 10_000_000_000L
                        ? DateTimeOffset.FromUnixTimeMilliseconds(parsedNumber)
                        : DateTimeOffset.FromUnixTimeSeconds(parsedNumber);
                }
            }
        }

        if (element.TryGetProperty("time", out var time) && time.ValueKind == JsonValueKind.Object)
        {
            return ParseOptionalTime(time, propertyNames);
        }

        return null;
    }

    private OpenCodeMessage ParseMessage(JsonElement element)
    {
        return ParseMessageWithPartIds(element).Message;
    }

    private ParsedMessage ParseMessageWithPartIds(JsonElement element)
    {
        var info = element.GetProperty("info");
        var role = ParseRole(info.GetProperty("role").GetString());
        var defaultTextFormat = GetDefaultTextFormat(role);
        var messageId = GetOptionalString(info, "id");
        var parts = new List<OpenCodeMessagePart>();
        var partIds = new List<string>();
        var partIndex = 0;

        foreach (var part in element.GetProperty("parts").EnumerateArray())
        {
            var type = GetOptionalString(part, "type");
            if (string.Equals(type, "step-finish", StringComparison.Ordinal))
            {
                continue;
            }

            if (TryParseMessagePart(part, defaultTextFormat, messageId, out var messagePart))
            {
                parts.Add(messagePart);
                partIds.Add(GetOptionalString(part, "id") ?? partIndex.ToString(CultureInfo.InvariantCulture));
                partIndex++;
            }
        }

        return new ParsedMessage(ParseMessageInfo(info, new ReadOnlyCollection<OpenCodeMessagePart>(parts), element), partIds);
    }

    private OpenCodeMessage ParseMessageInfo(
        JsonElement info,
        IReadOnlyList<OpenCodeMessagePart> parts,
        JsonElement? fullMessage = null)
    {
        var role = ParseRole(info.GetProperty("role").GetString());
        var createdAt = ParseUnixTime(info.GetProperty("time").GetProperty("created").GetInt64());
        var model = ParseModel(info);
        var agent = info.TryGetProperty("agent", out var agentProperty) ? agentProperty.GetString() : null;
        var diagnostics = new List<OpenCodeDiagnosticItem>();

        if (fullMessage is { } message && message.TryGetProperty("parts", out var messageParts))
        {
            foreach (var part in messageParts.EnumerateArray())
            {
                if (string.Equals(GetOptionalString(part, "type"), "step-finish", StringComparison.Ordinal))
                {
                    AddDiagnostics(part, diagnostics);
                }
            }
        }

        var finishReason = GetOptionalString(info, "finish");
        if (!string.IsNullOrWhiteSpace(finishReason))
        {
            diagnostics.Add(new OpenCodeDiagnosticItem("finish", finishReason));
        }

        var actions = OpenCodeMessageActionAvailability.None;
        if (parts.OfType<OpenCodeTextMessagePart>().Any() || parts.OfType<OpenCodeReasoningMessagePart>().Any())
        {
            actions |= OpenCodeMessageActionAvailability.Copy;
        }

        if (parts.OfType<OpenCodeFileMessagePart>().Any())
        {
            actions |= OpenCodeMessageActionAvailability.OpenExternal;
        }

        if (role == OpenCodeMessageRole.User)
        {
            actions |= OpenCodeMessageActionAvailability.Retry;
        }

        return new OpenCodeMessage(
            info.GetProperty("id").GetString() ?? string.Empty,
            role,
            createdAt,
            parts,
            new OpenCodeMessageMetadata(model, agent)
            {
                ParentMessageId = GetOptionalString(info, "parentID") ?? GetOptionalString(info, "parentId"),
                FinishReason = finishReason,
                CompletedAt = ParseOptionalTime(info, "completed", "completedAt", "timeCompleted"),
                IsSummaryMessage = GetOptionalBoolean(info, "summary") ?? false,
            },
            new ReadOnlyCollection<OpenCodeDiagnosticItem>(diagnostics),
            actions);
    }

    private static bool TryParseLivePartIdentity(JsonElement part, out string partId, out string messageId)
    {
        partId = GetOptionalString(part, "id") ?? string.Empty;
        messageId = GetOptionalString(part, "messageID") ?? string.Empty;
        return !string.IsNullOrWhiteSpace(partId) && !string.IsNullOrWhiteSpace(messageId);
    }

    private static bool TryParseMessagePart(JsonElement part, OpenCodeTextFormat defaultTextFormat, string? sourceMessageId, out OpenCodeMessagePart messagePart)
    {
        messagePart = null!;
        var type = GetOptionalString(part, "type");
        switch (type)
        {
            case "text":
                messagePart = new OpenCodeTextMessagePart(
                    GetOptionalString(part, "text") ?? string.Empty,
                    ParseTextFormat(part, defaultTextFormat))
                {
                    IsSynthetic = GetOptionalBoolean(part, "synthetic") ?? false,
                    Metadata = ParseTextPartMetadata(part),
                };
                return true;
            case "reasoning":
                var reasoningStartedAt = ParseReasoningTime(part, "start");
                messagePart = new OpenCodeReasoningMessagePart(
                    GetOptionalString(part, "text") ?? string.Empty,
                    ParseTextFormat(part, OpenCodeTextFormat.PlainText))
                {
                    StartedAt = reasoningStartedAt,
                    CompletedAt = reasoningStartedAt is null ? null : ParseReasoningTime(part, "end"),
                };
                return true;
            case "compaction":
                messagePart = new OpenCodeCompactionMessagePart(
                    part.TryGetProperty("auto", out var auto) && auto.ValueKind == JsonValueKind.True,
                    part.TryGetProperty("overflow", out var overflow) && overflow.ValueKind == JsonValueKind.True)
                {
                    MarkerId = GetOptionalString(part, "id") ?? GetOptionalString(part, "markerID") ?? GetOptionalString(part, "markerId"),
                    TailStartMessageId = GetOptionalString(part, "tail_start_id") ?? GetOptionalString(part, "tailStartID") ?? GetOptionalString(part, "tailStartId"),
                };
                return true;
            case "file":
                messagePart = new OpenCodeFileMessagePart(
                    GetOptionalString(part, "url") ?? string.Empty,
                    GetOptionalString(part, "mime") ?? string.Empty,
                    GetOptionalString(part, "filename"));
                return true;
            case "tool":
                messagePart = ParseToolPart(part);
                return true;
            case "subtask":
                if (ParseSessionReference(part, null, sourceMessageId, GetOptionalString(part, "callID")) is { } childReference)
                {
                    messagePart = new OpenCodeChildSessionMessagePart(childReference);
                    return true;
                }

                messagePart = new OpenCodeTextMessagePart(GetOptionalString(part, "description") ?? string.Empty);
                return true;
            default:
                return false;
        }
    }

    private static OpenCodeTextFormat GetDefaultTextFormat(OpenCodeMessageRole role)
    {
        return role == OpenCodeMessageRole.Assistant ? OpenCodeTextFormat.Markdown : OpenCodeTextFormat.PlainText;
    }

    private static OpenCodeTextFormat ParseTextFormat(JsonElement part, OpenCodeTextFormat defaultFormat)
    {
        if (part.TryGetProperty("format", out var format) && format.ValueKind == JsonValueKind.String)
        {
            var value = format.GetString();
            if (string.Equals(value, "markdown", StringComparison.OrdinalIgnoreCase)
                || string.Equals(value, "md", StringComparison.OrdinalIgnoreCase))
            {
                return OpenCodeTextFormat.Markdown;
            }

            if (string.Equals(value, "text", StringComparison.OrdinalIgnoreCase)
                || string.Equals(value, "plain", StringComparison.OrdinalIgnoreCase)
                || string.Equals(value, "plaintext", StringComparison.OrdinalIgnoreCase)
                || string.Equals(value, "text/plain", StringComparison.OrdinalIgnoreCase))
            {
                return OpenCodeTextFormat.PlainText;
            }
        }

        if (part.TryGetProperty("markdown", out var markdown)
            && markdown.ValueKind is JsonValueKind.True or JsonValueKind.False)
        {
            return markdown.GetBoolean() ? OpenCodeTextFormat.Markdown : OpenCodeTextFormat.PlainText;
        }

        return defaultFormat;
    }

    private static DateTimeOffset? ParseReasoningTime(JsonElement part, string propertyName)
    {
        if (!part.TryGetProperty("time", out var time)
            || time.ValueKind != JsonValueKind.Object
            || !time.TryGetProperty(propertyName, out var value)
            || value.ValueKind != JsonValueKind.Number
            || !value.TryGetInt64(out var unixMilliseconds)
            || unixMilliseconds < 0)
        {
            return null;
        }

        try
        {
            return DateTimeOffset.FromUnixTimeMilliseconds(unixMilliseconds);
        }
        catch (ArgumentOutOfRangeException)
        {
            return null;
        }
    }

    private static IReadOnlyDictionary<string, string> ParseTextPartMetadata(JsonElement part)
    {
        if (!part.TryGetProperty("metadata", out var metadata) || metadata.ValueKind != JsonValueKind.Object)
        {
            return new Dictionary<string, string>();
        }

        var safeMetadata = new Dictionary<string, string>(StringComparer.Ordinal);
        AddSafeMetadataValue(metadata, safeMetadata, "compaction_continue");
        AddSafeMetadataValue(metadata, safeMetadata, "compaction_replay");
        AddSafeMetadataValue(metadata, safeMetadata, "compaction_replay_source_message_id");
        AddSafeMetadataValue(metadata, safeMetadata, "source_message_id");
        AddSafeMetadataValue(metadata, safeMetadata, "source");
        AddSafeMetadataValue(metadata, safeMetadata, "label");
        return safeMetadata;
    }

    private static void AddSafeMetadataValue(JsonElement metadata, IDictionary<string, string> target, string key)
    {
        if (!metadata.TryGetProperty(key, out var value))
        {
            return;
        }

        switch (value.ValueKind)
        {
            case JsonValueKind.True:
                target[key] = "true";
                break;
            case JsonValueKind.False:
                target[key] = "false";
                break;
            case JsonValueKind.String:
                var text = value.GetString();
                if (!string.IsNullOrWhiteSpace(text))
                {
                    target[key] = text;
                }

                break;
        }
    }

    private static OpenCodeToolMessagePart ParseToolPart(JsonElement part)
    {
        var state = part.GetProperty("state");
        var status = state.GetProperty("status").GetString();
        var mappedStatus = status switch
        {
            "pending" => OpenCodeToolStatus.Pending,
            "running" => OpenCodeToolStatus.Running,
            "completed" => OpenCodeToolStatus.Completed,
            "error" or "cancelled" or "canceled" => OpenCodeToolStatus.Error,
            _ => OpenCodeToolStatus.Pending,
        };

        var title = state.TryGetProperty("title", out var titleProperty) ? titleProperty.GetString() : null;
        var summary = state.TryGetProperty("output", out var output) ? output.GetString() : null;
        var errorText = state.TryGetProperty("error", out var error) ? error.GetString() : null;
        var input = TryReadToolDetail(part, state, "input")
                    ?? TryReadToolDetail(part, state, "arguments")
                    ?? TryReadToolDetail(part, state, "args")
                    ?? TryReadToolDetail(part, state, "params")
                    ?? TryReadToolDetail(part, state, "parameters");
        var details = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var toolName = part.GetProperty("tool").GetString() ?? string.Empty;

        AddToolDetail(details, part, state, "description");
        AddToolMetadataDetail(details, part, state);
        AddToolDetail(details, part, state, "time");

        return new OpenCodeToolMessagePart(
            part.GetProperty("callID").GetString() ?? string.Empty,
            toolName,
            mappedStatus,
            title,
            summary,
            errorText)
        {
            Input = input,
            Details = new ReadOnlyDictionary<string, string>(details),
            DisplayDescriptor = CreateRuntimeToolDisplayDescriptor(part, state, toolName, mappedStatus),
            PresentationFacts = ParseToolPresentationFacts(part, state),
        };
    }

    private static OpenCodeToolDisplayDescriptor? CreateRuntimeToolDisplayDescriptor(
        JsonElement part,
        JsonElement state,
        string toolName,
        OpenCodeToolStatus status)
    {
        if (!OpenCodeToolIdentity.Is(toolName, "apply_patch"))
        {
            return null;
        }

        var patchText = ReadMergedString(GetStructuredFactSources(part, state, "input"), "patchText");
        return CreatePatchProgressDisplayDescriptor(status, patchText);
    }

    private static OpenCodeToolDisplayDescriptor CreatePatchProgressDisplayDescriptor(
        OpenCodeToolStatus status,
        string? patchText)
    {
        var phase = status switch
        {
            OpenCodeToolStatus.Pending => "Preparing patch",
            OpenCodeToolStatus.Running => "Applying patch",
            OpenCodeToolStatus.Completed => "Applied patch",
            OpenCodeToolStatus.Error => "Patch failed",
            _ => "Patch",
        };
        if (string.IsNullOrWhiteSpace(patchText))
        {
            return new OpenCodeToolDisplayDescriptor(null, null, null)
            {
                PatchProgress = new OpenCodeToolPatchProgressDescriptor(phase, "waiting for patch text"),
            };
        }

        if (Encoding.UTF8.GetByteCount(patchText) > 64 * 1024)
        {
            return new OpenCodeToolDisplayDescriptor(null, null, null)
            {
                PatchProgress = new OpenCodeToolPatchProgressDescriptor(phase, "patch text received"),
            };
        }

        var files = ParseBoundedPatchProgressFiles(patchText);
        var additions = files.Sum(static file => file.Additions.GetValueOrDefault());
        var deletions = files.Sum(static file => file.Deletions.GetValueOrDefault());
        var summary = files.Count switch
        {
            0 => "patch text received",
            1 => $"1 file, +{additions.ToString(CultureInfo.InvariantCulture)}/-{deletions.ToString(CultureInfo.InvariantCulture)}",
            _ => $"{files.Count.ToString(CultureInfo.InvariantCulture)} files, +{additions.ToString(CultureInfo.InvariantCulture)}/-{deletions.ToString(CultureInfo.InvariantCulture)}",
        };
        return new OpenCodeToolDisplayDescriptor(null, null, null)
        {
            PatchProgress = new OpenCodeToolPatchProgressDescriptor(phase, summary)
            {
                Files = files,
            },
        };
    }

    private static IReadOnlyList<OpenCodeToolPatchProgressFileDescriptor> ParseBoundedPatchProgressFiles(string patchText)
    {
        var files = new List<MutablePatchProgressFile>();
        MutablePatchProgressFile? current = null;
        var lineCount = 0;
        foreach (var rawLine in patchText.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n').Split('\n'))
        {
            if (++lineCount > 10_000 || files.Count >= 256)
            {
                return Array.Empty<OpenCodeToolPatchProgressFileDescriptor>();
            }

            var line = rawLine.TrimEnd();
            if (TryReadPatchProgressHeader(line, "*** Add File:", out var path))
            {
                current = AddPatchProgressFile(files, path, "Created");
            }
            else if (TryReadPatchProgressHeader(line, "*** Delete File:", out path))
            {
                current = AddPatchProgressFile(files, path, "Deleted");
            }
            else if (TryReadPatchProgressHeader(line, "*** Update File:", out path))
            {
                current = AddPatchProgressFile(files, path, "Patched");
            }
            else if (current is not null && TryReadPatchProgressHeader(line, "*** Move to:", out path))
            {
                current.Action = "Moved";
                current.Path = $"{current.Path} -> {path}";
            }
            else if (current is not null && !line.StartsWith("***", StringComparison.Ordinal))
            {
                if (line.StartsWith('+') && !line.StartsWith("+++", StringComparison.Ordinal))
                {
                    current.Additions++;
                }
                else if (line.StartsWith('-') && !line.StartsWith("---", StringComparison.Ordinal))
                {
                    current.Deletions++;
                }
            }
        }

        return files.Select(static file => new OpenCodeToolPatchProgressFileDescriptor(
            file.Path,
            file.Action,
            file.Additions,
            file.Deletions)).ToArray();
    }

    private static MutablePatchProgressFile AddPatchProgressFile(
        ICollection<MutablePatchProgressFile> files,
        string path,
        string action)
    {
        var file = new MutablePatchProgressFile(path, action);
        files.Add(file);
        return file;
    }

    private static bool TryReadPatchProgressHeader(string line, string prefix, out string path)
    {
        path = string.Empty;
        if (!line.StartsWith(prefix, StringComparison.Ordinal))
        {
            return false;
        }

        var candidate = line[prefix.Length..].Trim();
        if (string.IsNullOrWhiteSpace(candidate))
        {
            return false;
        }

        path = candidate.Length <= 1024 ? candidate : candidate[..1024];
        return true;
    }

    private sealed class MutablePatchProgressFile(string path, string action)
    {
        public string Path { get; set; } = path;
        public string Action { get; set; } = action;
        public int Additions { get; set; }
        public int Deletions { get; set; }
    }

    private static OpenCodeToolPresentationFacts ParseToolPresentationFacts(JsonElement part, JsonElement state)
    {
        var inputSources = GetStructuredFactSources(part, state, "input");
        var metadataSources = GetStructuredFactSources(part, state, "metadata");
        var toolName = OpenCodeToolIdentity.Canonicalize(GetOptionalString(part, "tool"));
        var matchCount = toolName is "glob" or "grep"
            ? ReadMergedInt32(metadataSources, "count", "matches", "matchCount", "match_count")
            : null;
        var filePath = toolName is "read" or "write" or "edit" ? ReadMergedFilePath(inputSources) : null;
        var query = toolName == "websearch" ? ReadMergedWebSearchQuery(inputSources) : null;
        var provider = toolName == "websearch" && query is not null
            ? ReadMergedWebSearchProvider(metadataSources)
            : null;
        var taskMetadata = toolName == "task"
            ? ParseTaskMetadataPresentationFacts(metadataSources)
            : TaskMetadataPresentationFacts.Empty;
        var inputAgent = toolName == "task"
            ? ParseTaskInputAgent(inputSources)
            : TaskInputAgentFacts.Absent;
        string? suppliedTaskId = null;
        var taskInputClassification = toolName == "task"
            ? ClassifyTaskInput(inputSources, out suppliedTaskId)
            : OpenCodeTaskInputClassification.Unknown;

        return new OpenCodeToolPresentationFacts
        {
            Description = ReadMergedString(inputSources, "description"),
            Command = ReadMergedString(inputSources, "command"),
            Pattern = ReadMergedString(inputSources, "pattern"),
            Path = toolName is "glob" or "grep" ? ReadMergedString(inputSources, "path") : null,
            FilePath = filePath,
            Url = ReadMergedString(inputSources, "url"),
            Query = query,
            SearchProvider = provider,
            Name = ReadMergedString(inputSources, "name"),
            SubagentType = inputAgent.Agent,
            InputAgentProvenance = inputAgent.Provenance,
            Offset = toolName == "read" && filePath is not null ? ReadMergedInt64(inputSources, "offset") : null,
            Limit = toolName == "read" && filePath is not null ? ReadMergedInt64(inputSources, "limit") : null,
            MatchCount = matchCount is >= 0 ? matchCount : null,
            QuestionCount = toolName == "question" ? ReadMergedArrayLength(inputSources, "questions") : null,
            ReplaceAll = toolName == "edit" && filePath is not null ? ReadMergedBoolean(inputSources, "replaceAll", "replace_all") : null,
            Background = ReadMergedBoolean(inputSources, "background"),
            BackgroundMalformed = IsMergedBooleanMalformed(inputSources, "background"),
            TaskChildSessionId = taskMetadata.ChildSessionId,
            TaskParentSessionId = taskMetadata.ParentSessionId,
            TaskSuppliedSessionId = suppliedTaskId,
            TaskChildTurnMessageId = taskMetadata.ChildTurnMessageId,
            TaskMetadataTitle = taskMetadata.Title,
            TaskMetadataDescription = taskMetadata.Description,
            TaskMetadataAgent = taskMetadata.Agent,
            TaskMetadataModel = taskMetadata.Model,
            TaskMetadataBackground = taskMetadata.Background,
            TaskMetadataMalformed = taskMetadata.Malformed,
            TaskInputClassification = taskInputClassification,
        };
    }


    private readonly record struct TaskInputAgentFacts(
        string? Agent,
        OpenCodeTaskInputAgentProvenance Provenance)
    {
        public static TaskInputAgentFacts Absent { get; } = new(null, OpenCodeTaskInputAgentProvenance.Absent);
    }

    private static TaskInputAgentFacts ParseTaskInputAgent(StructuredFactSources sources)
    {
        if (sources.PartContainerMalformed || sources.StateContainerMalformed)
        {
            return new TaskInputAgentFacts(null, OpenCodeTaskInputAgentProvenance.Malformed);
        }

        static string? ReadAgent(JsonElement value) => value.ValueKind == JsonValueKind.String
            ? NormalizeTaskAgent(value.GetString()) is { Length: > 0 } normalized ? normalized : null
            : null;

        var names = new[] { "subagent_type", "subagentType", "agent" };
        var part = ReadSingleSourceValue(sources.Part, names, ReadAgent, out var partPresent, out var partMalformed);
        var state = ReadSingleSourceValue(sources.State, names, ReadAgent, out var statePresent, out var stateMalformed);
        if (partMalformed || stateMalformed)
        {
            return new TaskInputAgentFacts(null, OpenCodeTaskInputAgentProvenance.Malformed);
        }

        if (!partPresent && !statePresent)
        {
            return TaskInputAgentFacts.Absent;
        }

        if (partPresent && statePresent && !string.Equals(part, state, StringComparison.OrdinalIgnoreCase))
        {
            return new TaskInputAgentFacts(null, OpenCodeTaskInputAgentProvenance.Malformed);
        }

        return new TaskInputAgentFacts(partPresent ? part : state, OpenCodeTaskInputAgentProvenance.Valid);
    }

    private readonly record struct TaskMetadataPresentationFacts(
        string? ChildSessionId,
        string? ParentSessionId,
        string? ChildTurnMessageId,
        string? Title,
        string? Description,
        string? Agent,
        OpenCodeModelSelection? Model,
        bool? Background,
        bool Malformed)
    {
        public static TaskMetadataPresentationFacts Empty { get; } = new(null, null, null, null, null, null, null, null, false);
    }

    private readonly record struct TaskMetadataSourceFacts(
        bool Present,
        string? ChildSessionId,
        string? ParentSessionId,
        string? ChildTurnMessageId,
        string? Title,
        string? Description,
        string? Agent,
        OpenCodeModelSelection? Model,
        bool? Background,
        bool Malformed);

    private static TaskMetadataPresentationFacts ParseTaskMetadataPresentationFacts(StructuredFactSources sources)
    {
        if (sources.StateContainerMalformed)
        {
            return TaskMetadataPresentationFacts.Empty with { Malformed = true };
        }

        var state = ParseTaskMetadataSource(sources.State);
        if (state.Malformed)
        {
            return TaskMetadataPresentationFacts.Empty with { Malformed = true };
        }

        if (!string.IsNullOrWhiteSpace(state.ChildSessionId))
        {
            return ToTaskMetadataPresentationFacts(state);
        }

        if (sources.PartContainerMalformed)
        {
            return TaskMetadataPresentationFacts.Empty with { Malformed = true };
        }

        var part = ParseTaskMetadataSource(sources.Part);
        if (part.Malformed)
        {
            return TaskMetadataPresentationFacts.Empty with { Malformed = true };
        }

        if (!string.IsNullOrWhiteSpace(part.ChildSessionId))
        {
            return ToTaskMetadataPresentationFacts(part);
        }

        return state.Present
            ? ToTaskMetadataPresentationFacts(state)
            : ToTaskMetadataPresentationFacts(part);
    }

    private static TaskMetadataPresentationFacts ToTaskMetadataPresentationFacts(TaskMetadataSourceFacts source)
    {
        return new TaskMetadataPresentationFacts(
            source.ChildSessionId,
            source.ParentSessionId,
            source.ChildTurnMessageId,
            source.Title,
            source.Description,
            source.Agent,
            source.Model,
            source.Background,
            source.Malformed);
    }

    private static TaskMetadataSourceFacts ParseTaskMetadataSource(JsonElement? source)
    {
        if (source is null)
        {
            return new TaskMetadataSourceFacts(false, null, null, null, null, null, null, null, null, false);
        }

        var element = source.Value;
        if (!TryReadOptionalSingleText(element, out var childSessionId, "sessionID")
            || !TryReadOptionalSingleText(element, out var parentSessionId, "parentSessionID", "parentID")
            || !TryReadOptionalSingleText(element, out var childTurnMessageId, "childTurnMessageId")
            || !TryReadOptionalSingleText(element, out var title, "title")
            || !TryReadOptionalSingleText(element, out var description, "description", "summary")
            || !TryReadOptionalSingleText(element, out var agent, "agent")
            || !TryReadOptionalSingleBoolean(element, "background", out var background))
        {
            return new TaskMetadataSourceFacts(true, null, null, null, null, null, null, null, null, true);
        }

        return new TaskMetadataSourceFacts(
            true,
            childSessionId,
            parentSessionId,
            childTurnMessageId,
            title,
            description,
            agent,
            ParseModel(element),
            background,
            false);
    }

    private static bool TryReadOptionalSingleText(JsonElement source, out string? value, params string[] names)
    {
        value = null;
        var matched = false;
        foreach (var property in source.EnumerateObject())
        {
            if (!names.Any(name => string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase)))
            {
                continue;
            }

            if (matched || property.Value.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(property.Value.GetString()))
            {
                value = null;
                return false;
            }

            matched = true;
            value = property.Value.GetString()!.Trim();
        }

        return true;
    }

    private static bool TryReadOptionalSingleBoolean(JsonElement source, string name, out bool? value)
    {
        value = null;
        if (!TryGetSingleProperty(source, name, out var element, out var duplicate))
        {
            return true;
        }

        if (duplicate || element.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
        {
            return false;
        }

        value = element.GetBoolean();
        return true;
    }

    private static string? ReadMergedFilePath(StructuredFactSources sources)
    {
        if (sources.PartContainerMalformed || sources.StateContainerMalformed)
        {
            return null;
        }

        var part = ReadFilePathSource(sources.Part, out var partPresent, out var partMalformed);
        var state = ReadFilePathSource(sources.State, out var statePresent, out var stateMalformed);
        if (partMalformed || stateMalformed || !partPresent && !statePresent)
        {
            return null;
        }

        if (partPresent && statePresent)
        {
            return string.Equals(part, state, StringComparison.Ordinal) ? part : null;
        }

        return partPresent ? part : state;
    }

    private static string? ReadFilePathSource(JsonElement? source, out bool present, out bool malformed)
    {
        present = false;
        malformed = false;
        if (source is null)
        {
            return null;
        }

        var hasCanonical = TryGetSingleProperty(source, "filePath", out var canonical, out var duplicateCanonical);
        var hasLegacy = TryGetSingleProperty(source, "path", out var legacy, out var duplicateLegacy);
        present = hasCanonical || hasLegacy;
        if (!present)
        {
            return null;
        }

        var canonicalText = hasCanonical && !duplicateCanonical && canonical.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(canonical.GetString())
            ? canonical.GetString()!.Trim()
            : null;
        var legacyText = hasLegacy && !duplicateLegacy && legacy.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(legacy.GetString())
            ? legacy.GetString()!.Trim()
            : null;
        malformed = hasCanonical && canonicalText is null
            || hasLegacy && legacyText is null
            || canonicalText is not null && legacyText is not null && !string.Equals(canonicalText, legacyText, StringComparison.Ordinal);
        return malformed ? null : canonicalText ?? legacyText;
    }

    private readonly record struct StructuredFactSources(
        JsonElement? Part,
        JsonElement? State,
        bool PartContainerMalformed,
        bool StateContainerMalformed);

    private static StructuredFactSources GetStructuredFactSources(JsonElement part, JsonElement state, string propertyName)
    {
        var hasPart = TryGetSingleProperty(part, propertyName, out var partValue, out var partDuplicate);
        var hasState = TryGetSingleProperty(state, propertyName, out var stateValue, out var stateDuplicate);
        return new StructuredFactSources(
            hasPart && !partDuplicate && partValue.ValueKind == JsonValueKind.Object ? partValue : null,
            hasState && !stateDuplicate && stateValue.ValueKind == JsonValueKind.Object ? stateValue : null,
            hasPart && (partDuplicate || partValue.ValueKind != JsonValueKind.Object),
            hasState && (stateDuplicate || stateValue.ValueKind != JsonValueKind.Object));
    }

    private static string? ReadMergedString(StructuredFactSources sources, params string[] propertyNames)
    {
        return ReadMergedValue(
            sources,
            propertyNames,
            static value => value.ValueKind == JsonValueKind.String ? value.GetString() : null,
            StringComparer.Ordinal);
    }

    private static string? ReadMergedWebSearchQuery(StructuredFactSources sources)
    {
        if (sources.PartContainerMalformed || sources.StateContainerMalformed)
        {
            return null;
        }

        var part = ReadSingleSourceValue(
            sources.Part,
            ["query"],
            static value => value.ValueKind == JsonValueKind.String ? value.GetString() : null,
            out var partPresent,
            out var partMalformed);
        var state = ReadSingleSourceValue(
            sources.State,
            ["query"],
            static value => value.ValueKind == JsonValueKind.String ? value.GetString() : null,
            out var statePresent,
            out var stateMalformed);
        if (partMalformed || stateMalformed || !partPresent && !statePresent)
        {
            return null;
        }

        if (partPresent && statePresent)
        {
            var normalizedPart = OpenCodeTextNormalization.NormalizeSingleLineForComparison(
                part,
                OpenCodeToolPresentationFacts.MaxStringSourceCodeUnits);
            var normalizedState = OpenCodeTextNormalization.NormalizeSingleLineForComparison(
                state,
                OpenCodeToolPresentationFacts.MaxStringSourceCodeUnits);
            return normalizedPart.SourceComplete
                && normalizedState.SourceComplete
                && normalizedPart.Value is not null
                && normalizedState.Value is not null
                && string.Equals(normalizedPart.Value, normalizedState.Value, StringComparison.Ordinal)
                    ? normalizedPart.Value
                    : null;
        }

        return OpenCodeToolPresentationFacts.NormalizeString(partPresent ? part : state);
    }

    private static string? ReadMergedWebSearchProvider(StructuredFactSources sources)
    {
        if (HasUnsupportedWebSearchProviderAlias(sources.Part)
            || HasUnsupportedWebSearchProviderAlias(sources.State))
        {
            return null;
        }

        return ReadMergedValue(
            sources,
            ["provider"],
            value => value.ValueKind == JsonValueKind.String
                ? NormalizeWebSearchProvider(value.GetString())
                : null,
            StringComparer.Ordinal);
    }

    private static bool HasUnsupportedWebSearchProviderAlias(JsonElement? source)
    {
        return source is { } element
            && element.EnumerateObject().Any(static property =>
                string.Equals(property.Name, "engine", StringComparison.OrdinalIgnoreCase)
                || string.Equals(property.Name, "service", StringComparison.OrdinalIgnoreCase));
    }

    private static long? ReadMergedInt64(StructuredFactSources sources, params string[] propertyNames)
    {
        return ReadMergedNullableValue<long>(
            sources,
            propertyNames,
            static value => value.ValueKind == JsonValueKind.Number && value.TryGetInt64(out var number) ? number : null);
    }

    private static int? ReadMergedInt32(StructuredFactSources sources, params string[] propertyNames)
    {
        return ReadMergedNullableValue<int>(
            sources,
            propertyNames,
            static value => value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var number) ? number : null);
    }

    private static bool? ReadMergedBoolean(StructuredFactSources sources, params string[] propertyNames)
    {
        return ReadMergedNullableValue<bool>(sources, propertyNames, static value => value.ValueKind switch
        {
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            _ => null,
        });
    }

    private static int? ReadMergedArrayLength(StructuredFactSources sources, params string[] propertyNames)
    {
        return ReadMergedNullableValue<int>(sources, propertyNames, static value =>
        {
            if (value.ValueKind != JsonValueKind.Array)
            {
                return null;
            }

            var count = 0;
            foreach (var _ in value.EnumerateArray())
            {
                count++;
            }

            return count;
        });
    }

    private static string? ReadMergedValue(
        StructuredFactSources sources,
        IReadOnlyList<string> propertyNames,
        Func<JsonElement, string?> reader,
        IEqualityComparer<string?> comparer)
    {
        if (sources.PartContainerMalformed || sources.StateContainerMalformed)
        {
            return null;
        }

        var part = ReadSingleSourceValue(sources.Part, propertyNames, reader, out var partPresent, out var partMalformed);
        var state = ReadSingleSourceValue(sources.State, propertyNames, reader, out var statePresent, out var stateMalformed);
        if (partMalformed || stateMalformed || !partPresent && !statePresent)
        {
            return null;
        }

        if (partPresent && statePresent)
        {
            return part is not null && state is not null && comparer.Equals(part, state) ? part : null;
        }

        return partPresent ? part : state;
    }

    private static T? ReadMergedNullableValue<T>(
        StructuredFactSources sources,
        IReadOnlyList<string> propertyNames,
        Func<JsonElement, T?> reader)
        where T : struct
    {
        if (sources.PartContainerMalformed || sources.StateContainerMalformed)
        {
            return null;
        }

        var part = ReadSingleSourceNullableValue(sources.Part, propertyNames, reader, out var partPresent, out var partMalformed);
        var state = ReadSingleSourceNullableValue(sources.State, propertyNames, reader, out var statePresent, out var stateMalformed);
        if (partMalformed || stateMalformed || !partPresent && !statePresent)
        {
            return null;
        }

        if (partPresent && statePresent)
        {
            return part.HasValue && state.HasValue && EqualityComparer<T>.Default.Equals(part.Value, state.Value)
                ? part
                : null;
        }

        return partPresent ? part : state;
    }

    private static string? ReadSingleSourceValue(
        JsonElement? source,
        IReadOnlyList<string> propertyNames,
        Func<JsonElement, string?> reader,
        out bool present,
        out bool malformed)
    {
        present = false;
        malformed = false;
        string? result = null;
        foreach (var propertyName in propertyNames)
        {
            if (!TryGetSingleProperty(source, propertyName, out var value, out var duplicate))
            {
                continue;
            }

            if (present || duplicate)
            {
                malformed = true;
                return null;
            }

            present = true;
            result = reader(value);
            malformed = result is null;
        }

        return result;
    }

    private static T? ReadSingleSourceNullableValue<T>(
        JsonElement? source,
        IReadOnlyList<string> propertyNames,
        Func<JsonElement, T?> reader,
        out bool present,
        out bool malformed)
        where T : struct
    {
        present = false;
        malformed = false;
        T? result = null;
        foreach (var propertyName in propertyNames)
        {
            if (!TryGetSingleProperty(source, propertyName, out var value, out var duplicate))
            {
                continue;
            }

            if (present || duplicate)
            {
                malformed = true;
                return null;
            }

            present = true;
            result = reader(value);
            malformed = !result.HasValue;
        }

        return result;
    }

    private static bool IsMergedBooleanMalformed(StructuredFactSources sources, params string[] propertyNames)
    {
        var part = ReadSingleSourceNullableValue<bool>(sources.Part, propertyNames, static value => value.ValueKind switch
        {
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            _ => null,
        }, out var partPresent, out var partMalformed);
        var state = ReadSingleSourceNullableValue<bool>(sources.State, propertyNames, static value => value.ValueKind switch
        {
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            _ => null,
        }, out var statePresent, out var stateMalformed);
        return sources.PartContainerMalformed
            || sources.StateContainerMalformed
            || partMalformed
            || stateMalformed
            || (partPresent && statePresent && part != state);
    }

    private static OpenCodeTaskInputClassification ClassifyTaskInput(StructuredFactSources sources, out string? taskId)
    {
        taskId = null;
        if (sources.PartContainerMalformed || sources.StateContainerMalformed)
        {
            return OpenCodeTaskInputClassification.Malformed;
        }

        var part = ClassifyTaskInputSource(sources.Part, out var partTaskId);
        var state = ClassifyTaskInputSource(sources.State, out var stateTaskId);
        if (part == OpenCodeTaskInputClassification.Unknown)
        {
            taskId = stateTaskId;
            return state;
        }

        if (state == OpenCodeTaskInputClassification.Unknown)
        {
            taskId = partTaskId;
            return part;
        }

        if (part != state)
        {
            return OpenCodeTaskInputClassification.Ambiguous;
        }

        if (part == OpenCodeTaskInputClassification.Supplied
            && !string.Equals(partTaskId, stateTaskId, StringComparison.Ordinal))
        {
            return OpenCodeTaskInputClassification.Ambiguous;
        }

        taskId = partTaskId;
        return part;
    }

    private static OpenCodeTaskInputClassification ClassifyTaskInputSource(JsonElement? source, out string? taskId)
    {
        taskId = null;
        if (source is null)
        {
            return OpenCodeTaskInputClassification.Unknown;
        }

        if (!TryGetSingleProperty(source, "task_id", out var value, out var duplicate))
        {
            return OpenCodeTaskInputClassification.Fresh;
        }

        if (duplicate || value.ValueKind != JsonValueKind.String)
        {
            return duplicate ? OpenCodeTaskInputClassification.Ambiguous : OpenCodeTaskInputClassification.Malformed;
        }

        taskId = value.GetString()!.Trim();
        if (taskId.Length == 0)
        {
            taskId = null;
            return OpenCodeTaskInputClassification.Fresh;
        }

        return OpenCodeTaskInputClassification.Supplied;
    }

    private static bool TryGetSingleProperty(
        JsonElement? source,
        string propertyName,
        out JsonElement value,
        out bool duplicate)
    {
        value = default;
        duplicate = false;
        if (source is null || source.Value.ValueKind != JsonValueKind.Object)
        {
            return false;
        }

        var found = false;
        foreach (var property in source.Value.EnumerateObject())
        {
            if (!string.Equals(property.Name, propertyName, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (found)
            {
                duplicate = true;
                return true;
            }

            found = true;
            value = property.Value;
        }

        return found;
    }

    private static string? NormalizeWebSearchProvider(string? provider)
    {
        return OpenCodeToolPresentationFacts.NormalizeString(provider)?.ToLowerInvariant() switch
        {
            "exa" or "exa web search" => "Exa Web Search",
            "parallel" or "parallel web search" => "Parallel Web Search",
            "web" or "web search" => "Web Search",
            _ => null,
        };
    }

    private static void AddToolDetail(Dictionary<string, string> details, JsonElement part, JsonElement state, string propertyName)
    {
        var value = TryReadToolDetail(part, state, propertyName);
        if (!string.IsNullOrWhiteSpace(value))
        {
            details[propertyName] = value;
        }
    }

    private static void AddToolMetadataDetail(Dictionary<string, string> details, JsonElement part, JsonElement state)
    {
        if (OpenCodeToolIdentity.Is(GetOptionalString(part, "tool"), "task"))
        {
            var value = TryReadTaskMetadataToolDetail(part, state);
            if (!string.IsNullOrWhiteSpace(value))
            {
                details["metadata"] = value;
            }

            return;
        }

        AddToolDetail(details, part, state, "metadata");
    }

    private static string? TryReadTaskMetadataToolDetail(JsonElement part, JsonElement state)
    {
        var hasStateMetadata = state.TryGetProperty("metadata", out var stateMetadata);
        var hasPartMetadata = part.TryGetProperty("metadata", out var partMetadata);

        if (hasStateMetadata && TaskMetadataHasChildSessionId(stateMetadata))
        {
            return FormatToolDetail(stateMetadata);
        }

        if (hasPartMetadata && TaskMetadataHasChildSessionId(partMetadata))
        {
            return FormatToolDetail(partMetadata);
        }

        if (hasStateMetadata)
        {
            return FormatToolDetail(stateMetadata);
        }

        return hasPartMetadata ? FormatToolDetail(partMetadata) : null;
    }

    private static bool TaskMetadataHasChildSessionId(JsonElement metadata)
    {
        return metadata.ValueKind == JsonValueKind.Object
            && (!string.IsNullOrWhiteSpace(GetOptionalString(metadata, "sessionID"))
                || !string.IsNullOrWhiteSpace(GetOptionalString(metadata, "sessionId")));
    }

    private static string? TryReadToolDetail(JsonElement part, JsonElement state, string propertyName)
    {
        if (part.TryGetProperty(propertyName, out var partValue))
        {
            return FormatToolDetail(partValue);
        }

        return state.TryGetProperty(propertyName, out var stateValue)
            ? FormatToolDetail(stateValue)
            : null;
    }

    private static string? FormatToolDetail(JsonElement value)
    {
        return value.ValueKind switch
        {
            JsonValueKind.Null or JsonValueKind.Undefined => null,
            JsonValueKind.String => value.GetString(),
            _ => JsonSerializer.Serialize(value, SnapshotJsonOptions),
        };
    }

    private static OpenCodeMessageRole ParseRole(string? role)
    {
        return role?.ToLowerInvariant() switch
        {
            "assistant" => OpenCodeMessageRole.Assistant,
            "system" => OpenCodeMessageRole.System,
            "tool" => OpenCodeMessageRole.Tool,
            _ => OpenCodeMessageRole.User,
        };
    }

    private static OpenCodeModelSelection? ParseModel(JsonElement info)
    {
        if (info.TryGetProperty("model", out var userModel) && userModel.ValueKind == JsonValueKind.Object)
        {
            var nestedProviderId = GetOptionalString(userModel, "providerID") ?? GetOptionalString(info, "providerID");
            var nestedModelId = GetOptionalString(userModel, "modelID") ?? GetOptionalString(userModel, "id") ?? GetOptionalString(info, "modelID");
            if (string.IsNullOrWhiteSpace(nestedProviderId) && string.IsNullOrWhiteSpace(nestedModelId))
            {
                return null;
            }

            return new OpenCodeModelSelection(
                nestedProviderId ?? string.Empty,
                nestedModelId ?? string.Empty,
                GetOptionalString(userModel, "variant") ?? GetOptionalString(info, "variant"));
        }

        if (info.TryGetProperty("providerID", out var providerId)
            && info.TryGetProperty("modelID", out var modelId))
        {
            return new OpenCodeModelSelection(
                providerId.GetString() ?? string.Empty,
                modelId.GetString() ?? string.Empty,
                GetOptionalString(info, "variant"));
        }

        return null;
    }

    private static DateTimeOffset ParseUnixTime(long value)
    {
        return DateTimeOffset.FromUnixTimeMilliseconds(value);
    }

    private static void AddDiagnostics(JsonElement part, ICollection<OpenCodeDiagnosticItem> diagnostics)
    {
        if (part.TryGetProperty("cost", out var cost))
        {
            diagnostics.Add(new OpenCodeDiagnosticItem("cost", cost.ToString()));
        }

        if (!part.TryGetProperty("tokens", out var tokens))
        {
            return;
        }

        foreach (var property in tokens.EnumerateObject())
        {
            if (property.Value.ValueKind == JsonValueKind.Object)
            {
                foreach (var nested in property.Value.EnumerateObject())
                {
                    diagnostics.Add(new OpenCodeDiagnosticItem($"{property.Name}.{nested.Name}", nested.Value.ToString()));
                }

                continue;
            }

            diagnostics.Add(new OpenCodeDiagnosticItem(property.Name, property.Value.ToString()));
        }
    }

    private sealed record ParsedMessage(OpenCodeMessage Message, IReadOnlyList<string> PartIds);

    private enum ExactTaskOriginParseState
    {
        Absent,
        Valid,
        Malformed,
    }

    private readonly record struct ExactTaskOrigin(
        string ParentSessionId,
        string SourceMessageId,
        string SourceToolCallId,
        string ChildSessionId,
        string? ChildTurnMessageId,
        string? Agent,
        OpenCodeTaskOriginAgentProvenance AgentProvenance,
        bool Background);

    private sealed record UpstreamSessionInfo(
        string Id,
        string? Title,
        Uri? ShareUri,
        string? RevertMessageId,
        string? WorkspacePath);

    private readonly record struct UpstreamSessionStatus(string Type, int? RetryAttempt = null, string? RetryMessage = null);
}
