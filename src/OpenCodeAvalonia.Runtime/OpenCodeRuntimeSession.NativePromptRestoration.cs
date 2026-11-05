using System.Net;
using System.Text.Json.Nodes;
using OpenCodeAvalonia.Core;
using static OpenCodeAvalonia.Runtime.NativeJson;

namespace OpenCodeAvalonia.Runtime;

public sealed partial class OpenCodeRuntimeSession
{
    // Called under _sync. Only currently presented canonical delivered sources are eligible.
    private JsonObject? FindDeliveredActionSource(string id)
    {
        if (_native.Inbox.ContainsKey(id) || _retiredTranscriptOwners.Contains(id) || _stagedRetiredOwners.Contains(id)) return null;
        var message = _native.Messages.GetValueOrDefault(id) ?? _selectedNative?.Messages.GetValueOrDefault(id);
        return String(message, "type") == "user" ? message : null;
    }

    private string[] DeliveredActionSources() => _native.OrderedMessages()
        .Concat(_selectedNative?.OrderedMessages() ?? Enumerable.Empty<JsonObject>())
        .OrderBy(message => Number(message, "seq"))
        .Select(message => String(message, "id")!).Distinct(StringComparer.Ordinal)
        .Where(id => FindDeliveredActionSource(id) is not null).ToArray();

    private async Task<(OpenCodeEditablePrompt Prompt, string? Warning)> RestoreNativePromptAsync(JsonObject message, bool omitUnavailableMedia, CancellationToken token)
    {
        var parts = new List<OpenCodePromptPart>();
        var missing = false;
        foreach (var file in Objects(message["files"]))
        {
            var mime = String(file, "mime") ?? "application/octet-stream";
            var source = String(file["source"], "type") == "uri" ? String(file["source"], "uri") : null;
            var uri = source ?? (String(file, "data") is { } data ? $"data:{mime};base64,{data}" : String(file, "uri"));
            if (uri?.StartsWith("media:", StringComparison.Ordinal) == true)
            {
                var hash = uri[6..];
                if (hash.Length != 64 || hash.Any(character => !Uri.IsHexDigit(character))) throw new InvalidDataException("Invalid native media reference.");
                using var response = await _client!.GetAsync("/api/experimental/media/" + hash, token).ConfigureAwait(false);
                OpenCodeSidecarConnectionSecurity.EnsureExactResponseUri(new Uri(_client.BaseAddress!, "/api/experimental/media/" + hash), response);
                if (response.StatusCode == HttpStatusCode.NotFound && omitUnavailableMedia) { missing = true; continue; }
                if (!response.IsSuccessStatusCode) throw new HttpRequestException($"Native media read failed ({(int)response.StatusCode}).", null, response.StatusCode);
                uri = $"data:{mime};base64,{Convert.ToBase64String(await response.Content.ReadAsByteArrayAsync(token).ConfigureAwait(false))}";
            }
            if (uri is null) throw new InvalidDataException("Native prompt attachment contents are unavailable.");
            parts.Add(new OpenCodePromptFilePart(uri, mime, String(file, "name"))
            { SourceUri = source, Description = String(file, "description"), Mention = ReadMention(file["mention"]) });
        }
        foreach (var agent in Objects(message["agents"]))
        {
            var mention = ReadMention(agent["mention"]);
            parts.Add(new OpenCodePromptAgentMentionPart(String(agent, "name")!, mention));
        }
        foreach (var skill in Objects(message["skills"])) parts.Add(new OpenCodePromptSkillPart(String(skill, "id")!, ReadMention(skill["mention"])));
        return (new(String(message, "text") ?? "", parts.ToArray()), missing ? "Unavailable stored media was omitted from the restored prompt." : null);
    }

    private static OpenCodePromptMention? ReadMention(JsonNode? mention) => mention is null ? null
        : new(String(mention, "text") ?? "", checked((int)Number(mention, "start")!.Value), checked((int)Number(mention, "end")!.Value));
}
