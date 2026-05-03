using OpenCodeAvalonia.Core;

namespace OpenCodeAvalonia.DebugHost;

internal sealed record DebugHostDebugLogEntry(
    string Message,
    IReadOnlyList<DebugHostDebugLogSensitiveField> SensitiveFields)
{
    private static readonly IReadOnlyList<DebugHostDebugLogSensitiveField> NoSensitiveFields = Array.Empty<DebugHostDebugLogSensitiveField>();

    public static DebugHostDebugLogEntry Create(string message)
    {
        return new DebugHostDebugLogEntry(message, NoSensitiveFields);
    }

    public static DebugHostDebugLogEntry Create(string message, IReadOnlyList<DebugHostDebugLogSensitiveField> sensitiveFields)
    {
        return new DebugHostDebugLogEntry(message, sensitiveFields.Count == 0 ? NoSensitiveFields : sensitiveFields);
    }

    public static DebugHostDebugLogEntry CreatePathEntry(string message, params string?[] pathValues)
    {
        return Create(message, CreatePathFields(pathValues));
    }

    public static DebugHostDebugLogEntry CreateExternalOpenEntry(
        string prefix,
        OpenCodeExternalOpenRequest request,
        string suffix = "")
    {
        var fields = new List<DebugHostDebugLogSensitiveField>();
        if (request.Kind == OpenCodeExternalOpenKind.File && !string.IsNullOrWhiteSpace(request.Target))
        {
            fields.Add(DebugHostDebugLogSensitiveField.ExternalOpenTarget(request.Target));
        }

        if (!string.IsNullOrWhiteSpace(request.DisplayContext))
        {
            fields.Add(DebugHostDebugLogSensitiveField.ExternalOpenContext(request.DisplayContext));
        }

        return Create($"{prefix}: {request.Kind} {request.Target}{FormatExternalOpenContext(request)}{suffix}", fields);
    }

    public DebugHostDebugLogEntry WithTimestamp(DateTimeOffset timestamp)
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

    private static IReadOnlyList<DebugHostDebugLogSensitiveField> CreatePathFields(IReadOnlyList<string?> pathValues)
    {
        return pathValues
            .Where(path => !string.IsNullOrWhiteSpace(path))
            .Select(path => DebugHostDebugLogSensitiveField.Path(path!))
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

internal sealed record DebugHostDebugLogSensitiveField(string Value, string RedactedValue)
{
    public static DebugHostDebugLogSensitiveField Path(string value)
    {
        return new DebugHostDebugLogSensitiveField(value, "[path-redacted]");
    }

    public static DebugHostDebugLogSensitiveField ExternalOpenTarget(string value)
    {
        return new DebugHostDebugLogSensitiveField(value, "[external-open-target-redacted]");
    }

    public static DebugHostDebugLogSensitiveField ExternalOpenContext(string value)
    {
        return new DebugHostDebugLogSensitiveField(value, "[external-open-context-redacted]");
    }
}
