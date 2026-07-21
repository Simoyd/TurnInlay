using System.Diagnostics;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace OpenCodeAvalonia.Runtime;

internal sealed partial class OpenCodeCompactionIncidentRecorder
{
    internal const string Schema = "opencode.avalonia.compaction-incident.v1";
    private static readonly HashSet<string> AllowedSidecarFactNames = new(StringComparer.Ordinal)
    {
        "armedBeforeRequest",
        "persistenceFailed",
        "auto",
        "overflow",
        "reason",
        "result",
        "status",
        "bounded",
        "complete",
        "descriptors",
        "resumed",
        "listeners",
        "offered",
        "messages",
        "revisionToken",
    };
    private readonly object _sync = new();
    private readonly string? _filePath;
    private readonly string? _manifestPath;
    private readonly long _startedTimestamp = Stopwatch.GetTimestamp();
    private readonly HashSet<string> _coverage = new(StringComparer.Ordinal);
    private readonly HashSet<string> _classifications = new(StringComparer.Ordinal);
    private long _sequence;
    private long _persistedThroughSequence;
    private long _importedSidecarSequence;
    private bool _persistenceFailed;

    private OpenCodeCompactionIncidentRecorder(string? root)
    {
        ActionToken = $"ocac-{Guid.NewGuid():N}"[..29];
        if (string.IsNullOrWhiteSpace(root) || !Path.IsPathFullyQualified(root))
        {
            _persistenceFailed = true;
            return;
        }

        try
        {
            var normalizedRoot = Path.GetFullPath(root);
            Directory.CreateDirectory(normalizedRoot);
            RestrictDirectoryPermissions(normalizedRoot);
            _filePath = Path.Combine(normalizedRoot, $"{ActionToken}.host.jsonl");
            _manifestPath = Path.Combine(normalizedRoot, $"{ActionToken}.manifest.json");
            Record("compact.action", "armed", new Dictionary<string, object?>
            {
                ["armedBeforeRequest"] = true,
            });
        }
        catch
        {
            _persistenceFailed = true;
        }
    }

    internal string ActionToken { get; }

    internal string? FilePath => _filePath;

    internal bool PersistenceFailed
    {
        get
        {
            lock (_sync)
            {
                return _persistenceFailed;
            }
        }
    }

    internal long PersistedThroughSequence
    {
        get
        {
            lock (_sync)
            {
                return _persistedThroughSequence;
            }
        }
    }

    internal static OpenCodeCompactionIncidentRecorder Start(string? root)
    {
        return new OpenCodeCompactionIncidentRecorder(root);
    }

    internal static bool IsRelevantEventType(string? eventType)
    {
        return eventType is "session.status" or "session.compacted" or "session.transcript.reconciled";
    }

    internal void Record(
        string layer,
        string action,
        IReadOnlyDictionary<string, object?>? facts = null,
        string? eventType = null,
        string? rawEventId = null,
        long? connectionEpoch = null,
        long? eventOrdinal = null)
    {
        if (!IsSafeText(layer) || !IsSafeText(action) || eventType is not null && !IsSafeText(eventType))
        {
            return;
        }

        lock (_sync)
        {
            var sequence = ++_sequence;
            var record = new Dictionary<string, object?>(StringComparer.Ordinal)
            {
                ["schema"] = Schema,
                ["source"] = "host",
                ["actionToken"] = ActionToken,
                ["sequence"] = sequence,
                ["elapsedMs"] = Math.Round(Stopwatch.GetElapsedTime(_startedTimestamp).TotalMilliseconds, 3),
                ["layer"] = layer,
                ["action"] = action,
            };
            if (eventType is not null)
            {
                record["eventType"] = eventType;
            }

            if (!string.IsNullOrWhiteSpace(rawEventId))
            {
                record["eventToken"] = Opaque("event", rawEventId);
            }

            if (connectionEpoch is >= 0)
            {
                record["connectionEpoch"] = connectionEpoch.Value;
            }

            if (eventOrdinal is >= 0)
            {
                record["eventOrdinal"] = eventOrdinal.Value;
            }

            var safeFacts = SanitizeFacts(facts);
            if (safeFacts.Count > 0)
            {
                record["facts"] = safeFacts;
            }

            ObserveCoverageLocked(layer, action, safeFacts);
            AppendLocked(record, sequence);
        }
    }

    internal void ImportSidecarFragment(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object
            || !root.TryGetProperty("schema", out var schema)
            || !string.Equals(schema.GetString(), Schema, StringComparison.Ordinal)
            || !root.TryGetProperty("actionToken", out var actionToken)
            || !string.Equals(actionToken.GetString(), ActionToken, StringComparison.Ordinal)
            || !root.TryGetProperty("records", out var records)
            || records.ValueKind != JsonValueKind.Array)
        {
            Record("sidecar.fragment", "rejected", new Dictionary<string, object?> { ["reason"] = "invalid-shape" });
            return;
        }

        var imported = 0;
        foreach (var item in records.EnumerateArray())
        {
            if (!TryReadNonNegativeInt64(item, "sequence", out var sidecarSequence)
                || sidecarSequence <= _importedSidecarSequence
                || !TryReadSafeString(item, "layer", out var layer)
                || !TryReadSafeString(item, "action", out var action))
            {
                continue;
            }

            var facts = new Dictionary<string, object?>(StringComparer.Ordinal)
            {
                ["sidecarSequence"] = sidecarSequence,
            };
            if (item.TryGetProperty("facts", out var sourceFacts) && sourceFacts.ValueKind == JsonValueKind.Object)
            {
                foreach (var fact in sourceFacts.EnumerateObject())
                {
                    if (!AllowedSidecarFactNames.Contains(fact.Name)
                        || !TryReadSafeScalar(fact.Value, out var value))
                    {
                        continue;
                    }

                    facts[fact.Name] = value;
                }
            }

            var eventType = TryReadSafeString(item, "eventType", out var parsedEventType) ? parsedEventType : null;
            var eventToken = TryReadSafeString(item, "eventToken", out var parsedEventToken) ? parsedEventToken : null;
            Record($"sidecar.{layer}", action, facts, eventType, rawEventId: null);
            if (eventToken is not null)
            {
                Record("sidecar.correlation", "event-token", new Dictionary<string, object?>
                {
                    ["sidecarSequence"] = sidecarSequence,
                    ["eventToken"] = eventToken,
                });
            }

            _importedSidecarSequence = sidecarSequence;
            imported++;
        }

        var persistenceFailed = root.TryGetProperty("persistenceFailed", out var failed)
            && failed.ValueKind is JsonValueKind.True;
        Record("sidecar.fragment", "captured", new Dictionary<string, object?>
        {
            ["imported"] = imported,
            ["sidecarPersistenceFailed"] = persistenceFailed,
            ["sidecarSequence"] = _importedSidecarSequence,
        });
    }

    internal string Opaque(string kind, string raw)
    {
        if (!IsSafeText(kind) || string.IsNullOrEmpty(raw))
        {
            return "invalid";
        }

        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes($"{ActionToken}\0{kind}\0{raw}"));
        return $"{kind}:{Convert.ToHexString(bytes.AsSpan(0, 8)).ToLowerInvariant()}";
    }

    private void AppendLocked(IReadOnlyDictionary<string, object?> record, long sequence)
    {
        if (_filePath is null)
        {
            _persistenceFailed = true;
            return;
        }

        try
        {
            var line = JsonSerializer.Serialize(record) + "\n";
            using var stream = new FileStream(
                _filePath,
                FileMode.Append,
                FileAccess.Write,
                FileShare.ReadWrite | FileShare.Delete,
                4_096,
                FileOptions.WriteThrough);
            RestrictFilePermissions(_filePath);
            var bytes = Encoding.UTF8.GetBytes(line);
            stream.Write(bytes);
            stream.Flush(flushToDisk: false);
            _persistedThroughSequence = sequence;
            WriteManifestLocked();
        }
        catch
        {
            _persistenceFailed = true;
        }
    }

    private void ObserveCoverageLocked(
        string layer,
        string action,
        IReadOnlyDictionary<string, object?> facts)
    {
        var coverage = layer switch
        {
            _ when layer.StartsWith("sidecar.compaction", StringComparison.Ordinal)
                || layer.StartsWith("sidecar.session.status", StringComparison.Ordinal)
                || layer.StartsWith("sidecar.transcript.index", StringComparison.Ordinal) => "A",
            _ when layer.StartsWith("sidecar.event.v2", StringComparison.Ordinal)
                || layer.StartsWith("sidecar.global.bus", StringComparison.Ordinal)
                || layer.StartsWith("sidecar.route.global", StringComparison.Ordinal) => "B",
            _ when layer.StartsWith("hub.", StringComparison.Ordinal) => "C",
            _ when layer is "runtime.callback" or "runtime.state" => "D",
            _ when layer.StartsWith("runtime.window", StringComparison.Ordinal) => "E",
            _ when layer is "runtime.notification" or "control.sync" => "F",
            _ when layer == "control.projection" => "G",
            _ => null,
        };
        if (coverage is not null)
        {
            _coverage.Add(coverage);
        }

        if (layer == "runtime.window-merge"
            && action == "applied"
            && facts.TryGetValue("completeToStale", out var completeToStale)
            && completeToStale is true)
        {
            _classifications.Add("E-complete-to-stale");
        }

        if (layer == "runtime.state"
            && action == "applied"
            && facts.TryGetValue("status", out var status)
            && string.Equals(status as string, "idle", StringComparison.Ordinal)
            && facts.TryGetValue("reason", out var reason)
            && reason is string reasonText
            && reasonText is "active-tool" or "submit-handoff" or "unfinished-turn" or "retry" or "upstream-busy")
        {
            _classifications.Add($"D-idle-{reasonText}");
        }

        if (layer == "control.projection" && action == "row-removed")
        {
            _classifications.Add("G-row-removed");
        }
    }

    private void WriteManifestLocked()
    {
        if (_manifestPath is null)
        {
            return;
        }

        var coverage = new Dictionary<string, bool>(StringComparer.Ordinal);
        string? firstUnobserved = null;
        foreach (var item in new[] { "A", "B", "C", "D", "E", "F", "G" })
        {
            var observed = _coverage.Contains(item);
            coverage[item] = observed;
            firstUnobserved ??= observed ? null : item;
        }

        var manifest = new Dictionary<string, object?>(StringComparer.Ordinal)
        {
            ["schema"] = Schema,
            ["actionToken"] = ActionToken,
            ["runtimeAssemblyVersion"] = typeof(OpenCodeCompactionIncidentRecorder).Assembly.GetName().Version?.ToString() ?? "unknown",
            ["persistedThroughSequence"] = _persistedThroughSequence,
            ["persistenceFailed"] = _persistenceFailed,
            ["coverage"] = coverage,
            ["firstUnobservedClass"] = firstUnobserved,
            ["classifications"] = _classifications.Order(StringComparer.Ordinal).ToArray(),
            ["omittedRanges"] = Array.Empty<object>(),
            ["droppedRanges"] = Array.Empty<object>(),
            ["recoveryState"] = _coverage.Contains("G") ? "end-to-end-observed" : "recording",
        };
        var temp = _manifestPath + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(manifest));
        RestrictFilePermissions(temp);
        File.Move(temp, _manifestPath, overwrite: true);
        RestrictFilePermissions(_manifestPath);
    }

    private static Dictionary<string, object?> SanitizeFacts(IReadOnlyDictionary<string, object?>? facts)
    {
        var result = new Dictionary<string, object?>(StringComparer.Ordinal);
        if (facts is null)
        {
            return result;
        }

        foreach (var (key, value) in facts)
        {
            if (!IsSafeText(key) || !TryNormalizeSafeScalar(value, out var normalized))
            {
                continue;
            }

            result[key] = normalized;
        }

        return result;
    }

    private static bool TryReadSafeScalar(JsonElement element, out object? value)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.String when IsSafeText(element.GetString()):
                value = element.GetString();
                return true;
            case JsonValueKind.Number when element.TryGetInt64(out var integer) && integer >= 0:
                value = integer;
                return true;
            case JsonValueKind.Number when element.TryGetDouble(out var number) && double.IsFinite(number) && number >= 0:
                value = number;
                return true;
            case JsonValueKind.True:
                value = true;
                return true;
            case JsonValueKind.False:
                value = false;
                return true;
            case JsonValueKind.Null:
                value = null;
                return true;
            default:
                value = null;
                return false;
        }
    }

    private static bool TryNormalizeSafeScalar(object? value, out object? normalized)
    {
        switch (value)
        {
            case null:
                normalized = null;
                return true;
            case string text when IsSafeText(text):
                normalized = text;
                return true;
            case bool boolean:
                normalized = boolean;
                return true;
            case byte or ushort or uint or ulong:
                normalized = value;
                return true;
            case sbyte signed when signed >= 0:
                normalized = signed;
                return true;
            case short signed when signed >= 0:
                normalized = signed;
                return true;
            case int signed when signed >= 0:
                normalized = signed;
                return true;
            case long signed when signed >= 0:
                normalized = signed;
                return true;
            case float number when float.IsFinite(number) && number >= 0:
                normalized = number;
                return true;
            case double number when double.IsFinite(number) && number >= 0:
                normalized = number;
                return true;
            case decimal number when number >= 0:
                normalized = number;
                return true;
            case Enum enumValue:
                var enumText = Convert.ToString(enumValue, CultureInfo.InvariantCulture);
                normalized = IsSafeText(enumText) ? enumText : null;
                return normalized is not null;
            default:
                normalized = null;
                return false;
        }
    }

    private static bool TryReadSafeString(JsonElement element, string propertyName, out string value)
    {
        value = string.Empty;
        if (!element.TryGetProperty(propertyName, out var property)
            || property.ValueKind != JsonValueKind.String
            || !IsSafeText(property.GetString()))
        {
            return false;
        }

        value = property.GetString()!;
        return true;
    }

    private static bool TryReadNonNegativeInt64(JsonElement element, string propertyName, out long value)
    {
        value = 0;
        return element.TryGetProperty(propertyName, out var property)
            && property.ValueKind == JsonValueKind.Number
            && property.TryGetInt64(out value)
            && value >= 0;
    }

    private static bool IsSafeText(string? value)
    {
        return value is not null && SafeTextRegex().IsMatch(value);
    }

    private static void RestrictDirectoryPermissions(string directory)
    {
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(directory, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }
    }

    private static void RestrictFilePermissions(string file)
    {
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(file, UnixFileMode.UserRead | UnixFileMode.UserWrite);
        }
    }

    [GeneratedRegex("\\A[A-Za-z0-9._:-]{1,96}\\z", RegexOptions.CultureInvariant)]
    private static partial Regex SafeTextRegex();
}
