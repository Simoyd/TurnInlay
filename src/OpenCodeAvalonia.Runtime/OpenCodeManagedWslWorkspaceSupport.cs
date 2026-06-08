using System.Diagnostics;

namespace OpenCodeAvalonia.Runtime;

internal static class OpenCodeManagedWslWorkspaceInput
{
    internal static bool IsSupportedManagedUbuntuDistroName(string? distro)
    {
        var rawDistro = distro ?? string.Empty;
        if (ContainsControlCharacter(rawDistro))
        {
            return false;
        }

        distro = rawDistro.Trim();
        return distro.Length > 0
            && (string.Equals(distro, "Ubuntu", StringComparison.Ordinal) || distro.StartsWith("Ubuntu-", StringComparison.Ordinal));
    }

    internal static bool TryNormalizeLinuxWorkspacePath(string? path, out string normalized)
    {
        var rawPath = path ?? string.Empty;
        if (ContainsControlCharacter(rawPath))
        {
            normalized = string.Empty;
            return false;
        }

        normalized = rawPath.Trim();
        if (normalized.Length == 0 || !normalized.StartsWith("/", StringComparison.Ordinal))
        {
            return false;
        }

        if (normalized.Length > 1)
        {
            normalized = normalized.TrimEnd('/');
        }

        return normalized.Length > 0;
    }

    internal static bool ContainsControlCharacter(string value)
    {
        return value.Any(char.IsControl);
    }
}

internal sealed record OpenCodeWslUncPath(string Distro, string LinuxPath)
{
    private const string ExtendedUncPrefix = @"\\?\UNC\";
    private const string UncPrefix = @"\\";

    internal static bool TryParse(string? path, out OpenCodeWslUncPath parsed, out string? errorMessage)
    {
        parsed = new OpenCodeWslUncPath(string.Empty, string.Empty);
        errorMessage = null;

        if (string.IsNullOrWhiteSpace(path))
        {
            errorMessage = "The folder picker did not return a path.";
            return false;
        }

        if (OpenCodeManagedWslWorkspaceInput.ContainsControlCharacter(path))
        {
            errorMessage = "WSL UNC paths cannot contain control characters.";
            return false;
        }

        if (LooksLikeDrivePath(path) || LooksLikeUri(path))
        {
            errorMessage = "Select a WSL UNC path such as \\\\wsl.localhost\\Ubuntu\\home\\user\\repo.";
            return false;
        }

        var remaining = path;
        if (remaining.StartsWith(ExtendedUncPrefix, StringComparison.OrdinalIgnoreCase))
        {
            remaining = remaining[ExtendedUncPrefix.Length..];
        }
        else if (remaining.StartsWith(UncPrefix, StringComparison.Ordinal))
        {
            remaining = remaining[UncPrefix.Length..];
        }
        else
        {
            errorMessage = "Select a WSL UNC path such as \\\\wsl.localhost\\Ubuntu\\home\\user\\repo.";
            return false;
        }

        var providerEnd = remaining.IndexOf('\\', StringComparison.Ordinal);
        if (providerEnd <= 0)
        {
            errorMessage = "WSL UNC path must include a distro share.";
            return false;
        }

        var provider = remaining[..providerEnd];
        if (!string.Equals(provider, "wsl.localhost", StringComparison.OrdinalIgnoreCase)
            && !string.Equals(provider, "wsl$", StringComparison.OrdinalIgnoreCase))
        {
            errorMessage = "Only WSL UNC paths under \\\\wsl.localhost or \\\\wsl$ are supported.";
            return false;
        }

        remaining = remaining[(providerEnd + 1)..];
        var distroEnd = remaining.IndexOf('\\', StringComparison.Ordinal);
        var distro = distroEnd < 0 ? remaining : remaining[..distroEnd];
        if (string.IsNullOrWhiteSpace(distro))
        {
            errorMessage = "WSL UNC path must include a non-empty distro share.";
            return false;
        }

        var pathPart = distroEnd < 0 ? string.Empty : remaining[(distroEnd + 1)..];
        if (pathPart.StartsWith('\\'))
        {
            errorMessage = "WSL UNC path contains an empty or malformed path segment.";
            return false;
        }

        while (pathPart.EndsWith('\\') && pathPart.Length > 0)
        {
            pathPart = pathPart[..^1];
        }

        if (pathPart.Contains(@"\\", StringComparison.Ordinal))
        {
            errorMessage = "WSL UNC path contains an empty or malformed path segment.";
            return false;
        }

        var linuxPath = pathPart.Length == 0 ? "/" : "/" + pathPart.Replace('\\', '/');
        parsed = new OpenCodeWslUncPath(distro, linuxPath);
        return true;
    }

    internal static string? TryCreateSuggestedUnc(string? distro, string? linuxPath)
    {
        var rawDistro = distro ?? string.Empty;
        if (!OpenCodeManagedWslWorkspaceInput.IsSupportedManagedUbuntuDistroName(rawDistro))
        {
            return null;
        }

        distro = rawDistro.Trim();

        if (!OpenCodeManagedWslWorkspaceInput.TryNormalizeLinuxWorkspacePath(linuxPath, out var normalized))
        {
            return null;
        }

        if (string.Equals(normalized, "/", StringComparison.Ordinal))
        {
            return $@"\\wsl.localhost\{distro}";
        }

        return $@"\\wsl.localhost\{distro}\{normalized.TrimStart('/').Replace('/', '\\')}";
    }

    private static bool LooksLikeDrivePath(string path)
    {
        return path.Length >= 2 && char.IsLetter(path[0]) && path[1] == ':';
    }

    private static bool LooksLikeUri(string path)
    {
        return path.Contains("://", StringComparison.Ordinal) || path.StartsWith("file:", StringComparison.OrdinalIgnoreCase);
    }
}

internal interface IOpenCodeManagedWslWorkspaceCommandRunner
{
    Task<OpenCodeManagedWslWorkspaceCommandResult> RunAsync(IReadOnlyList<string> arguments, TimeSpan timeout, CancellationToken cancellationToken);
}

internal sealed record OpenCodeManagedWslWorkspaceCommandResult(int ExitCode, string Output, string Error, bool TimedOut)
{
    internal bool Succeeded => ExitCode == 0 && !TimedOut;

    internal static OpenCodeManagedWslWorkspaceCommandResult Failed(string error) => new(-1, string.Empty, error, TimedOut: false);

    internal static OpenCodeManagedWslWorkspaceCommandResult Timeout() => new(-1, string.Empty, "wsl.exe command timed out.", TimedOut: true);
}

internal sealed record OpenCodeManagedWslValidationResult(bool IsValid, string? Message)
{
    internal static OpenCodeManagedWslValidationResult Valid(string? message = null) => new(true, message);

    internal static OpenCodeManagedWslValidationResult Invalid(string message) => new(false, message);
}

internal sealed record OpenCodeManagedWslPathValidationResult(bool IsValid, string? CanonicalPath, string? Message)
{
    internal static OpenCodeManagedWslPathValidationResult Valid(string canonicalPath, string? message = null) => new(true, canonicalPath, message);

    internal static OpenCodeManagedWslPathValidationResult Invalid(string message) => new(false, null, message);
}

internal sealed record OpenCodeManagedWslHomePathResult(bool IsValid, string? HomePath, string? Message)
{
    internal static OpenCodeManagedWslHomePathResult Valid(string homePath) => new(true, homePath, null);

    internal static OpenCodeManagedWslHomePathResult Invalid(string message) => new(false, null, message);
}

internal sealed class OpenCodeManagedWslWorkspaceService
{
    private static readonly TimeSpan ListTimeout = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan ValidateTimeout = TimeSpan.FromSeconds(8);
    private static readonly TimeSpan PathTimeout = TimeSpan.FromSeconds(8);
    private static readonly TimeSpan HomeTimeout = TimeSpan.FromSeconds(8);

    private readonly IOpenCodeManagedWslWorkspaceCommandRunner _runner;

    internal OpenCodeManagedWslWorkspaceService()
        : this(new OpenCodeManagedWslWorkspaceProcessRunner())
    {
    }

    internal OpenCodeManagedWslWorkspaceService(IOpenCodeManagedWslWorkspaceCommandRunner runner)
    {
        _runner = runner;
    }

    internal async Task<IReadOnlyList<string>> DiscoverUbuntuDistroNamesAsync(CancellationToken cancellationToken)
    {
        var result = await _runner.RunAsync(["--list", "--quiet"], ListTimeout, cancellationToken).ConfigureAwait(false);
        if (!result.Succeeded)
        {
            return [];
        }

        var names = ParseQuietDistroList(result.Output)
            .Where(OpenCodeManagedWslWorkspaceInput.IsSupportedManagedUbuntuDistroName)
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        var validNames = new List<string>(names.Length);
        foreach (var name in names)
        {
            var validation = await ValidateDistroAsync(name, cancellationToken).ConfigureAwait(false);
            if (validation.IsValid)
            {
                validNames.Add(name);
            }
        }

        return validNames;
    }

    internal async Task<OpenCodeManagedWslValidationResult> ValidateDistroAsync(string distro, CancellationToken cancellationToken)
    {
        var rawDistro = distro ?? string.Empty;
        if (!OpenCodeManagedWslWorkspaceInput.IsSupportedManagedUbuntuDistroName(rawDistro))
        {
            return OpenCodeManagedWslValidationResult.Invalid("Managed Ubuntu WSL first-slice support accepts only Ubuntu or Ubuntu-* distro names.");
        }

        distro = rawDistro.Trim();

        var versionResult = await _runner.RunAsync(["--list", "--verbose"], ListTimeout, cancellationToken).ConfigureAwait(false);
        if (!versionResult.Succeeded)
        {
            return OpenCodeManagedWslValidationResult.Invalid("Unable to validate WSL distro version with wsl.exe --list --verbose.");
        }

        if (!TryGetVerboseDistroVersion(versionResult.Output, distro, out var version))
        {
            return OpenCodeManagedWslValidationResult.Invalid($"WSL distro '{distro}' was not found.");
        }

        if (!string.Equals(version, "2", StringComparison.Ordinal))
        {
            return OpenCodeManagedWslValidationResult.Invalid($"WSL distro '{distro}' must be WSL2 for managed Ubuntu WSL.");
        }

        var identityResult = await _runner.RunAsync(
            ["--distribution", distro, "--exec", "sh", "-lc", "printf '%s\\n' \"$(id -u 2>/dev/null)\"; if [ -r /etc/os-release ]; then . /etc/os-release; printf '%s\\n' \"${ID:-}\"; fi"],
            ValidateTimeout,
            cancellationToken).ConfigureAwait(false);
        if (!identityResult.Succeeded)
        {
            return OpenCodeManagedWslValidationResult.Invalid($"Unable to validate Ubuntu identity for WSL distro '{distro}'.");
        }

        var lines = ParseOutputLines(identityResult.Output).ToArray();
        if (lines.Length == 0 || string.Equals(lines[0], "0", StringComparison.Ordinal))
        {
            return OpenCodeManagedWslValidationResult.Invalid($"WSL distro '{distro}' must run as a non-root default user.");
        }

        if (lines.Length < 2 || !string.Equals(lines[1], "ubuntu", StringComparison.OrdinalIgnoreCase))
        {
            return OpenCodeManagedWslValidationResult.Invalid($"WSL distro '{distro}' must identify as Ubuntu in /etc/os-release.");
        }

        return OpenCodeManagedWslValidationResult.Valid();
    }

    internal async Task<OpenCodeManagedWslPathValidationResult> ValidatePathAsync(string distro, string linuxPath, CancellationToken cancellationToken)
    {
        if (!OpenCodeManagedWslWorkspaceInput.IsSupportedManagedUbuntuDistroName(distro))
        {
            return OpenCodeManagedWslPathValidationResult.Invalid("Managed Ubuntu WSL first-slice support accepts only Ubuntu or Ubuntu-* distro names.");
        }

        if (!OpenCodeManagedWslWorkspaceInput.TryNormalizeLinuxWorkspacePath(linuxPath, out var normalizedPath))
        {
            return OpenCodeManagedWslPathValidationResult.Invalid("Linux workspace path must be an absolute Linux path such as /home/user/repo and cannot contain control characters.");
        }

        var result = await _runner.RunAsync(
            ["--distribution", distro.Trim(), "--exec", "sh", "-lc", "p=$1; [ -d \"$p\" ] || exit 10; cd -P -- \"$p\" || exit 11; pwd -P", "--", normalizedPath],
            PathTimeout,
            cancellationToken).ConfigureAwait(false);
        if (!result.Succeeded)
        {
            return OpenCodeManagedWslPathValidationResult.Invalid($"Linux workspace path '{normalizedPath}' was not found in WSL distro '{distro}'.");
        }

        var canonicalPath = ParseOutputLines(result.Output).FirstOrDefault();
        if (!OpenCodeManagedWslWorkspaceInput.TryNormalizeLinuxWorkspacePath(canonicalPath ?? normalizedPath, out var normalizedCanonicalPath))
        {
            normalizedCanonicalPath = normalizedPath;
        }

        var warning = normalizedCanonicalPath.StartsWith("/mnt/", StringComparison.Ordinal)
            ? "/mnt/<drive> paths run Linux tools against a mounted Windows filesystem; native Linux paths are preferred."
            : null;
        return OpenCodeManagedWslPathValidationResult.Valid(normalizedCanonicalPath, warning);
    }

    internal async Task<OpenCodeManagedWslHomePathResult> ResolveDefaultUserHomePathAsync(string distro, CancellationToken cancellationToken)
    {
        if (!OpenCodeManagedWslWorkspaceInput.IsSupportedManagedUbuntuDistroName(distro))
        {
            return OpenCodeManagedWslHomePathResult.Invalid("Managed Ubuntu WSL first-slice support accepts only Ubuntu or Ubuntu-* distro names.");
        }

        distro = distro.Trim();
        var result = await _runner.RunAsync(
            ["--distribution", distro, "--exec", "sh", "-lc", "home=${HOME:-}; [ -n \"$home\" ] || exit 10; [ -d \"$home\" ] || exit 11; cd -P -- \"$home\" || exit 12; pwd -P"],
            HomeTimeout,
            cancellationToken).ConfigureAwait(false);
        if (!result.Succeeded)
        {
            return OpenCodeManagedWslHomePathResult.Invalid($"Unable to resolve the default user home directory for WSL distro '{distro}'.");
        }

        var homePath = ParseOutputLines(result.Output).FirstOrDefault();
        if (!OpenCodeManagedWslWorkspaceInput.TryNormalizeLinuxWorkspacePath(homePath, out var normalizedHomePath))
        {
            return OpenCodeManagedWslHomePathResult.Invalid($"Default user home directory for WSL distro '{distro}' was not an absolute Linux path.");
        }

        return OpenCodeManagedWslHomePathResult.Valid(normalizedHomePath);
    }

    private static IEnumerable<string> ParseQuietDistroList(string output)
    {
        return ParseOutputLines(output).Select(line => line.TrimStart('*').Trim()).Where(line => line.Length > 0);
    }

    private static IEnumerable<string> ParseOutputLines(string output)
    {
        return (output ?? string.Empty)
            .Replace("\0", string.Empty, StringComparison.Ordinal)
            .Trim('\uFEFF')
            .Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(line => line.Length > 0);
    }

    private static bool TryGetVerboseDistroVersion(string output, string distro, out string version)
    {
        version = string.Empty;
        foreach (var rawLine in ParseOutputLines(output))
        {
            var line = rawLine.TrimStart();
            if (line.StartsWith('*'))
            {
                line = line[1..].TrimStart();
            }

            if (!line.StartsWith(distro, StringComparison.Ordinal))
            {
                continue;
            }

            var afterName = line[distro.Length..];
            if (afterName.Length > 0 && !char.IsWhiteSpace(afterName[0]))
            {
                continue;
            }

            var parts = afterName.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            version = parts.Length == 0 ? string.Empty : parts[^1];
            return version.Length > 0;
        }

        return false;
    }
}

internal sealed class OpenCodeManagedWslWorkspaceProcessRunner : IOpenCodeManagedWslWorkspaceCommandRunner
{
    private const int OutputLimit = 64 * 1024;

    public async Task<OpenCodeManagedWslWorkspaceCommandResult> RunAsync(IReadOnlyList<string> arguments, TimeSpan timeout, CancellationToken cancellationToken)
    {
        var executablePath = ResolveWslExecutablePath();
        if (executablePath is null)
        {
            return OpenCodeManagedWslWorkspaceCommandResult.Failed("wsl.exe was not found under %SystemRoot%\\System32 or %SystemRoot%\\Sysnative.");
        }

        using var timeoutCancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCancellation.CancelAfter(timeout);
        using var process = new Process
        {
            StartInfo = CreateStartInfo(executablePath, arguments),
        };

        try
        {
            process.Start();
            var outputTask = process.StandardOutput.ReadToEndAsync(timeoutCancellation.Token);
            var errorTask = process.StandardError.ReadToEndAsync(timeoutCancellation.Token);
            await process.WaitForExitAsync(timeoutCancellation.Token).ConfigureAwait(false);
            var output = LimitOutput(await outputTask.ConfigureAwait(false));
            var error = LimitOutput(await errorTask.ConfigureAwait(false));
            return new OpenCodeManagedWslWorkspaceCommandResult(process.ExitCode, output, error, TimedOut: false);
        }
        catch (OperationCanceledException)
        {
            await TryKillAsync(process).ConfigureAwait(false);
            if (cancellationToken.IsCancellationRequested)
            {
                throw;
            }

            return OpenCodeManagedWslWorkspaceCommandResult.Timeout();
        }
    }

    internal static ProcessStartInfo CreateStartInfo(string executablePath, IReadOnlyList<string> arguments)
    {
        var startInfo = new ProcessStartInfo(executablePath)
        {
            WorkingDirectory = OpenCodeRuntimeSidecarResolver.ResolveWslHostWorkingDirectory(executablePath),
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
        };
        PrepareStartInfo(startInfo, arguments);
        return startInfo;
    }

    internal static void PrepareStartInfo(ProcessStartInfo startInfo, IReadOnlyList<string> arguments)
    {
        OpenCodeSidecarConnectionSecurity.ApplyWslHostEnvironmentAllowlist(startInfo);
        foreach (var argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }
    }

    private static string? ResolveWslExecutablePath()
    {
        var systemRoot = Environment.GetEnvironmentVariable("SystemRoot");
        if (string.IsNullOrWhiteSpace(systemRoot))
        {
            return null;
        }

        var system32 = Path.Combine(systemRoot, "System32", "wsl.exe");
        if (File.Exists(system32))
        {
            return system32;
        }

        var sysnative = Path.Combine(systemRoot, "Sysnative", "wsl.exe");
        return File.Exists(sysnative) ? sysnative : null;
    }

    private static string LimitOutput(string output)
    {
        output ??= string.Empty;
        return output.Length <= OutputLimit ? output : output[..OutputLimit];
    }

    private static async Task TryKillAsync(Process process)
    {
        try
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
            }

            using var waitCancellation = new CancellationTokenSource(TimeSpan.FromSeconds(2));
            await process.WaitForExitAsync(waitCancellation.Token).ConfigureAwait(false);
        }
        catch
        {
        }
    }
}
