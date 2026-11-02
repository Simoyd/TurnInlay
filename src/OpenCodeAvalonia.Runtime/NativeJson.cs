using System.Text.Json.Nodes;
using OpenCodeAvalonia.Core;

namespace OpenCodeAvalonia.Runtime;

internal static class NativeJson
{
    public static string? String(JsonNode? node, string key) => node is JsonObject obj && obj[key] is JsonValue value && value.TryGetValue<string>(out var text) ? text : null;
    public static long? Number(JsonNode? node, string key)
    {
        if (node is not JsonObject obj || obj[key] is not JsonValue value) return null;
        // Parsed wire integers and reducer-created integer fields share one numeric contract.
        if (value.TryGetValue<long>(out var number)) return number;
        return value.TryGetValue<int>(out var integer) ? integer : null;
    }
    public static bool Bool(JsonNode? node, string key) => node is JsonObject obj && obj[key] is JsonValue value && value.TryGetValue<bool>(out var boolean) && boolean;
    public static IEnumerable<JsonObject> Objects(JsonNode? node) => node is JsonArray array ? array.OfType<JsonObject>() : [];
    public static DateTimeOffset Time(JsonNode? node, string key = "created") => DateTimeOffset.FromUnixTimeMilliseconds(Number(node, key) ?? 0);
    public static OpenCodeModelSelection? Model(JsonNode? node) => String(node, "providerID") is { } provider && String(node, "id") is { } id
        ? new(provider, id, String(node, "variant")) : null;
    public static JsonObject Model(OpenCodeModelSelection model)
    {
        var result = new JsonObject { ["providerID"] = model.ProviderId, ["id"] = model.ModelId };
        if (!string.IsNullOrWhiteSpace(model.Variant)) result["variant"] = model.Variant;
        return result;
    }
    public static JsonObject Copy(JsonNode node) => (JsonObject)node.DeepClone();
    public static string Error(JsonNode? error) => String(error, "message") ?? String(error, "type") ?? "Native session failed.";
    public static OpenCodeMessageFailure? Failure(JsonNode? error) => error is null ? null
        : new(String(error, "type") ?? "runtime", Error(error), String(error, "type") == "interrupted", (int?)Number(error, "status"));
}
