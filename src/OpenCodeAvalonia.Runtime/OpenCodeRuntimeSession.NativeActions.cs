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
        string directory;
        long locationGeneration;
        lock (_sync) { directory = _directory; locationGeneration = _locationGeneration; }
        try
        {
            var providers = await RequestAsync(HttpMethod.Get, LocationPath("/api/provider", directory), null, cancellationToken).ConfigureAwait(false);
            var models = await RequestAsync(HttpMethod.Get, LocationPath("/api/model", directory), null, cancellationToken).ConfigureAwait(false);
            var effectiveDefault = await RequestAsync(HttpMethod.Get, LocationPath("/api/model/default", directory), null, cancellationToken).ConfigureAwait(false);
            var agents = await RequestAsync(HttpMethod.Get, LocationPath("/api/agent", directory), null, cancellationToken).ConfigureAwait(false);
            var commands = await RequestAsync(HttpMethod.Get, LocationPath("/api/command", directory), null, cancellationToken).ConfigureAwait(false);
            var skills = await RequestAsync(HttpMethod.Get, LocationPath("/api/skill", directory), null, cancellationToken).ConfigureAwait(false);
            foreach (var response in new[] { providers, models, effectiveDefault, agents, commands, skills }) EnsureLocation(response["location"], directory);
            var names = ReadUniqueCatalog(providers["data"], "id").ToDictionary(p => String(p, "id")!, p => String(p, "name"));
            var nativeModels = ReadUniqueCatalog(models["data"], "providerID", "id");
            foreach (var model in nativeModels)
            {
                ReadUniqueCatalog(model["variants"], "id");
                if (model["enabled"] is not JsonValue enabled || !enabled.TryGetValue<bool>(out _))
                    throw new InvalidDataException("Native model enabled state is missing.");
            }
            // Whitelist display facts. Never retain provider request headers, settings, bodies or credentials.
            var options = nativeModels.Where(m => Bool(m, "enabled")).Select(m => new OpenCodeModelOption(
                String(m, "providerID")!, String(m, "id")!, String(m, "name") ?? String(m, "id")!,
                Objects(m["variants"]).Select(v => String(v, "id")!).ToArray(),
                Objects(m["variants"]).Any() || m["capabilities"]?["output"] is JsonArray output && output.Any(n => n?.ToString() == "reasoning"))
            { ProviderName = names.GetValueOrDefault(String(m, "providerID")!) ?? String(m, "providerID")!, ContextWindowTokens = Number(m["limit"], "context") }).ToArray();
            var agentOptions = ReadUniqueCatalog(agents["data"], "id").Select(a => new OpenCodeAgentOption(String(a, "id")!, String(a, "description"),
                String(a, "mode") switch { "subagent" => OpenCodeAgentMode.Subagent, "all" => OpenCodeAgentMode.All, _ => OpenCodeAgentMode.Primary }, true, Bool(a, "hidden"))
                { Color = String(a, "color"), DefaultModel = Model(a["model"]), DefaultVariant = String(a["model"], "variant") }).ToArray();
            var commandOptions = ReadUniqueCatalog(commands["data"], "name").Select(c => new OpenCodeCommandOption(String(c, "name")!, String(c, "description"), OpenCodeCommandSource.RuntimeCommand)).ToArray();
            if (effectiveDefault["data"] is { } defaultData && Model(defaultData) is null)
                throw new InvalidDataException("Native default model identity is invalid.");
            lock (_sync)
            {
                if (_disposed || locationGeneration != _locationGeneration || !string.Equals(directory, _directory, StringComparison.Ordinal)) return;
                _bootstrap = new(OpenCodeRuntimeRouteSupport.Supported, OpenCodeRuntimeRouteSupport.Supported,
                    OpenCodeRuntimeRouteSupport.Supported, options, Model(effectiveDefault["data"]), agentOptions, commandOptions)
                { Skills = ReadUniqueCatalog(skills["data"], "id").Select(skill => new OpenCodeSkillOption(String(skill, "id")!, String(skill, "name")!, String(skill, "description"))).ToArray() };
                if (_initialized && _baselineEvents is null) PublishState(OpenCodeSessionChangeKind.Capabilities);
            }
            Notify(OpenCodeSessionChangeKind.Capabilities);
        }
        // A completed move supersedes this read even if the former directory was removed
        // before the response arrived. The move owner loads the new catalog; no request is retried.
        catch (Exception) when (!_lifetime.IsCancellationRequested
            && (locationGeneration != Volatile.Read(ref _locationGeneration) || !string.Equals(directory, _directory, StringComparison.Ordinal))) { }
        finally { _catalogGate.Release(); }
    }

    private static JsonObject[] ReadUniqueCatalog(JsonNode? data, params string[] identityFields)
    {
        if (data is not JsonArray array) throw new InvalidDataException("Native catalog data is not an array.");
        var identities = new HashSet<string>(StringComparer.Ordinal);
        var entries = new List<JsonObject>();
        foreach (var node in array)
        {
            if (node is not JsonObject item) throw new InvalidDataException("Native catalog item is not an object.");
            var identity = string.Concat(identityFields.Select(field => String(item, field) is { Length: > 0 } value
                ? value.Length.ToString(CultureInfo.InvariantCulture) + ":" + value : throw new InvalidDataException("Native catalog identity is missing.")));
            if (!identities.Add(identity)) throw new InvalidDataException("Native catalog contains a duplicate identity.");
            entries.Add(item);
        }
        return entries.ToArray();
    }

    public Task SetModelAsync(OpenCodeModelSelection selection, CancellationToken cancellationToken = default) => RunOperationAsync(token => SelectAsync(selection, selection.Variant, null, token), cancellationToken);
    public Task SetVariantAsync(string? variant, CancellationToken cancellationToken = default) => RunOperationAsync(token =>
        SelectAsync((_model ?? throw new InvalidOperationException("Select a model first.")) with { Variant = variant }, variant, null, token), cancellationToken);
    public Task SetAgentAsync(string agentName, CancellationToken cancellationToken = default) => RunOperationAsync(token => SelectAsync(null, null, agentName, token), cancellationToken);

    private async Task SelectAsync(OpenCodeModelSelection? model, string? variant, string? agent, CancellationToken token)
    {
        var changed = false;
        var agentChanged = agent is not null && agent != _agent;
        if (agent is not null)
        {
            if (!_bootstrap.Agents.Any(a => a.Name == agent && a.IsPrimarySelectable)) throw new ArgumentException("The selected native agent is not available.");
            if (agentChanged)
            {
                if (SessionId.Length > 0) await RequestAsync(HttpMethod.Post, SessionPath("/agent"), new { agent }, token).ConfigureAwait(false);
                lock (_sync) { _agent = agent; _native.Info["agent"] = agent; }
                changed = true;
            }
        }
        if (model is null && variant is not null) model = (_model ?? throw new InvalidOperationException("Select a model first.")) with { Variant = variant };
        if (model is not null)
        {
            if (variant is not null) model = model with { Variant = variant };
            var option = _bootstrap.Models.FirstOrDefault(m => m.ProviderId == model.ProviderId && m.ModelId == model.ModelId)
                ?? throw new ArgumentException("The selected native model is not available.");
            if (model.Variant is not null && !option.Variants.Contains(model.Variant)) throw new ArgumentException("The selected model variant is not available.");
            // Only a confirmed native target is a no-op, not a catalog/preferred fallback.
            // A changed agent is applied first; an explicit model (including null variant)
            // must still win over any agent-default selection.
            bool same;
            lock (_sync) same = !agentChanged && Model(_native.Info["model"]) == model;
            if (!same)
            {
                if (SessionId.Length > 0) await RequestAsync(HttpMethod.Post, SessionPath("/model"), new JsonObject { ["model"] = NativeJson.Model(model) }, token).ConfigureAwait(false);
                lock (_sync) { _model = model; _native.Info["model"] = NativeJson.Model(model); }
                changed = true;
            }
        }
        if (changed)
        {
            lock (_sync) PublishState(OpenCodeSessionChangeKind.Capabilities);
            Notify(OpenCodeSessionChangeKind.Capabilities);
        }
    }

    private JsonObject PromptBody(OpenCodePromptSubmission submission)
    {
        var body = new JsonObject { ["text"] = submission.Text };
        var files = new JsonArray();
        foreach (var file in submission.Parts.OfType<OpenCodePromptFilePart>().Concat(submission.Attachments.Select(OpenCodeEditablePrompts.File)))
        {
            if (file.IsHostLocal && !file.Url.StartsWith("data:", StringComparison.OrdinalIgnoreCase) && AcquisitionKind != OpenCodeRuntimeAcquisitionKind.BuiltInCurrentRid)
                throw new NotSupportedException("A host-local directory cannot be sent to a different filesystem. Choose a server directory mention instead.");
            var value = PromptFile(file.Url, file.FileName);
            if (file.Description is not null) value["description"] = file.Description;
            if (file.Mention is { } mention) value["mention"] = NativeMention(mention);
            // Host-local provenance is meaningful only to a server in the same filesystem namespace.
            if (file.SourceUri is not null && (!file.IsHostLocal || AcquisitionKind == OpenCodeRuntimeAcquisitionKind.BuiltInCurrentRid))
                value["source"] = new JsonObject { ["type"] = "uri", ["uri"] = file.SourceUri };
            files.Add(value);
        }
        if (files.Count > 0) body["files"] = files;
        var agents = new JsonArray();
        foreach (var agent in submission.Parts.OfType<OpenCodePromptAgentMentionPart>())
        {
            var value = new JsonObject { ["name"] = agent.AgentName };
            if (agent.Mention is { } mention) value["mention"] = NativeMention(mention);
            agents.Add(value);
        }
        if (agents.Count > 0) body["agents"] = agents;
        var skills = new JsonArray();
        foreach (var skill in submission.Parts.OfType<OpenCodePromptSkillPart>())
        {
            var value = new JsonObject { ["id"] = skill.Id };
            if (skill.Mention is { } mention) value["mention"] = NativeMention(mention);
            skills.Add(value);
        }
        if (skills.Count > 0) body["skills"] = skills;
        return body;
    }
    private static JsonObject NativeMention(OpenCodePromptMention mention) => new() { ["start"] = mention.Start, ["end"] = mention.End, ["text"] = mention.Text };
    private static JsonObject PromptFile(string uri, string? name)
    {
        var result = new JsonObject { ["uri"] = uri };
        if (name is not null) result["name"] = name;
        return result;
    }

    public Task ExecuteCommandAsync(OpenCodeCommandInvocation invocation, CancellationToken cancellationToken = default) => RunOperationAsync(async token =>
    {
        if (!_bootstrap.Commands.Any(c => c.Name == invocation.Name)) throw new ArgumentException("Native command is not available.");
        await EnsureSessionAsync(token).ConfigureAwait(false);
        await SelectAsync(invocation.Model, invocation.Variant, invocation.Agent, token).ConfigureAwait(false);
        var body = PromptBody(new(invocation.Arguments, []) { Parts = invocation.Parts });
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
        return await RunDiscoveryAsync<IReadOnlyList<OpenCodeFileMentionOption>>(async (directory, token) =>
        {
            var response = await RequestAsync(HttpMethod.Get, LocationPath($"/api/fs/find?query={Uri.EscapeDataString(query)}&limit={limit}" + (includeDirectories ? "" : "&type=file"), directory), null, token).ConfigureAwait(false);
            EnsureLocation(response["location"], directory);
            return Objects(response["data"]).Select(entry => new OpenCodeFileMentionOption(String(entry, "path")!, String(entry, "path")!, String(entry, "type") == "directory")).ToArray();
        }, [], cancellationToken).ConfigureAwait(false);
    }

    public Task<OpenCodeRuntimeActionResult> ExecuteRuntimeActionAsync(OpenCodeRuntimeActionKind action, CancellationToken cancellationToken = default) => ExecuteRuntimeActionAsync(new OpenCodeRuntimeActionInvocation(action), cancellationToken);
    public async Task<OpenCodeRuntimeActionResult> ExecuteRuntimeActionAsync(OpenCodeRuntimeActionInvocation invocation, CancellationToken cancellationToken = default)
    {
        OpenCodeRuntimeActionResult? result = null;
        await RunOperationAsync(async token =>
        {
            if (invocation.Kind is OpenCodeRuntimeActionKind.Share or OpenCodeRuntimeActionKind.Unshare)
                throw new NotSupportedException("Native OpenCode has no session sharing route.");
            if (SessionId.Length == 0) throw new InvalidOperationException("No active session for this action.");
            if (invocation.SourceSessionId is { } expectedSession && expectedSession != SessionId)
                throw new InvalidOperationException("The originating session is no longer active.");
            if (_native.Running && invocation.Kind is not (OpenCodeRuntimeActionKind.Compact or OpenCodeRuntimeActionKind.Undo)) throw new InvalidOperationException("Stop the active execution first.");
            JsonObject? sourceMessage = null;
            OpenCodeEditablePrompt? restored = null;
            string? warning = null;
            if (invocation.Kind is OpenCodeRuntimeActionKind.Undo or OpenCodeRuntimeActionKind.Fork
                && (invocation.Kind == OpenCodeRuntimeActionKind.Undo || invocation.SourceMessageId is not null))
            {
                lock (_sync)
                {
                    var id = invocation.SourceMessageId ?? DeliveredActionSources().LastOrDefault();
                    sourceMessage = id is null ? null : FindDeliveredActionSource(id);
                    if (sourceMessage is null) throw new InvalidOperationException("The retained delivered user message is no longer available.");
                    sourceMessage = Copy(sourceMessage);
                }
                (restored, warning) = await RestoreNativePromptAsync(sourceMessage, invocation.Kind == OpenCodeRuntimeActionKind.Undo, token).ConfigureAwait(false);
                lock (_sync) if (FindDeliveredActionSource(String(sourceMessage, "id")!) is null)
                    throw new InvalidOperationException("The action source was retired during restoration.");
            }
            switch (invocation.Kind)
            {
                case OpenCodeRuntimeActionKind.Compact:
                    await RequestAsync(HttpMethod.Post, SessionPath("/compact"), new { id = CreateId("msg_"), delivery = "steer" }, token).ConfigureAwait(false);
                    await _events!.DrainAsync(token).ConfigureAwait(false);
                    break;
                case OpenCodeRuntimeActionKind.Undo:
                    var source = String(sourceMessage, "id")!;
                    await RequestAsync(HttpMethod.Post, SessionPath("/interrupt"), null, token).ConfigureAwait(false);
                    await RequestAsync(HttpMethod.Post, "/api/experimental/session/" + Uri.EscapeDataString(SessionId) + "/wait", null, token).ConfigureAwait(false);
                    await _events!.DrainAsync(token).ConfigureAwait(false);
                    lock (_sync) if (FindDeliveredActionSource(source) is null) throw new InvalidOperationException("The undo source is no longer available.");
                    await RequestAsync(HttpMethod.Post, SessionPath("/revert/stage"), new { messageID = source, files = true }, token).ConfigureAwait(false);
                    await _events!.DrainAsync(token).ConfigureAwait(false);
                    result = new(invocation.Kind, "Revert staged") { RestoredPrompt = restored, Warning = warning };
                    break;
                case OpenCodeRuntimeActionKind.Redo:
                    if (_native.RevertMessageId is null) throw new InvalidOperationException("No staged revert to restore.");
                    await RequestAsync(HttpMethod.Delete, SessionPath("/revert"), null, token).ConfigureAwait(false);
                    await _events!.DrainAsync(token).ConfigureAwait(false);
                    break;
                case OpenCodeRuntimeActionKind.Fork:
                    var body = new JsonObject();
                    if (invocation.SourceMessageId is { } before) body["before"] = before;
                    var fork = await RequestAsync(HttpMethod.Post, SessionPath("/fork"), body, token).ConfigureAwait(false);
                    if (fork["data"] is not JsonObject forkData || String(forkData, "id") is not { Length: > 0 } forkId || forkId == SessionId
                        || String(forkData["fork"], "sessionID") != SessionId)
                        throw new InvalidDataException("Native fork response does not identify a new fork of the source session.");
                    _ = ReadDirectory(forkData["location"]);
                    result = new(invocation.Kind, "Session forked") { SessionReference = CatalogItem(forkData).Reference, RestoredPrompt = restored };
                    break;
            }
            result ??= new(invocation.Kind, invocation.Kind == OpenCodeRuntimeActionKind.Compact ? "Compaction admitted" : "Session updated");
            Notify();
        }, cancellationToken).ConfigureAwait(false);
        return result!;
    }

    public Task<IReadOnlyList<OpenCodeSessionCatalogItem>> ListSessionsAsync(OpenCodeSessionCatalogQuery? query = null, CancellationToken cancellationToken = default)
        => RunDiscoveryAsync((directory, token) => ReadCatalogAsync(query, null, directory, token), [], cancellationToken);

    private async Task<IReadOnlyList<OpenCodeSessionCatalogItem>> ReadCatalogAsync(OpenCodeSessionCatalogQuery? query, string? parent, string directory, CancellationToken token)
    {
        if (query?.Limit is <= 0) throw new ArgumentOutOfRangeException(nameof(query));
        var result = new List<OpenCodeSessionCatalogItem>();
        var path = "/api/session?order=desc";
        if (parent is null) path += "&directory=" + Uri.EscapeDataString(directory);
        if (query?.SearchText is { Length: > 0 } search) path += "&search=" + Uri.EscapeDataString(search);
        if (parent is not null) path += "&parentID=" + Uri.EscapeDataString(parent);
        var cursors = new HashSet<string>(StringComparer.Ordinal);
        var identities = new HashSet<string>(StringComparer.Ordinal);
        while (true)
        {
            var response = await RequestAsync(HttpMethod.Get, path, null, token).ConfigureAwait(false);
            var items = ReadUniqueCatalog(response["data"], "id");
            foreach (var item in items)
            {
                if (!identities.Add(String(item, "id")!)) throw new InvalidDataException("Native session catalog repeated a session identity.");
                if (parent is null && !_directories.AreEquivalent(ReadDirectory(item["location"]), directory)) continue;
                if (parent is not null && String(item, "parentID") != parent) throw new InvalidDataException("Native child catalog parent mismatch.");
                result.Add(CatalogItem(item));
                if (query?.Limit is { } limit && result.Count >= limit) return result;
            }
            var cursor = String(response["cursor"], "next");
            if (items.Length == 0 || cursor is null) return result;
            if (!cursors.Add(cursor)) throw new InvalidDataException("Native session catalog repeated a cursor.");
            path = "/api/session?cursor=" + Uri.EscapeDataString(cursor);
        }
    }
    public Task<OpenCodeSessionCatalogItem?> GetSessionAsync(string sessionId, CancellationToken cancellationToken = default)
        => RunDiscoveryAsync<OpenCodeSessionCatalogItem?>(async (_, token) =>
        {
            try
            {
                var response = await RequestAsync(HttpMethod.Get, "/api/session/" + Uri.EscapeDataString(sessionId), null, token).ConfigureAwait(false);
                var data = response["data"] as JsonObject;
                if (data is null || String(data, "id") != sessionId) throw new InvalidDataException("Native session response identity does not match the request.");
                _ = ReadDirectory(data["location"]); return CatalogItem(data);
            }
            catch (HttpRequestException error) when (error.StatusCode == HttpStatusCode.NotFound) { return null; }
        }, null, cancellationToken);

    public Task<IReadOnlyList<OpenCodeSessionReference>> ListChildSessionsAsync(string sessionId, CancellationToken cancellationToken = default)
        => RunDiscoveryAsync<IReadOnlyList<OpenCodeSessionReference>>(async (directory, token) =>
            (await ReadCatalogAsync(null, sessionId, directory, token).ConfigureAwait(false)).Select(item => item.Reference).ToArray(), [], cancellationToken);

    private readonly HashSet<Task> _discoveryReads = [];

    private Task<T> RunDiscoveryAsync<T>(Func<string, CancellationToken, Task<T>> read, T retired, CancellationToken cancellationToken)
    {
        Task<T> task;
        lock (_sync)
        {
            EnsureTransport();
            if (!_initialized) throw new InvalidOperationException("Initialize the session first.");
            if (_reconnecting) throw new InvalidOperationException("Native event baseline is being reconciled.");
            task = ReadAsync(_generation, _locationGeneration, SessionId, _directory);
            _discoveryReads.Add(task);
        }
        _ = task.ContinueWith(completed => { lock (_sync) _discoveryReads.Remove(completed); }, CancellationToken.None,
            TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
        return task;

        async Task<T> ReadAsync(long generation, long locationGeneration, string sessionId, string directory)
        {
            // Register ownership before dispatch. These reads do not own mutation admission.
            await Task.Yield();
            using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _lifetime.Token);
            bool Current() => !_disposed && generation == _generation && locationGeneration == _locationGeneration && sessionId == SessionId
                && string.Equals(directory, _directory, StringComparison.Ordinal);
            try
            {
                linked.Token.ThrowIfCancellationRequested();
                lock (_sync) if (!Current()) return retired;
                var result = await read(directory, linked.Token).ConfigureAwait(false);
                linked.Token.ThrowIfCancellationRequested();
                lock (_sync)
                {
                    if (!Current()) return retired;
                    EnsureTransport();
                    if (_reconnecting) return retired;
                    return result;
                }
            }
            catch (Exception) when (!linked.IsCancellationRequested)
            {
                lock (_sync) if (!Current()) return retired;
                throw;
            }
        }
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
        lock (_sync) request = _native.Permissions.GetValueOrDefault(decision.RequestId) ?? throw new InvalidOperationException("Permission request is no longer pending.");
        if (decision.Reply == OpenCodeApprovalReply.Always && request["save"] is not JsonArray { Count: > 0 })
            throw new InvalidOperationException("This native permission request has no proposed project save patterns.");
        var body = new JsonObject { ["decision"] = decision.Reply.ToString().ToLowerInvariant() };
        if (decision.Message is { } message) body["message"] = message;
        await RequestAsync(HttpMethod.Post, SessionPath("/permission/" + Uri.EscapeDataString(decision.RequestId) + "/reply"), body, token).ConfigureAwait(false);
        await _events!.DrainAsync(token).ConfigureAwait(false);
        lock (_sync)
        {
            if (_native.Permissions.GetValueOrDefault(decision.RequestId) is not { } pending || ReferenceEquals(pending, request))
            {
                _native.ResolvePermission(decision.RequestId, decision.Reply.ToString().ToLowerInvariant());
                if (_native.ApprovalHistory.TryGetValue(decision.RequestId, out var history))
                    _native.ApprovalHistory[decision.RequestId] = history with { DecisionMessage = decision.Message };
            }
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
        lock (_sync) form = _native.Forms.GetValueOrDefault(response.RequestId) ?? throw new InvalidOperationException("Form is no longer pending.");
        var answer = FormAnswer(form, response);
        await RequestAsync(HttpMethod.Post, SessionPath("/form/" + Uri.EscapeDataString(response.RequestId) + "/reply"), new JsonObject { ["answer"] = answer }, token).ConfigureAwait(false);
        lock (_sync) { if (ReferenceEquals(form, _native.Forms.GetValueOrDefault(response.RequestId))) _native.Forms.Remove(response.RequestId); PublishState(); }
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
        JsonObject form;
        lock (_sync) form = _native.Forms.GetValueOrDefault(requestId) ?? throw new InvalidOperationException("Form is no longer pending.");
        await RequestAsync(HttpMethod.Delete, SessionPath("/form/" + Uri.EscapeDataString(requestId)), null, token).ConfigureAwait(false);
        lock (_sync) { if (ReferenceEquals(form, _native.Forms.GetValueOrDefault(requestId))) _native.Forms.Remove(requestId); PublishState(); }
        Notify();
    }, cancellationToken);
    public Task<IReadOnlyList<OpenCodeApprovalHistoryRecord>> LoadApprovalHistoryAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (_sync) return Task.FromResult(ApprovalHistory);
    }
}
