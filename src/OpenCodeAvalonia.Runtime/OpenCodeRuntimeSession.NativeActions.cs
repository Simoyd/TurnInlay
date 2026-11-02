using System.Globalization;
using System.Net;
using System.Text.Json.Nodes;
using OpenCodeAvalonia.Core;
using static OpenCodeAvalonia.Runtime.NativeJson;

namespace OpenCodeAvalonia.Runtime;

public sealed partial class OpenCodeRuntimeSession
{
    private async Task LoadCatalogAsync(CancellationToken cancellationToken)
    {
        await _catalogGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var providers = await RequestAsync(HttpMethod.Get, LocationPath("/api/provider"), null, cancellationToken).ConfigureAwait(false);
            var models = await RequestAsync(HttpMethod.Get, LocationPath("/api/model"), null, cancellationToken).ConfigureAwait(false);
            var effectiveDefault = await RequestAsync(HttpMethod.Get, LocationPath("/api/model/default"), null, cancellationToken).ConfigureAwait(false);
            var agents = await RequestAsync(HttpMethod.Get, LocationPath("/api/agent"), null, cancellationToken).ConfigureAwait(false);
            var commands = await RequestAsync(HttpMethod.Get, LocationPath("/api/command"), null, cancellationToken).ConfigureAwait(false);
            foreach (var response in new[] { providers, models, effectiveDefault, agents, commands }) EnsureLocation(response["location"]);
            var names = Objects(providers["data"]).ToDictionary(p => String(p, "id")!, p => String(p, "name"));
            // Whitelist display facts. Never retain provider request headers, settings, bodies or credentials.
            var options = Objects(models["data"]).Where(m => Bool(m, "enabled")).Select(m => new OpenCodeModelOption(
                String(m, "providerID")!, String(m, "id")!, String(m, "name") ?? String(m, "id")!,
                Objects(m["variants"]).Select(v => String(v, "id")!).ToArray(),
                Objects(m["variants"]).Any() || m["capabilities"]?["output"] is JsonArray output && output.Any(n => n?.ToString() == "reasoning"))
            { ProviderName = names.GetValueOrDefault(String(m, "providerID")!) ?? String(m, "providerID")!, ContextWindowTokens = Number(m["limit"], "context") }).ToArray();
            var agentOptions = Objects(agents["data"]).Select(a => new OpenCodeAgentOption(String(a, "id")!, String(a, "description"),
                String(a, "mode") switch { "subagent" => OpenCodeAgentMode.Subagent, "all" => OpenCodeAgentMode.All, _ => OpenCodeAgentMode.Primary }, true, Bool(a, "hidden"))
                { Color = String(a, "color"), DefaultModel = Model(a["model"]), DefaultVariant = String(a["model"], "variant") }).ToArray();
            var commandOptions = Objects(commands["data"]).Select(c => new OpenCodeCommandOption(String(c, "name")!, String(c, "description"), OpenCodeCommandSource.RuntimeCommand)).ToArray();
            lock (_sync)
            {
                _bootstrap = new(OpenCodeRuntimeRouteSupport.Supported, OpenCodeRuntimeRouteSupport.Supported,
                    OpenCodeRuntimeRouteSupport.Supported, options, Model(effectiveDefault["data"]), agentOptions, commandOptions);
                if (_initialized && _baselineEvents is null) PublishState();
            }
            Notify(OpenCodeSessionChangeKind.Capabilities);
        }
        finally { _catalogGate.Release(); }
    }

    public Task SetModelAsync(OpenCodeModelSelection selection, CancellationToken cancellationToken = default) => RunOperationAsync(token => SelectAsync(selection, selection.Variant, null, token), cancellationToken);
    public Task SetVariantAsync(string? variant, CancellationToken cancellationToken = default) => RunOperationAsync(token =>
        SelectAsync((_model ?? throw new InvalidOperationException("Select a model first.")) with { Variant = variant }, variant, null, token), cancellationToken);
    public Task SetAgentAsync(string agentName, CancellationToken cancellationToken = default) => RunOperationAsync(token => SelectAsync(null, null, agentName, token), cancellationToken);

    private async Task SelectAsync(OpenCodeModelSelection? model, string? variant, string? agent, CancellationToken token)
    {
        if (model is null && variant is not null) model = (_model ?? throw new InvalidOperationException("Select a model first.")) with { Variant = variant };
        if (model is not null)
        {
            if (variant is not null) model = model with { Variant = variant };
            var option = _bootstrap.Models.FirstOrDefault(m => m.ProviderId == model.ProviderId && m.ModelId == model.ModelId)
                ?? throw new ArgumentException("The selected native model is not available.");
            if (model.Variant is not null && !option.Variants.Contains(model.Variant)) throw new ArgumentException("The selected model variant is not available.");
            if (SessionId.Length > 0) await RequestAsync(HttpMethod.Post, SessionPath("/model"), new JsonObject { ["model"] = NativeJson.Model(model) }, token).ConfigureAwait(false);
            lock (_sync) { _model = model; _native.Info["model"] = NativeJson.Model(model); }
        }
        if (agent is not null)
        {
            if (!_bootstrap.Agents.Any(a => a.Name == agent && a.IsPrimarySelectable)) throw new ArgumentException("The selected native agent is not available.");
            if (SessionId.Length > 0) await RequestAsync(HttpMethod.Post, SessionPath("/agent"), new { agent }, token).ConfigureAwait(false);
            lock (_sync) { _agent = agent; _native.Info["agent"] = agent; }
        }
        lock (_sync) PublishState();
        Notify(OpenCodeSessionChangeKind.Capabilities);
    }

    private static JsonObject PromptBody(OpenCodePromptSubmission submission)
    {
        var textParts = submission.Parts.OfType<OpenCodePromptTextPart>().ToArray();
        var body = new JsonObject { ["text"] = textParts.Length > 0 ? string.Concat(textParts.Select(p => p.Text)) : submission.Text };
        var files = new JsonArray();
        foreach (var file in submission.Parts.OfType<OpenCodePromptFilePart>()) files.Add(PromptFile(file.Url, file.FileName));
        if (files.Count == 0) foreach (var file in submission.Attachments) files.Add(PromptFile(file.Url, file.FileName));
        if (files.Count > 0) body["files"] = files;
        var agents = new JsonArray();
        foreach (var agent in submission.Parts.OfType<OpenCodePromptAgentMentionPart>()) agents.Add(new JsonObject
        {
            ["name"] = agent.AgentName, ["mention"] = new JsonObject { ["start"] = agent.Start, ["end"] = agent.End, ["text"] = agent.SourceText },
        });
        if (agents.Count > 0) body["agents"] = agents;
        return body;
    }
    private static JsonObject PromptFile(string uri, string? name)
    {
        var result = new JsonObject { ["uri"] = uri };
        if (name is not null) result["name"] = name;
        return result;
    }

    public Task ExecuteCommandAsync(OpenCodeCommandInvocation invocation, CancellationToken cancellationToken = default) => RunOperationAsync(async token =>
    {
        await EnsureSessionAsync(token).ConfigureAwait(false);
        if (!_bootstrap.Commands.Any(c => c.Name == invocation.Name)) throw new ArgumentException("Native command is not available.");
        await SelectAsync(invocation.Model, invocation.Variant, invocation.Agent, token).ConfigureAwait(false);
        var body = PromptBody(new(invocation.Arguments, []) { Parts = invocation.FileParts });
        body["name"] = invocation.Name;
        await RequestAsync(HttpMethod.Post, SessionPath("/command"), body, token).ConfigureAwait(false);
    }, cancellationToken);

    public Task ExecuteShellCommandAsync(OpenCodeShellCommandInvocation invocation, CancellationToken cancellationToken = default) => RunOperationAsync(async token =>
    {
        await EnsureSessionAsync(token).ConfigureAwait(false);
        await SelectAsync(invocation.Model, null, invocation.Agent, token).ConfigureAwait(false);
        await RequestAsync(HttpMethod.Post, SessionPath("/shell"), new { id = CreateId("msg_"), command = invocation.Command }, token).ConfigureAwait(false);
    }, cancellationToken);

    public async Task<IReadOnlyList<OpenCodeFileMentionOption>> SearchFilesAsync(string query, bool includeDirectories = true, int limit = 50, CancellationToken cancellationToken = default)
    {
        if (limit < 1) throw new ArgumentOutOfRangeException(nameof(limit));
        IReadOnlyList<OpenCodeFileMentionOption> result = [];
        await RunOperationAsync(async token =>
        {
            var response = await RequestAsync(HttpMethod.Get, LocationPath($"/api/fs/find?query={Uri.EscapeDataString(query)}&limit={limit}" + (includeDirectories ? "" : "&type=file")), null, token).ConfigureAwait(false);
            EnsureLocation(response["location"]);
            result = Objects(response["data"]).Select(entry => new OpenCodeFileMentionOption(String(entry, "path")!, String(entry, "path")!, String(entry, "type") == "directory")).ToArray();
        }, cancellationToken).ConfigureAwait(false);
        return result;
    }

    public Task<OpenCodeRuntimeActionResult> ExecuteRuntimeActionAsync(OpenCodeRuntimeActionKind action, CancellationToken cancellationToken = default) => ExecuteRuntimeActionAsync(new OpenCodeRuntimeActionInvocation(action), cancellationToken);
    public async Task<OpenCodeRuntimeActionResult> ExecuteRuntimeActionAsync(OpenCodeRuntimeActionInvocation invocation, CancellationToken cancellationToken = default)
    {
        OpenCodeRuntimeActionResult? result = null;
        await RunOperationAsync(async token =>
        {
            if (invocation.Kind is OpenCodeRuntimeActionKind.Share or OpenCodeRuntimeActionKind.Unshare)
                throw new NotSupportedException("Native OpenCode has no session sharing route.");
            await EnsureSessionAsync(token).ConfigureAwait(false);
            if (_native.Running && invocation.Kind != OpenCodeRuntimeActionKind.Compact) throw new InvalidOperationException("Stop the active execution first.");
            switch (invocation.Kind)
            {
                case OpenCodeRuntimeActionKind.Compact:
                    await RequestAsync(HttpMethod.Post, SessionPath("/compact"), new { id = CreateId("msg_"), delivery = "steer" }, token).ConfigureAwait(false);
                    await _events!.DrainAsync(token).ConfigureAwait(false);
                    break;
                case OpenCodeRuntimeActionKind.Undo:
                    var source = invocation.SourceMessageId ?? Messages.LastOrDefault(m => m.Role == OpenCodeMessageRole.User)?.Id
                        ?? throw new InvalidOperationException("No user message to revert.");
                    await RequestAsync(HttpMethod.Post, SessionPath("/revert/stage"), new { messageID = source, files = true }, token).ConfigureAwait(false);
                    await _events!.DrainAsync(token).ConfigureAwait(false);
                    break;
                case OpenCodeRuntimeActionKind.Redo:
                    await RequestAsync(HttpMethod.Delete, SessionPath("/revert"), null, token).ConfigureAwait(false);
                    await _events!.DrainAsync(token).ConfigureAwait(false);
                    break;
                case OpenCodeRuntimeActionKind.Fork:
                    var body = new JsonObject();
                    if (invocation.SourceMessageId is { } before) body["before"] = before;
                    var fork = await RequestAsync(HttpMethod.Post, SessionPath("/fork"), body, token).ConfigureAwait(false);
                    result = new(invocation.Kind, "Session forked") { SessionReference = CatalogItem((JsonObject)fork["data"]!).Reference };
                    break;
            }
            result ??= new(invocation.Kind, invocation.Kind == OpenCodeRuntimeActionKind.Compact ? "Compaction admitted" : "Session updated");
            Notify();
        }, cancellationToken).ConfigureAwait(false);
        return result!;
    }

    public async Task<IReadOnlyList<OpenCodeSessionCatalogItem>> ListSessionsAsync(OpenCodeSessionCatalogQuery? query = null, CancellationToken cancellationToken = default)
    {
        IReadOnlyList<OpenCodeSessionCatalogItem> result = [];
        await RunOperationAsync(async token => result = await ReadCatalogAsync(query, null, token).ConfigureAwait(false), cancellationToken).ConfigureAwait(false);
        return result;
    }
    private async Task<IReadOnlyList<OpenCodeSessionCatalogItem>> ReadCatalogAsync(OpenCodeSessionCatalogQuery? query, string? parent, CancellationToken token)
    {
        if (query?.Limit is <= 0) throw new ArgumentOutOfRangeException(nameof(query));
        var result = new List<OpenCodeSessionCatalogItem>();
        var path = "/api/session?directory=" + Uri.EscapeDataString(_directory) + "&order=desc";
        if (query?.SearchText is { Length: > 0 } search) path += "&search=" + Uri.EscapeDataString(search);
        if (parent is not null) path += "&parentID=" + Uri.EscapeDataString(parent);
        var cursors = new HashSet<string>(StringComparer.Ordinal);
        while (true)
        {
            var response = await RequestAsync(HttpMethod.Get, path, null, token).ConfigureAwait(false);
            var items = Objects(response["data"]).ToArray();
            foreach (var item in items)
            {
                if (!_directories.AreEquivalent(String(item["location"], "directory") ?? "", _directory)) continue;
                result.Add(CatalogItem(item));
                if (query?.Limit is { } limit && result.Count >= limit) return result;
            }
            var cursor = String(response["cursor"], "next");
            if (items.Length == 0 || cursor is null) return result;
            if (!cursors.Add(cursor)) throw new InvalidDataException("Native session catalog repeated a cursor.");
            path = "/api/session?cursor=" + Uri.EscapeDataString(cursor);
        }
    }
    public async Task<OpenCodeSessionCatalogItem?> GetSessionAsync(string sessionId, CancellationToken cancellationToken = default)
    {
        OpenCodeSessionCatalogItem? result = null;
        await RunOperationAsync(async token =>
        {
            try
            {
                var response = await RequestAsync(HttpMethod.Get, "/api/session/" + Uri.EscapeDataString(sessionId), null, token).ConfigureAwait(false);
                var data = (JsonObject)response["data"]!;
                EnsureLocation(data["location"]); result = CatalogItem(data);
            }
            catch (HttpRequestException error) when (error.StatusCode == HttpStatusCode.NotFound) { }
        }, cancellationToken).ConfigureAwait(false);
        return result;
    }
    public async Task<IReadOnlyList<OpenCodeSessionReference>> ListChildSessionsAsync(string sessionId, CancellationToken cancellationToken = default)
    {
        IReadOnlyList<OpenCodeSessionReference> result = [];
        await RunOperationAsync(async token => result = (await ReadCatalogAsync(null, sessionId, token).ConfigureAwait(false)).Select(item => item.Reference).ToArray(), cancellationToken).ConfigureAwait(false);
        return result;
    }
    private static OpenCodeSessionCatalogItem CatalogItem(JsonObject data)
    {
        var nativeOrigin = data["metadata"]?["experimental"]?["subagent"];
        var origin = String(nativeOrigin, "childSessionID") == String(data, "id")
            && String(nativeOrigin, "parentSessionID") == String(data, "parentID")
            && String(nativeOrigin, "parentMessageID") is { } message && String(nativeOrigin, "toolCallID") is { } call
            && String(nativeOrigin, "promptID") is { } prompt
            ? new OpenCodeTaskOrigin(String(data, "parentID")!, message, call, String(data, "id")!, String(nativeOrigin, "agent"), Bool(nativeOrigin, "background"))
                { ChildTurnMessageId = prompt } : null;
        return new(new(String(data, "id")!, String(data, "parentID"), String(data, "title"), String(nativeOrigin, "description"),
            String(data, "agent"), Model(data["model"]), origin?.SourceMessageId, origin?.ToolCallId) { TaskOrigin = origin },
            Time(data["time"]), Time(data["time"], "updated")) { WorkspacePath = String(data["location"], "directory") };
    }

    public Task RespondToApprovalAsync(OpenCodeApprovalDecision decision, CancellationToken cancellationToken = default) => RunOperationAsync(async token =>
    {
        JsonObject request;
        lock (_sync) request = Copy(_native.Permissions.GetValueOrDefault(decision.RequestId) ?? throw new InvalidOperationException("Permission request is no longer pending."));
        if (decision.Reply == OpenCodeApprovalReply.Always)
        {
            // Native 'always' saves project-wide policy. The control's Always remains session-local:
            // append session rules, then resolve this one native request with 'once'.
            JsonArray rules;
            lock (_sync) rules = _native.Info["permissions"]?.DeepClone() as JsonArray ?? new();
            var resources = request["save"] as JsonArray ?? request["resources"] as JsonArray ?? new();
            foreach (var resource in resources) rules.Add(new JsonObject { ["action"] = String(request, "action"), ["resource"] = resource?.DeepClone(), ["effect"] = "allow" });
            await RequestAsync(HttpMethod.Patch, SessionPath(), new JsonObject { ["permissions"] = rules.DeepClone() }, token).ConfigureAwait(false);
            lock (_sync) _native.Info["permissions"] = rules;
        }
        var body = new JsonObject { ["decision"] = decision.Reply == OpenCodeApprovalReply.Reject ? "reject" : "once" };
        if (decision.Message is { } message) body["message"] = message;
        await RequestAsync(HttpMethod.Post, SessionPath("/permission/" + Uri.EscapeDataString(decision.RequestId) + "/reply"), body, token).ConfigureAwait(false);
        await _events!.DrainAsync(token).ConfigureAwait(false);
        lock (_sync)
        {
            _native.ResolvePermission(decision.RequestId, decision.Reply.ToString().ToLowerInvariant());
            PublishState();
        }
        Notify();
        await SaveApprovalHistoryAsync(token).ConfigureAwait(false);
    }, cancellationToken);

    private static IEnumerable<JsonObject> InteractiveFields(JsonObject form) => Objects(form["fields"]).Where(f => !Bool(f, "hidden"));
    private static OpenCodeQuestionRequest NormalizeForm(JsonObject form) => new(String(form, "id")!, String(form, "sessionID")!,
        InteractiveFields(form).Select(field => new OpenCodeQuestionPrompt(String(field, "title") ?? String(form, "title") ?? "Question",
            String(field, "description") ?? String(field, "title") ?? String(field, "key")!,
            String(field, "type") == "boolean" ? [new("true", "Yes"), new("false", "No")]
                : Objects(field["options"]).Select(option => new OpenCodeQuestionOption(String(option, "label") ?? String(option, "value")!, String(option, "description") ?? "")).ToArray(),
            String(field, "type") == "multiselect", Bool(field, "custom") || field["options"] is null && String(field, "type") != "external")).ToArray(),
        String(form["metadata"]?["tool"], "id"), String(form["metadata"]?["tool"], "messageID"));

    public Task RespondToQuestionAsync(OpenCodeQuestionResponse response, CancellationToken cancellationToken = default) => RunOperationAsync(async token =>
    {
        JsonObject form;
        lock (_sync) form = Copy(_native.Forms.GetValueOrDefault(response.RequestId) ?? throw new InvalidOperationException("Form is no longer pending."));
        var answer = FormAnswer(form, response);
        await RequestAsync(HttpMethod.Post, SessionPath("/form/" + Uri.EscapeDataString(response.RequestId) + "/reply"), new JsonObject { ["answer"] = answer }, token).ConfigureAwait(false);
        lock (_sync) { _native.Forms.Remove(response.RequestId); PublishState(); }
        Notify();
    }, cancellationToken);

    private static JsonObject FormAnswer(JsonObject form, OpenCodeQuestionResponse response)
    {
        var answer = new JsonObject();
        var index = 0;
        foreach (var field in Objects(form["fields"]))
        {
            var hidden = Bool(field, "hidden");
            var values = hidden ? [] : response.Answers.ElementAtOrDefault(index++) ?? [];
            var key = String(field, "key")!;
            if (String(field, "type") == "external") continue;
            var active = Objects(field["when"]).All(condition =>
            {
                var previous = answer[String(condition, "key")!];
                if (previous is null) return false;
                var equal = previous is JsonArray selections ? selections.Any(value => JsonNode.DeepEquals(value, condition["value"])) : JsonNode.DeepEquals(previous, condition["value"]);
                return String(condition, "op") == "neq" ? !equal : equal;
            });
            if (!active) continue;
            if (hidden || values.Count == 0)
            {
                if (field["default"] is { } fallback) answer[key] = fallback.DeepClone();
                else if (Bool(field, "required")) throw new ArgumentException($"An answer is required for '{key}'.");
                continue;
            }
            string Value(string label) => Objects(field["options"]).Where(option => String(option, "label") == label).Select(option => String(option, "value")!).FirstOrDefault() ?? label;
            answer[key] = String(field, "type") switch
            {
                "multiselect" => new JsonArray(values.Select(value => (JsonNode?)JsonValue.Create(Value(value))).ToArray()),
                "boolean" => JsonValue.Create(bool.Parse(values[0])),
                "integer" => JsonValue.Create(long.Parse(values[0], CultureInfo.InvariantCulture)),
                "number" => JsonValue.Create(double.Parse(values[0], CultureInfo.InvariantCulture)),
                _ => JsonValue.Create(Value(values[0])),
            };
        }
        return answer;
    }
    public Task RejectQuestionAsync(string requestId, CancellationToken cancellationToken = default) => RunOperationAsync(async token =>
    {
        lock (_sync) if (!_native.Forms.ContainsKey(requestId)) throw new InvalidOperationException("Form is no longer pending.");
        await RequestAsync(HttpMethod.Delete, SessionPath("/form/" + Uri.EscapeDataString(requestId)), null, token).ConfigureAwait(false);
        lock (_sync) { _native.Forms.Remove(requestId); PublishState(); }
        Notify();
    }, cancellationToken);
    public Task<IReadOnlyList<OpenCodeApprovalHistoryRecord>> LoadApprovalHistoryAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (_sync) return Task.FromResult<IReadOnlyList<OpenCodeApprovalHistoryRecord>>(_native.ApprovalHistory.Values.ToArray());
    }
}
