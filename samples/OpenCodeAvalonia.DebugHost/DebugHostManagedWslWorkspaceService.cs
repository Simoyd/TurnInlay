using System.Diagnostics;
using Avalonia.Controls;
using Avalonia.Platform.Storage;

namespace OpenCodeAvalonia.DebugHost;

internal interface IDebugHostManagedWslWorkspaceService
{
    Task<IReadOnlyList<string>> DiscoverUbuntuDistroNamesAsync(CancellationToken cancellationToken);

    Task<DebugHostWslValidationResult> ValidateDistroAsync(string distro, CancellationToken cancellationToken);

    Task<DebugHostWslPathValidationResult> ValidatePathAsync(string distro, string linuxPath, CancellationToken cancellationToken);

    Task<DebugHostWslFolderPickResult> PickFolderAsync(Window owner, string? suggestedUncPath, CancellationToken cancellationToken);
}

internal sealed record DebugHostWslValidationResult(bool IsValid, string? Message)
{
    internal static DebugHostWslValidationResult Valid(string? message = null) => new(true, message);

    internal static DebugHostWslValidationResult Invalid(string message) => new(false, message);
}

internal sealed record DebugHostWslPathValidationResult(bool IsValid, string? CanonicalPath, string? Message)
{
    internal static DebugHostWslPathValidationResult Valid(string canonicalPath, string? message = null) => new(true, canonicalPath, message);

    internal static DebugHostWslPathValidationResult Invalid(string message) => new(false, null, message);
}

internal sealed record DebugHostWslFolderPickResult(DebugHostWslFolderPickStatus Status, string? LocalPath, string? Message)
{
    internal static DebugHostWslFolderPickResult Picked(string localPath) => new(DebugHostWslFolderPickStatus.Picked, localPath, null);

    internal static DebugHostWslFolderPickResult Cancelled() => new(DebugHostWslFolderPickStatus.Cancelled, null, "Folder selection was cancelled; manual Linux path entry is unchanged.");

    internal static DebugHostWslFolderPickResult Unavailable() => new(DebugHostWslFolderPickStatus.Unavailable, null, "Folder picker is not available in this host; type the Linux path manually.");

    internal static DebugHostWslFolderPickResult NoLocalPath() => new(DebugHostWslFolderPickStatus.NoLocalPath, null, "Folder picker returned no filesystem path; manual Linux path entry is unchanged.");

    internal static DebugHostWslFolderPickResult Failed(string message) => new(DebugHostWslFolderPickStatus.Failed, null, message);
}

internal enum DebugHostWslFolderPickStatus
{
    Picked,
    Cancelled,
    Unavailable,
    NoLocalPath,
    Failed,
}

internal sealed class DebugHostManagedWslWorkspaceService : IDebugHostManagedWslWorkspaceService
{
    private static readonly TimeSpan ListTimeout = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan ValidateTimeout = TimeSpan.FromSeconds(8);
    private static readonly TimeSpan PathTimeout = TimeSpan.FromSeconds(8);

    private readonly IDebugHostWslProcessRunner _runner;
    private readonly DebugHostWslFolderPicker _folderPicker;

    internal DebugHostManagedWslWorkspaceService()
        : this(new DebugHostWslProcessRunner(), new DebugHostWslFolderPicker())
    {
    }

    internal DebugHostManagedWslWorkspaceService(IDebugHostWslProcessRunner runner, DebugHostWslFolderPicker folderPicker)
    {
        _runner = runner;
        _folderPicker = folderPicker;
    }

    public async Task<IReadOnlyList<string>> DiscoverUbuntuDistroNamesAsync(CancellationToken cancellationToken)
    {
        var result = await _runner.RunAsync(["--list", "--quiet"], ListTimeout, cancellationToken).ConfigureAwait(false);
        if (!result.Succeeded)
        {
            return [];
        }

        var names = ParseQuietDistroList(result.Output)
            .Where(DebugHostManagedWslInput.IsSupportedManagedUbuntuDistroName)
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

    public async Task<DebugHostWslValidationResult> ValidateDistroAsync(string distro, CancellationToken cancellationToken)
    {
        var rawDistro = distro ?? string.Empty;
        if (!DebugHostManagedWslInput.IsSupportedManagedUbuntuDistroName(rawDistro))
        {
            return DebugHostWslValidationResult.Invalid("Managed Ubuntu WSL first-slice support accepts only Ubuntu or Ubuntu-* distro names.");
        }

        distro = rawDistro.Trim();

        var versionResult = await _runner.RunAsync(["--list", "--verbose"], ListTimeout, cancellationToken).ConfigureAwait(false);
        if (!versionResult.Succeeded)
        {
            return DebugHostWslValidationResult.Invalid("Unable to validate WSL distro version with wsl.exe --list --verbose.");
        }

        if (!TryGetVerboseDistroVersion(versionResult.Output, distro, out var version))
        {
            return DebugHostWslValidationResult.Invalid($"WSL distro '{distro}' was not found.");
        }

        if (!string.Equals(version, "2", StringComparison.Ordinal))
        {
            return DebugHostWslValidationResult.Invalid($"WSL distro '{distro}' must be WSL2 for managed Ubuntu WSL.");
        }

        var identityResult = await _runner.RunAsync(
            ["--distribution", distro, "--exec", "sh", "-lc", "printf '%s\\n' \"$(id -u 2>/dev/null)\"; if [ -r /etc/os-release ]; then . /etc/os-release; printf '%s\\n' \"${ID:-}\"; fi"],
            ValidateTimeout,
            cancellationToken).ConfigureAwait(false);
        if (!identityResult.Succeeded)
        {
            return DebugHostWslValidationResult.Invalid($"Unable to validate Ubuntu identity for WSL distro '{distro}'.");
        }

        var lines = ParseOutputLines(identityResult.Output).ToArray();
        if (lines.Length == 0 || string.Equals(lines[0], "0", StringComparison.Ordinal))
        {
            return DebugHostWslValidationResult.Invalid($"WSL distro '{distro}' must run as a non-root default user.");
        }

        if (lines.Length < 2 || !string.Equals(lines[1], "ubuntu", StringComparison.OrdinalIgnoreCase))
        {
            return DebugHostWslValidationResult.Invalid($"WSL distro '{distro}' must identify as Ubuntu in /etc/os-release.");
        }

        return DebugHostWslValidationResult.Valid();
    }

    public async Task<DebugHostWslPathValidationResult> ValidatePathAsync(string distro, string linuxPath, CancellationToken cancellationToken)
    {
        if (!DebugHostManagedWslInput.IsSupportedManagedUbuntuDistroName(distro))
        {
            return DebugHostWslPathValidationResult.Invalid("Managed Ubuntu WSL first-slice support accepts only Ubuntu or Ubuntu-* distro names.");
        }

        if (!DebugHostManagedWslInput.TryNormalizeLinuxWorkspacePath(linuxPath, out var normalizedPath))
        {
            return DebugHostWslPathValidationResult.Invalid("Linux workspace path must be an absolute Linux path such as /home/user/repo and cannot contain control characters.");
        }

        var result = await _runner.RunAsync(
            ["--distribution", distro.Trim(), "--exec", "sh", "-lc", "p=$1; [ -d \"$p\" ] || exit 10; cd -P -- \"$p\" || exit 11; pwd -P", "--", normalizedPath],
            PathTimeout,
            cancellationToken).ConfigureAwait(false);
        if (!result.Succeeded)
        {
            return DebugHostWslPathValidationResult.Invalid($"Linux workspace path '{normalizedPath}' was not found in WSL distro '{distro}'.");
        }

        var canonicalPath = ParseOutputLines(result.Output).FirstOrDefault();
        if (!DebugHostManagedWslInput.TryNormalizeLinuxWorkspacePath(canonicalPath ?? normalizedPath, out var normalizedCanonicalPath))
        {
            normalizedCanonicalPath = normalizedPath;
        }

        var warning = normalizedCanonicalPath.StartsWith("/mnt/", StringComparison.Ordinal)
            ? "/mnt/<drive> paths run Linux tools against a mounted Windows filesystem; native Linux paths are preferred."
            : null;
        return DebugHostWslPathValidationResult.Valid(normalizedCanonicalPath, warning);
    }

    public Task<DebugHostWslFolderPickResult> PickFolderAsync(Window owner, string? suggestedUncPath, CancellationToken cancellationToken)
    {
        return _folderPicker.PickFolderAsync(owner, suggestedUncPath, cancellationToken);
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

internal sealed class DebugHostWslFolderPicker
{
    internal async Task<DebugHostWslFolderPickResult> PickFolderAsync(Window owner, string? suggestedUncPath, CancellationToken cancellationToken)
    {
        var storageProvider = owner.StorageProvider;
        if (!storageProvider.CanPickFolder)
        {
            return DebugHostWslFolderPickResult.Unavailable();
        }

        try
        {
            var options = new FolderPickerOpenOptions
            {
                Title = "Select WSL workspace folder",
                AllowMultiple = false,
            };

            if (!string.IsNullOrWhiteSpace(suggestedUncPath))
            {
                try
                {
                    options.SuggestedStartLocation = await storageProvider.TryGetFolderFromPathAsync(suggestedUncPath).ConfigureAwait(true);
                }
                catch
                {
                    // SuggestedStartLocation is only a convenience; keep browse usable if it cannot resolve.
                }
            }

            var folders = await storageProvider.OpenFolderPickerAsync(options).ConfigureAwait(true);
            cancellationToken.ThrowIfCancellationRequested();
            var path = folders.FirstOrDefault()?.TryGetLocalPath();
            if (string.IsNullOrWhiteSpace(path))
            {
                return folders.Count == 0 ? DebugHostWslFolderPickResult.Cancelled() : DebugHostWslFolderPickResult.NoLocalPath();
            }

            return DebugHostWslFolderPickResult.Picked(path);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            return DebugHostWslFolderPickResult.Failed($"Folder picker failed: {ex.Message} Manual Linux path entry is unchanged.");
        }
    }
}

internal interface IDebugHostWslProcessRunner
{
    Task<DebugHostWslCommandResult> RunAsync(IReadOnlyList<string> arguments, TimeSpan timeout, CancellationToken cancellationToken);
}

internal sealed class DebugHostWslProcessRunner : IDebugHostWslProcessRunner
{
    private const int OutputLimit = 64 * 1024;

    public async Task<DebugHostWslCommandResult> RunAsync(IReadOnlyList<string> arguments, TimeSpan timeout, CancellationToken cancellationToken)
    {
        var executablePath = ResolveWslExecutablePath();
        if (executablePath is null)
        {
            return DebugHostWslCommandResult.Failed("wsl.exe was not found under %SystemRoot%\\System32 or %SystemRoot%\\Sysnative.");
        }

        using var timeoutCancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCancellation.CancelAfter(timeout);
        using var process = new Process
        {
            StartInfo = new ProcessStartInfo(executablePath)
            {
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
            },
        };
        ScrubCredentialEnvironment(process.StartInfo);
        foreach (var argument in arguments)
        {
            process.StartInfo.ArgumentList.Add(argument);
        }

        try
        {
            process.Start();
            var outputTask = process.StandardOutput.ReadToEndAsync(timeoutCancellation.Token);
            var errorTask = process.StandardError.ReadToEndAsync(timeoutCancellation.Token);
            await process.WaitForExitAsync(timeoutCancellation.Token).ConfigureAwait(false);
            var output = LimitOutput(await outputTask.ConfigureAwait(false));
            var error = LimitOutput(await errorTask.ConfigureAwait(false));
            return new DebugHostWslCommandResult(process.ExitCode, output, error, TimedOut: false);
        }
        catch (OperationCanceledException)
        {
            await TryKillAsync(process).ConfigureAwait(false);
            if (cancellationToken.IsCancellationRequested)
            {
                throw;
            }

            return DebugHostWslCommandResult.Timeout();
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

    private static void ScrubCredentialEnvironment(ProcessStartInfo startInfo)
    {
        foreach (var key in startInfo.Environment.Keys.ToArray())
        {
            if (key.Contains("TOKEN", StringComparison.OrdinalIgnoreCase)
                || key.Contains("SECRET", StringComparison.OrdinalIgnoreCase)
                || key.Contains("PASSWORD", StringComparison.OrdinalIgnoreCase)
                || key.Contains("API_KEY", StringComparison.OrdinalIgnoreCase))
            {
                startInfo.Environment.Remove(key);
            }
        }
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

internal sealed record DebugHostWslCommandResult(int ExitCode, string Output, string Error, bool TimedOut)
{
    internal bool Succeeded => ExitCode == 0 && !TimedOut;

    internal static DebugHostWslCommandResult Failed(string error) => new(-1, string.Empty, error, TimedOut: false);

    internal static DebugHostWslCommandResult Timeout() => new(-1, string.Empty, "wsl.exe command timed out.", TimedOut: true);
}
