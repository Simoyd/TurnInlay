using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace OpenCodeAvalonia.Runtime;

internal sealed class OpenCodeSelectedEventCoalescer
{
    private readonly string? _directory;
    private readonly long _epoch;
    private readonly CoalescibleEventKey _key;
    private readonly bool _coalescible;
    private string _lastPayload;
    private StringBuilder? _delta;

    public OpenCodeSelectedEventCoalescer(string? directory, string payload, long epoch)
    {
        _directory = directory;
        _epoch = epoch;
        _lastPayload = payload;
        _coalescible = TryReadKey(payload, out _key);
    }

    public bool TryAppend(string? nextDirectory, string nextPayload, long epoch)
    {
        if (!_coalescible || _epoch != epoch
            || !string.Equals(_directory, nextDirectory, StringComparison.Ordinal)
            || !TryReadKey(nextPayload, out var next)
            || _key.Kind != next.Kind
            || !string.Equals(_key.SessionId, next.SessionId, StringComparison.Ordinal)
            || !string.Equals(_key.MessageId, next.MessageId, StringComparison.Ordinal)
            || !string.Equals(_key.PartId, next.PartId, StringComparison.Ordinal)
            || !string.Equals(_key.Field, next.Field, StringComparison.Ordinal))
        {
            return false;
        }

        if (_key.Kind == CoalescibleEventKind.PartDelta)
        {
            _delta ??= new StringBuilder().Append(_key.Delta);
            _delta.Append(next.Delta);
        }
        _lastPayload = nextPayload;
        return true;
    }

    public string Finish()
    {
        if (_delta is null)
        {
            return _lastPayload;
        }

        // Only serialize at the run boundary, never the growing prefix for each input.
        var root = JsonNode.Parse(_lastPayload)!.AsObject();
        root["properties"]!["delta"] = _delta.ToString();
        return root.ToJsonString();
    }

    private static bool TryReadKey(string payload, out CoalescibleEventKey key)
    {
        key = default;
        try
        {
            using var document = JsonDocument.Parse(payload);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object
                || !root.TryGetProperty("type", out var typeElement)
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
