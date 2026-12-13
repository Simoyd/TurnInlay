using System.Text.Json.Nodes;
using OpenCodeAvalonia.Core;

namespace OpenCodeAvalonia.Runtime;

internal static class NativeJson
{
    public static bool IsCatalogUpdate(string type) =>
        type is "provider.updated" or "model.updated" or "agent.updated" or "command.updated" or "skill.updated";

    public static string? String(JsonNode? node, string key) => node is JsonObject obj && obj[key] is JsonValue value && value.TryGetValue<string>(out var text) ? text : null;
    public static long? Number(JsonNode? node, string key)
    {
        if (node is not JsonObject obj || obj[key] is not JsonValue value) return null;
        // Parsed wire integers and reducer-created integer fields share one numeric contract.
        if (value.TryGetValue<long>(out var number)) return number;
        return value.TryGetValue<int>(out var integer) ? integer : null;
    }
    public static bool Bool(JsonNode? node, string key) => node is JsonObject obj && obj[key] is JsonValue value && value.TryGetValue<bool>(out var boolean) && boolean;
    public static bool ValidSubagentOrigin(JsonNode? node, string? parentId) => parentId is { Length: > 0 }
        && String(node, "parentSessionID") == parentId
        && new[] { "parentMessageID", "toolCallID", "childSessionID", "promptID", "agent" }
            .All(field => !string.IsNullOrWhiteSpace(String(node, field)))
        && String(node, "description") is not null
        && node?["resumed"] is JsonValue resumed && resumed.TryGetValue<bool>(out _)
        && node?["background"] is JsonValue background && background.TryGetValue<bool>(out _);

    public static OpenCodeSessionReference SubagentReference(JsonNode origin)
    {
        var taskOrigin = new OpenCodeTaskOrigin(String(origin, "parentSessionID")!, String(origin, "parentMessageID")!,
            String(origin, "toolCallID")!, String(origin, "childSessionID")!, String(origin, "agent"), Bool(origin, "background"))
            { ChildTurnMessageId = String(origin, "promptID") };
        return new(taskOrigin.ChildSessionId, taskOrigin.ParentSessionId, String(origin, "description"), String(origin, "description"),
            taskOrigin.Agent, null, taskOrigin.SourceMessageId, taskOrigin.ToolCallId) { TaskOrigin = taskOrigin };
    }

    public static OpenCodeBackgroundOutcome? BackgroundOutcome(string? state) => state switch
    {
        "completed" => OpenCodeBackgroundOutcome.Completed, "error" => OpenCodeBackgroundOutcome.Error,
        "cancelled" or "interrupted" or "superseded" => OpenCodeBackgroundOutcome.Cancelled,
        "compacted" => OpenCodeBackgroundOutcome.Compacted, _ => null,
    };
    public static IEnumerable<JsonObject> Objects(JsonNode? node) => node is JsonArray array ? array.OfType<JsonObject>() : [];
    public static DateTimeOffset Time(JsonNode? node, string key = "created") => DateTimeOffset.FromUnixTimeMilliseconds(Number(node, key) ?? 0);
    public static OpenCodeModelSelection? Model(JsonNode? node) => String(node, "providerID") is { } provider && String(node, "id") is { } id
        // Native ModelResolver reserves "default" for the absence of a variant overlay.
        ? new(provider, id, String(node, "variant") is { } variant && variant != "default" ? variant : null) : null;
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
