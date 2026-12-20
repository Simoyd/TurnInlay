namespace TurnInlay.Controls;

internal static class TurnInlayDiagnosticTextRedactor
{
    internal static TurnInlayRedactedTextDiagnosticView? RedactText(string? text, TurnInlayDiagnosticCaptureOptions options)
    {
        if (string.IsNullOrEmpty(text))
        {
            return null;
        }

        var preview = options.IncludeText
            ? text[..Math.Min(text.Length, Math.Max(0, options.MaxTextChars))]
            : null;
        return new TurnInlayRedactedTextDiagnosticView(
            text.Length,
            "disabled",
            preview,
            preview is not null && preview.Length < text.Length);
    }
}
