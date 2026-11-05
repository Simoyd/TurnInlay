using OpenCodeAvalonia.Core;

namespace OpenCodeAvalonia.Controls;

internal static class OpenCodeRetainedFileCopy
{
    internal static async Task<string> PrepareAsync(OpenCodeRetainedFile file, CancellationToken token)
    {
        if (file.Base64 is null) throw new InvalidOperationException("Retained attachment contents are unavailable.");
        var directory = Path.Combine(Path.GetTempPath(), "opencode-attachment-" + Guid.NewGuid().ToString("N"));
        try
        {
            token.ThrowIfCancellationRequested();
            var bytes = Convert.FromBase64String(file.Base64);
            Directory.CreateDirectory(directory);
            // Display names and provenance cannot select directories or executable suffixes.
            var extension = file.MimeType.ToLowerInvariant() switch
            {
                "application/pdf" => ".pdf", "image/png" => ".png", "image/jpeg" => ".jpg",
                "image/gif" => ".gif", "image/webp" => ".webp", "image/bmp" => ".bmp",
                "audio/wav" => ".wav", "audio/mpeg" => ".mp3", "video/mp4" => ".mp4",
                var mime when mime.StartsWith("text/", StringComparison.Ordinal) || mime is "application/json" or "application/xml" => ".txt",
                _ => ".bin",
            };
            var path = Path.Combine(directory, "attachment" + extension);
            await File.WriteAllBytesAsync(path, bytes, token).ConfigureAwait(false);
            token.ThrowIfCancellationRequested();
            return path;
        }
        catch
        {
            if (Directory.Exists(directory)) Directory.Delete(directory, true);
            // Never propagate data URI / payload-bearing decoder messages.
            token.ThrowIfCancellationRequested();
            throw new IOException("Unable to prepare an independent copy of retained attachment contents.");
        }
    }
}
