using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using OpenCodeAvalonia.Core;
using static OpenCodeAvalonia.Runtime.NativeJson;

namespace OpenCodeAvalonia.Runtime;

public sealed partial class OpenCodeRuntimeSession
{
    // Native references deliberately use a new namespace. No V1 snapshot discovery/import.
    private string? ReferencePath => !_persistence.Enabled || !_persistence.AutosaveEnabled || string.IsNullOrWhiteSpace(_storageRoot) ? null
        : Path.Combine(_storageRoot, "native-v2", Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(_directory))) + ".json");

    private OpenCodeSessionSnapshot Snapshot() => new(OpenCodeSessionSnapshot.CurrentSchemaVersion, SessionId, DateTimeOffset.UtcNow,
        _configuration.WorkspacePath, State, OpenCodeSessionState.Ready, StatusText, LastError, _model, _model?.Variant, _agent, [], [], Title);

    public Task<OpenCodeSessionSnapshot> ExportSnapshotAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (_sync)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (SessionId.Length == 0) throw new InvalidOperationException("There is no session reference to export.");
            return Task.FromResult(Snapshot());
        }
    }
    public Task ImportSnapshotAsync(OpenCodeSessionSnapshot snapshot, CancellationToken cancellationToken = default) => RunOperationAsync(async token =>
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        if (snapshot.SchemaVersion != OpenCodeSessionSnapshot.CurrentSchemaVersion) throw new InvalidDataException("Only native V2 session references are accepted.");
        if (!_directories.AreEquivalent(snapshot.WorkspacePath, _configuration.WorkspacePath)) throw new InvalidDataException("Snapshot workspace does not match this runtime.");
        if (IsBusy) throw new InvalidOperationException("Stop the active execution before importing a session reference.");
        // Reattach to live native authority, never replay snapshot transcript or cached pending interactions.
        await BindAsync(snapshot.SessionId, false, token).ConfigureAwait(false);
    }, cancellationToken);

    private async Task<string?> ReadAutosaveReferenceAsync(CancellationToken token)
    {
        var path = ReferencePath;
        if (path is null || !File.Exists(path)) return null;
        await using var stream = File.OpenRead(path);
        if (stream.Length > OpenCodeSessionSnapshotEnvelope.MaxSerializedBytes) throw new InvalidDataException("Native session reference exceeds the snapshot limit.");
        var reference = await JsonSerializer.DeserializeAsync<OpenCodeSessionSnapshot>(stream, OpenCodeSessionSnapshotEnvelope.SerializerOptions, token).ConfigureAwait(false);
        if (reference?.SchemaVersion != OpenCodeSessionSnapshot.CurrentSchemaVersion) throw new InvalidDataException("Invalid native session reference version.");
        if (!_directories.AreEquivalent(reference.WorkspacePath, _configuration.WorkspacePath)) throw new InvalidDataException("Native session reference workspace mismatch.");
        return reference.SessionId;
    }
    private async Task SaveReferenceAsync(CancellationToken token)
    {
        var path = ReferencePath;
        if (path is null) return;
        OpenCodeSessionSnapshot snapshot;
        lock (_sync) snapshot = Snapshot();
        OpenCodeSessionSnapshotEnvelope.EnsureWithinSizeLimit(snapshot);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            await File.WriteAllTextAsync(temporary, JsonSerializer.Serialize(snapshot, OpenCodeSessionSnapshotEnvelope.SerializerOptions), token).ConfigureAwait(false);
            File.Move(temporary, path, overwrite: true);
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }

    private OpenCodeManagedWslStateScope? ResolveManagedWslScope()
    {
        if (AcquisitionKind != OpenCodeRuntimeAcquisitionKind.ManagedWsl) return null;
        if (string.IsNullOrWhiteSpace(_storageRoot)) throw new InvalidOperationException("Managed WSL requires a versioned environment storage root.");
        var environment = Directory.GetParent(Path.GetFullPath(_storageRoot))?.FullName;
        if (environment is null || !File.Exists(Path.Combine(environment, "environment-metadata.json")))
            throw new InvalidOperationException("Managed WSL requires environment-metadata.json beside its storage root.");
        using var document = JsonDocument.Parse(File.ReadAllText(Path.Combine(environment, "environment-metadata.json")));
        var source = document.RootElement.TryGetProperty("installId", out var id) && id.ValueKind == JsonValueKind.String ? id.GetString() : Path.GetFileName(environment);
        var label = new StringBuilder();
        foreach (var character in source ?? "environment")
        {
            if (char.IsAsciiLetterOrDigit(character) || character is '.' or '_' or '-') label.Append(char.ToLowerInvariant(character));
            else if (label.Length == 0 || label[^1] != '-') label.Append('-');
        }
        var value = label.ToString().Trim('.', '-', '_');
        if (value.Length > 96) value = value[..96].Trim('.', '-', '_');
        return new(value.Length == 0 ? "environment" : value);
    }

    private void RestoreApprovalHistory()
    {
        if (_native.Info["metadata"]?["ocaApprovalHistory"] is not JsonArray history) return;
        foreach (var node in history)
        {
            var record = node?.Deserialize<OpenCodeApprovalHistoryRecord>();
            if (record is not null && record.SessionId == SessionId) _native.ApprovalHistory[record.RequestId] = record;
        }
    }
    private async Task SaveApprovalHistoryAsync(CancellationToken token)
    {
        JsonObject metadata;
        lock (_sync)
        {
            metadata = _native.Info["metadata"]?.DeepClone() as JsonObject ?? new();
            metadata["ocaApprovalHistory"] = JsonSerializer.SerializeToNode(_native.ApprovalHistory.Values.ToArray());
        }
        await RequestAsync(HttpMethod.Patch, SessionPath(), new JsonObject { ["metadata"] = metadata.DeepClone() }, token).ConfigureAwait(false);
        lock (_sync) _native.Info["metadata"] = metadata;
    }

    private void RecordEvent(JsonObject envelope)
    {
        var data = envelope["data"]!;
        var type = String(envelope, "type");
        _diagnostics.Enqueue(new(++_diagnosticSequence, DateTimeOffset.UtcNow, "native-event", type, true, "applied",
            String(data, "assistantMessageID"), String(data, "id"), null, null,
            DeltaLength: String(data, "delta")?.Length, DirectoryMatched: true,
            GlobalEventLogicalByteCount: Encoding.UTF8.GetByteCount(envelope.ToJsonString()), GlobalEventType: type,
            GlobalEventAcquisitionMode: AcquisitionKind.ToString(), GlobalEventOutcome: "native-reducer"));
        while (_diagnostics.Count > 1000) _diagnostics.Dequeue();
    }
    internal OpenCodeRuntimeDiagnosticSnapshot ExportDiagnosticSnapshot(int historyLimit = 300, bool includeRawPayload = false, int maxPayloadChars = 2000)
    {
        lock (_sync) return new(SessionId, State, StatusText, DateTimeOffset.UtcNow, _diagnostics.TakeLast(Math.Clamp(historyLimit, 0, 1000)).ToArray(), []);
    }
    internal IReadOnlyList<OpenCodeRuntimeGlobalHubDiagnosticFact> ExportGlobalHubDiagnosticHistory()
    {
        lock (_sync) return _diagnostics.Select(e => new OpenCodeRuntimeGlobalHubDiagnosticFact(e.GlobalEventLogicalByteCount, null,
            e.EventType ?? "unknown", AcquisitionKind.ToString(), e.GlobalEventOutcome ?? "unknown", null)).ToArray();
    }
    internal IReadOnlyList<OpenCodeRuntimeTaskMetadataTransition> ExportTaskMetadataTransitions(int historyLimit = 300)
    {
        lock (_sync) return _diagnostics.Where(e => e.EventType?.StartsWith("session.tool.", StringComparison.Ordinal) == true)
            .TakeLast(Math.Clamp(historyLimit, 0, 1000)).Select(e =>
            {
                var tool = Messages.FirstOrDefault(m => m.Id == e.MessageId)?.Parts.OfType<OpenCodeToolMessagePart>().FirstOrDefault(t => t.CallId == e.PartId);
                return new OpenCodeRuntimeTaskMetadataTransition(e.Sequence, e.TimestampUtc, "native", e.EventType!, e.MessageId, null,
                    e.PartId, tool?.Status.ToString(), tool?.ToolName == "task", tool?.Details.Count > 0, false, false, false, false,
                    null, SessionId, "native-child-authority-not-connected");
            }).ToArray();
    }
    internal OpenCodeRuntimePermissionDebugProjection ExportPermissionDebugProjection(string? requestId, string? sessionId, int historyLimit = 80)
    {
        lock (_sync)
        {
            var events = _diagnostics.Where(e => e.EventType is "permission.asked" or "permission.replied").TakeLast(Math.Clamp(historyLimit, 0, 1000)).ToArray();
            var requests = _native.Permissions.Values.Where(p => String(p, "sessionID") == sessionId).ToArray();
            var counts = requests.Select(p => new OpenCodeRuntimePermissionDebugIdCount(String(p, "id")!, 1)).ToArray();
            return new(events.Length, events.LastOrDefault()?.EventType, events.LastOrDefault()?.Action, false, false, events.Length > 0,
                _baselineEvents is null && SessionId.Length > 0, requests.Any(p => String(p, "id") == requestId), requests.Count(p => String(p, "id") == requestId),
                _native.Permissions.Count, null, null, "native-session-only", requests.Length, counts, [], [],
                new(sessionId, 0, 0, 0, []), new("native-child-authority-not-connected", null, null, null, null, false, 0), []);
        }
    }
}
