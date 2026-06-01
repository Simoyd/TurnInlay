using System.Diagnostics;
using OpenCodeAvalonia.Core;

namespace OpenCodeAvalonia.Controls;

internal static class OpenCodeDefaultExternalOpenLauncher
{
    public static Task OpenAsync(OpenCodeExternalOpenRequest request, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!CanOpenByDefault(request))
        {
            return Task.CompletedTask;
        }

        using var _ = Process.Start(new ProcessStartInfo
        {
            FileName = request.Target,
            UseShellExecute = true,
        });

        return Task.CompletedTask;
    }

    internal static bool CanOpenByDefault(OpenCodeExternalOpenRequest request)
    {
        var target = request.Target;
        if (string.IsNullOrWhiteSpace(target)
            || target.IndexOfAny(['\r', '\n', '\0']) >= 0
            || !IsAcceptedControlSurface(request.SourceSurface))
        {
            return false;
        }

        if (request.Kind == OpenCodeExternalOpenKind.Url)
        {
            return Uri.TryCreate(target, UriKind.Absolute, out var urlUri) && IsHttpOrHttps(urlUri);
        }

        if (request.Kind != OpenCodeExternalOpenKind.File || target.StartsWith('<') || target.StartsWith('>'))
        {
            return false;
        }

        if (IsWindowsDrivePath(target))
        {
            return true;
        }

        return !Uri.TryCreate(target, UriKind.Absolute, out var fileUri)
               || string.Equals(fileUri.Scheme, Uri.UriSchemeFile, StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsHttpOrHttps(Uri uri)
    {
        return string.Equals(uri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase)
               || string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsAcceptedControlSurface(string? sourceSurface)
    {
        return string.Equals(sourceSurface, "MarkdownLink", StringComparison.Ordinal)
               || string.Equals(sourceSurface, "FilePart", StringComparison.Ordinal)
               || string.Equals(sourceSurface, "ToolDetail", StringComparison.Ordinal);
    }

    private static bool IsWindowsDrivePath(string target)
    {
        return target.Length >= 3
            && char.IsAsciiLetter(target[0])
            && target[1] == ':'
            && (target[2] == '\\' || target[2] == '/');
    }
}
