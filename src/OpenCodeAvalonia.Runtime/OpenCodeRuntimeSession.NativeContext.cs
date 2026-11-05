using System.Net;
using System.Text.Json.Nodes;
using OpenCodeAvalonia.Core;
using static OpenCodeAvalonia.Runtime.NativeJson;

namespace OpenCodeAvalonia.Runtime;

public sealed partial class OpenCodeRuntimeSession
{
    private OpenCodeStagedContextStatus _stagedContextStatus = OpenCodeStagedContextStatus.Empty;
    public OpenCodeStagedContextStatus StagedContextStatus => Volatile.Read(ref _stagedContextStatus);

    private string ContextPath(string kind) => "/api/experimental/session/" + Uri.EscapeDataString(SessionId) + "/" + kind;

    public Task StageContextAsync(OpenCodeStagedContext context, CancellationToken cancellationToken = default) => RunOperationAsync(async token =>
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentException.ThrowIfNullOrWhiteSpace(context.Text);
        if (IsBusy) throw new InvalidOperationException("Context can be staged only while the session is idle.");
        var id = string.IsNullOrWhiteSpace(context.Id) ? Guid.NewGuid().ToString("N") : context.Id.Trim();
        // Preserve the advanced seam's existing per-item metadata profile (UTF-16 code units).
        if (id.Length > 4096 || context.Text.Length > 512 * 1024 || (context.Label?.Length ?? 0) > 4096)
            throw new InvalidDataException("The staged context exceeds the supported metadata profile.");
        await EnsureSessionAsync(token).ConfigureAwait(false);
        var body = new JsonObject { ["id"] = id, ["text"] = context.Text };
        if (context.Label is not null) body["label"] = context.Label;
        var response = await CommitContextRequestAsync(HttpMethod.Post, ContextPath("staged-context"),
            body, token).ConfigureAwait(false);
        lock (_sync) { _native.ApplyContextStatus(response["data"]!); Volatile.Write(ref _stagedContextStatus, _native.StagedContextStatus); }
        Notify();
    }, cancellationToken);

    public Task ClearStagedContextAsync(string? contextId = null, CancellationToken cancellationToken = default) => RunOperationAsync(async token =>
    {
        if (SessionId.Length == 0) return;
        var path = ContextPath("staged-context") + (string.IsNullOrWhiteSpace(contextId) ? "" : "?id=" + Uri.EscapeDataString(contextId));
        var response = await CommitContextRequestAsync(HttpMethod.Delete, path, null, token).ConfigureAwait(false);
        lock (_sync) { _native.ApplyContextStatus(response["data"]!); Volatile.Write(ref _stagedContextStatus, _native.StagedContextStatus); }
        Notify();
    }, cancellationToken);

    public Task AppendVisibleContextAsync(OpenCodeVisibleContext context, CancellationToken cancellationToken = default) => RunOperationAsync(async token =>
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentException.ThrowIfNullOrWhiteSpace(context.Text);
        if (IsBusy) throw new InvalidOperationException("Visible context can be appended only while the session is idle.");
        await EnsureSessionAsync(token).ConfigureAwait(false);
        await SelectAsync(context.Model, context.Variant, context.Agent, token).ConfigureAwait(false);
        var metadata = new JsonObject { ["source"] = "host_visible_context" };
        if (!string.IsNullOrWhiteSpace(context.Label)) metadata["label"] = context.Label;
        var response = await CommitContextRequestAsync(HttpMethod.Post, ContextPath("visible-context"),
            new JsonObject { ["id"] = CreateId("msg_"), ["text"] = context.Text, ["metadata"] = metadata }, token,
            maxResponseBytes: 80L * 1024 * 1024).ConfigureAwait(false);
        lock (_sync)
        {
            _native.LoadEntries(new JsonArray(response["data"]!.DeepClone()));
            PublishState();
        }
        Notify();
    }, cancellationToken);

    // Caller cancellation stops before dispatch. After dispatch, the native transaction owns the write;
    // the existing transport deadline/lifetime still applies. Never retry an uncertain context write.
    private async Task<JsonObject> CommitContextRequestAsync(HttpMethod method, string path, object? body, CancellationToken token, long? maxResponseBytes = null)
    {
        token.ThrowIfCancellationRequested();
        lock (_sync)
        {
            EnsureTransport();
            if (_reconnecting) throw new InvalidOperationException("Native event baseline is being reconciled.");
        }
        try
        {
            var response = await RequestAsync(method, path, body, _lifetime.Token, maxResponseBytes).ConfigureAwait(false);
            // A successful HTTP status is not admission proof. Validate the native response
            // inside the uncertain-write boundary, before publishing any success locally.
            if (response["data"] is not JsonObject data) throw new InvalidDataException("Native mutation response data is missing.");
            var sent = body as JsonObject;
            if (path.EndsWith("/prompt", StringComparison.Ordinal))
            {
                if (String(data, "id") != String(sent, "id") || String(data, "sessionID") != SessionId
                    || String(data, "type") != "user" || String(data, "delivery") is not ("queue" or "steer")
                    || String(data["payload"], "text") is null || Number(data["time"], "created") is null)
                    throw new InvalidDataException("Native prompt admission receipt is invalid.");
            }
            else if (path.EndsWith("/visible-context", StringComparison.Ordinal))
            {
                if (Number(data, "seq") is null || String(data["message"], "id") != String(sent, "id")
                    || String(data["message"], "type") != "user" || String(data["message"], "text") != String(sent, "text"))
                    throw new InvalidDataException("Native visible context receipt is invalid.");
            }
            else
            {
                // Staging/clearing return the same body-free status schema as events/baselines.
                OpenCodeNativeSessionState.ReadContextStatus(data);
            }
            return response;
        }
        catch (Exception error) when (error is not HttpRequestException { StatusCode: HttpStatusCode.BadRequest or HttpStatusCode.NotFound or HttpStatusCode.Conflict or HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden })
        {
            lock (_sync) _streamFailure = new IOException("Native context or prompt admission outcome is unknown; recreate the session connection to load authoritative state.");
            throw new IOException("Native context or prompt admission outcome is unknown; no write was retried.", error);
        }
    }
}
