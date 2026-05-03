using System.Security.Cryptography;
using System.Text;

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
            Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text))).ToLowerInvariant()[..16],
            preview,
            preview is not null && preview.Length < text.Length);
    }
}
