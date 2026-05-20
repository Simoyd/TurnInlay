namespace OpenCodeAvalonia.Controls;

internal static class OpenCodeDiagnosticTextRedactor
{
    internal static OpenCodeRedactedTextDiagnosticView? RedactText(string? text, OpenCodeDiagnosticCaptureOptions options)
    {
        if (string.IsNullOrEmpty(text))
        {
            return null;
        }

        var preview = options.IncludeText
            ? text[..Math.Min(text.Length, Math.Max(0, options.MaxTextChars))]
            : null;
        return new OpenCodeRedactedTextDiagnosticView(
            text.Length,
            "disabled",
            preview,
            preview is not null && preview.Length < text.Length);
    }
}
