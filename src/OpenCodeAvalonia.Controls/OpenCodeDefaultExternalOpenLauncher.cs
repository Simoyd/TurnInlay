using System.Diagnostics;
using OpenCodeAvalonia.Core;

namespace OpenCodeAvalonia.Controls;

internal static class OpenCodeDefaultExternalOpenLauncher
{
    public static OpenCodeExternalOpenRequest CreateDefaultOpenRequest(OpenCodeExternalOpenRequest request, string? workspacePath = null)
    {
        if (request.Kind != OpenCodeExternalOpenKind.File)
        {
            return request;
        }

        var target = StripFileLineSuffix(request.Target);
        if (!string.Equals(target, request.Target, StringComparison.Ordinal))
        {
            request = request with { Target = target };
        }

        if (!string.IsNullOrWhiteSpace(request.ExecutionDirectory))
        {
            workspacePath = request.ExecutionDirectory;
        }

        if (string.IsNullOrWhiteSpace(workspacePath)
            || string.IsNullOrWhiteSpace(target)
            || IsWindowsDrivePath(target)
            || Path.IsPathRooted(target)
            || Uri.TryCreate(target, UriKind.Absolute, out _))
        {
            return request;
        }

        try
        {
            return request with { Target = Path.GetFullPath(target, workspacePath.Trim()) };
        }
        catch (ArgumentException)
        {
            return request;
        }
        catch (NotSupportedException)
        {
            return request;
        }
    }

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

    private static string StripFileLineSuffix(string target)
    {
        if (string.IsNullOrWhiteSpace(target))
        {
            return target;
        }

        if (!IsWindowsDrivePath(target)
            && Uri.TryCreate(target, UriKind.Absolute, out var uri)
            && !string.Equals(uri.Scheme, Uri.UriSchemeFile, StringComparison.OrdinalIgnoreCase))
        {
            return target;
        }

        target = StripFileLineFragment(target);

        var lastColon = target.LastIndexOf(':');
        if (lastColon < 0 || lastColon == target.Length - 1 || !IsPositiveNumber(target.AsSpan(lastColon + 1)))
        {
            return target;
        }

        var beforeLastColon = target[..lastColon];
        var secondLastColon = beforeLastColon.LastIndexOf(':');
        if (secondLastColon >= 0
            && secondLastColon != 1
            && secondLastColon < beforeLastColon.Length - 1
            && IsPositiveNumber(beforeLastColon.AsSpan(secondLastColon + 1)))
        {
            return beforeLastColon[..secondLastColon];
        }

        return beforeLastColon;
    }

    private static string StripFileLineFragment(string target)
    {
        var fragmentMarker = target.LastIndexOf('#');
        if (fragmentMarker < 0
            || fragmentMarker == target.Length - 1
            || !IsLineFragment(target.AsSpan(fragmentMarker + 1)))
        {
            return target;
        }

        return target[..fragmentMarker];
    }

    private static bool IsLineFragment(ReadOnlySpan<char> fragment)
    {
        if (fragment.Length < 2 || fragment[0] != 'L')
        {
            return false;
        }

        fragment = fragment[1..];
        var lineEnd = ReadPositiveNumber(fragment);
        if (lineEnd <= 0)
        {
            return false;
        }

        fragment = fragment[lineEnd..];
        if (fragment.IsEmpty)
        {
            return true;
        }

        if (fragment[0] == 'C')
        {
            fragment = fragment[1..];
            return ReadPositiveNumber(fragment) == fragment.Length;
        }

        if (fragment[0] != '-')
        {
            return false;
        }

        fragment = fragment[1..];
        if (fragment.Length < 2 || fragment[0] != 'L')
        {
            return false;
        }

        fragment = fragment[1..];
        var endLineEnd = ReadPositiveNumber(fragment);
        return endLineEnd > 0 && endLineEnd == fragment.Length;
    }

    private static int ReadPositiveNumber(ReadOnlySpan<char> value)
    {
        var index = 0;
        var hasNonZero = false;
        while (index < value.Length && char.IsAsciiDigit(value[index]))
        {
            hasNonZero |= value[index] != '0';
            index++;
        }

        return hasNonZero ? index : 0;
    }

    private static bool IsPositiveNumber(ReadOnlySpan<char> value)
    {
        if (value.IsEmpty)
        {
            return false;
        }

        var hasNonZero = false;
        foreach (var character in value)
        {
            if (!char.IsAsciiDigit(character))
            {
                return false;
            }

            hasNonZero |= character != '0';
        }

        return hasNonZero;
    }
}
