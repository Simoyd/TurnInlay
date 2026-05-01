using OpenCodeAvalonia.Core;

namespace OpenCodeAvalonia.SampleHost;

internal sealed record SampleHostDebugLogEntry(
    string Message,
    IReadOnlyList<SampleHostDebugLogSensitiveField> SensitiveFields)
{
    private static readonly IReadOnlyList<SampleHostDebugLogSensitiveField> NoSensitiveFields = Array.Empty<SampleHostDebugLogSensitiveField>();

    public static SampleHostDebugLogEntry Create(string message)
    {
        return new SampleHostDebugLogEntry(message, NoSensitiveFields);
    }

    public static SampleHostDebugLogEntry Create(string message, IReadOnlyList<SampleHostDebugLogSensitiveField> sensitiveFields)
    {
        return new SampleHostDebugLogEntry(message, sensitiveFields.Count == 0 ? NoSensitiveFields : sensitiveFields);
    }

    public static SampleHostDebugLogEntry CreatePathEntry(string message, params string?[] pathValues)
    {
        return Create(message, CreatePathFields(pathValues));
    }

    public static SampleHostDebugLogEntry CreateExternalOpenEntry(
        string prefix,
        OpenCodeExternalOpenRequest request,
        string suffix = "")
    {
        var fields = new List<SampleHostDebugLogSensitiveField>();
        if (request.Kind == OpenCodeExternalOpenKind.File && !string.IsNullOrWhiteSpace(request.Target))
        {
            fields.Add(SampleHostDebugLogSensitiveField.ExternalOpenTarget(request.Target));
        }

        if (!string.IsNullOrWhiteSpace(request.DisplayContext))
        {
            fields.Add(SampleHostDebugLogSensitiveField.ExternalOpenContext(request.DisplayContext));
        }

        return Create($"{prefix}: {request.Kind} {request.Target}{FormatExternalOpenContext(request)}{suffix}", fields);
    }

    public SampleHostDebugLogEntry WithTimestamp(DateTimeOffset timestamp)
    {
        return this with { Message = $"{timestamp:HH:mm:ss} {Message}" };
    }

    public string ToDiagnosticString(
        string? diagnosticsToken,
        bool includePaths,
        IReadOnlyList<string?> knownPaths)
    {
        var redacted = string.IsNullOrWhiteSpace(diagnosticsToken)
            ? Message
            : Message.Replace(diagnosticsToken, "[diagnostics-token-redacted]", StringComparison.Ordinal);
        if (includePaths)
        {
            return redacted;
        }

        foreach (var field in SensitiveFields.OrderByDescending(field => field.Value.Length))
        {
            if (!string.IsNullOrWhiteSpace(field.Value))
            {
                redacted = redacted.Replace(field.Value, field.RedactedValue, StringComparison.OrdinalIgnoreCase);
            }
        }

        foreach (var knownPath in knownPaths)
        {
            if (!string.IsNullOrWhiteSpace(knownPath))
            {
                redacted = redacted.Replace(knownPath, "[path-redacted]", StringComparison.OrdinalIgnoreCase);
            }
        }

        return redacted;
    }

    private static IReadOnlyList<SampleHostDebugLogSensitiveField> CreatePathFields(IReadOnlyList<string?> pathValues)
    {
        return pathValues
            .Where(path => !string.IsNullOrWhiteSpace(path))
            .Select(path => SampleHostDebugLogSensitiveField.Path(path!))
            .ToArray();
    }

    private static string FormatExternalOpenContext(OpenCodeExternalOpenRequest request)
    {
        var parts = new[]
            {
                string.IsNullOrWhiteSpace(request.SourceSurface) ? null : $"source={request.SourceSurface}",
                string.IsNullOrWhiteSpace(request.SessionId) ? null : $"session={request.SessionId}",
                string.IsNullOrWhiteSpace(request.MessageId) ? null : $"message={request.MessageId}",
                string.IsNullOrWhiteSpace(request.MessagePartId) ? null : $"part={request.MessagePartId}",
                string.IsNullOrWhiteSpace(request.ToolCallId) ? null : $"tool={request.ToolCallId}",
                string.IsNullOrWhiteSpace(request.DisplayContext) ? null : $"context={request.DisplayContext}",
            }
            .Where(part => part is not null)
            .ToArray();

        return parts.Length == 0 ? string.Empty : $" ({string.Join(", ", parts)})";
    }
}

internal sealed record SampleHostDebugLogSensitiveField(string Value, string RedactedValue)
{
    public static SampleHostDebugLogSensitiveField Path(string value)
    {
        return new SampleHostDebugLogSensitiveField(value, "[path-redacted]");
    }

    public static SampleHostDebugLogSensitiveField ExternalOpenTarget(string value)
    {
        return new SampleHostDebugLogSensitiveField(value, "[external-open-target-redacted]");
    }

    public static SampleHostDebugLogSensitiveField ExternalOpenContext(string value)
    {
        return new SampleHostDebugLogSensitiveField(value, "[external-open-context-redacted]");
    }
}
