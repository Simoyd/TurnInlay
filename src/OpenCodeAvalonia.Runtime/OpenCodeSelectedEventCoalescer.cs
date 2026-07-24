using System.Text.Json;
using System.Text.Json.Nodes;

namespace OpenCodeAvalonia.Runtime;

internal static class OpenCodeSelectedEventCoalescer
{
    public static bool TryMerge(
        string? currentDirectory,
        string currentPayload,
        string? nextDirectory,
        string nextPayload,
        out string mergedPayload)
    {
        mergedPayload = nextPayload;
        if (!string.Equals(currentDirectory, nextDirectory, StringComparison.Ordinal)
            || !TryReadKey(currentPayload, out var current)
            || !TryReadKey(nextPayload, out var next)
            || current.Kind != next.Kind
            || !string.Equals(current.SessionId, next.SessionId, StringComparison.Ordinal)
            || !string.Equals(current.MessageId, next.MessageId, StringComparison.Ordinal)
            || !string.Equals(current.PartId, next.PartId, StringComparison.Ordinal))
        {
            return false;
        }

        if (current.Kind == CoalescibleEventKind.PartUpdated)
        {
            return true;
        }

        if (!string.Equals(current.Field, next.Field, StringComparison.Ordinal))
        {
            return false;
        }

        var root = JsonNode.Parse(nextPayload) as JsonObject;
        var properties = root?["properties"] as JsonObject;
        if (properties is null)
        {
            return false;
        }

        properties["delta"] = (current.Delta ?? string.Empty) + (next.Delta ?? string.Empty);
        mergedPayload = root!.ToJsonString();
        return true;
    }

    private static bool TryReadKey(string payload, out CoalescibleEventKey key)
    {
        key = default;
        try
        {
            using var document = JsonDocument.Parse(payload);
            var root = document.RootElement;
            if (!root.TryGetProperty("type", out var typeElement)
                || typeElement.ValueKind != JsonValueKind.String
                || !root.TryGetProperty("properties", out var properties)
                || properties.ValueKind != JsonValueKind.Object)
            {
                return false;
            }

            var type = typeElement.GetString();
            if (string.Equals(type, "message.part.updated", StringComparison.Ordinal))
            {
                if (!TryGetRequiredString(properties, "sessionID", out var partSessionId)
                    || !properties.TryGetProperty("part", out var part)
                    || part.ValueKind != JsonValueKind.Object
                    || !TryGetRequiredString(part, "sessionID", out var nestedSessionId)
                    || !string.Equals(partSessionId, nestedSessionId, StringComparison.Ordinal)
                    || !TryGetRequiredString(part, "messageID", out var messageId)
                    || !TryGetRequiredString(part, "id", out var partId))
                {
                    return false;
                }

                key = new CoalescibleEventKey(
                    CoalescibleEventKind.PartUpdated,
                    partSessionId,
                    messageId,
                    partId,
                    null,
                    null);
                return true;
            }

            if (!string.Equals(type, "message.part.delta", StringComparison.Ordinal)
                || !TryGetRequiredString(properties, "sessionID", out var sessionId)
                || !TryGetRequiredString(properties, "messageID", out var deltaMessageId)
                || !TryGetRequiredString(properties, "partID", out var deltaPartId)
                || !TryGetRequiredString(properties, "field", out var field)
                || !TryGetRequiredString(properties, "delta", out var delta))
            {
                return false;
            }

            key = new CoalescibleEventKey(
                CoalescibleEventKind.PartDelta,
                sessionId,
                deltaMessageId,
                deltaPartId,
                field,
                delta);
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static bool TryGetRequiredString(JsonElement element, string propertyName, out string value)
    {
        value = string.Empty;
        if (!element.TryGetProperty(propertyName, out var property)
            || property.ValueKind != JsonValueKind.String
            || string.IsNullOrEmpty(property.GetString()))
        {
            return false;
        }

        value = property.GetString()!;
        return true;
    }

    private enum CoalescibleEventKind
    {
        PartUpdated,
        PartDelta,
    }

    private readonly record struct CoalescibleEventKey(
        CoalescibleEventKind Kind,
        string? SessionId,
        string MessageId,
        string PartId,
        string? Field,
        string? Delta);
}
