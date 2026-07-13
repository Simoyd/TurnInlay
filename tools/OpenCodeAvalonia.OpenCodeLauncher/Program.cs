using System.Diagnostics;
using OpenCodeAvalonia.Runtime;

namespace OpenCodeAvalonia.OpenCodeLauncher;

internal static class Program
{
    public static async Task<int> Main(string[] args)
    {
        try
        {
            if (args.Length == 0 || IsHelp(args[0]))
            {
                PrintUsage();
                return args.Length == 0 ? 2 : 0;
            }

            return args[0] switch
            {
                "resolve-current" => await ResolveCurrentAsync(args[1..]).ConfigureAwait(false),
                "resolve-managed-wsl" => await ResolveManagedWslAsync(args[1..]).ConfigureAwait(false),
                "launch-managed-wsl" => await LaunchManagedWslAsync(args[1..]).ConfigureAwait(false),
                _ => FailUsage($"Unknown command '{args[0]}'."),
            };
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            Console.Error.WriteLine($"[OpenCode launcher] {exception.Message}");
            return 1;
        }
    }

    private static async Task<int> ResolveCurrentAsync(IReadOnlyList<string> args)
    {
        var root = ReadRequiredOption(args, "--root");
        var resolved = await OpenCodeRuntimeSidecarResolver.ResolveFromRootAsync(
            root,
            Environment.GetEnvironmentVariable("OPENCODE_AVALONIA_ENVIRONMENT_ROOT"),
            CancellationToken.None).ConfigureAwait(false);
        WriteKeyValue("executablePath", resolved.ExecutablePath);
        WriteKeyValue("version", resolved.Version);
        WriteKeyValue("runtimeIdentifier", resolved.Asset.RuntimeIdentifier);
        return 0;
    }

    private static async Task<int> ResolveManagedWslAsync(IReadOnlyList<string> args)
    {
        var packageRoot = ReadRequiredOption(args, "--package-root");
        var stateLabel = ReadRequiredOption(args, "--state-label");
        var distro = ReadOptionalOption(args, "--distro");

        // Interactive launchers must use the package/dev-staged archive selected by the caller.
        // Do not let development override variables redirect to an arbitrary preinstalled Linux sidecar.
        Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_WSL_LINUX_SIDECAR_PATH", null);
        Environment.SetEnvironmentVariable("OPENCODE_AVALONIA_WSL_PACKAGE_ASSET_ROOT", null);

        var resolved = await OpenCodeRuntimeSidecarResolver.ResolveManagedWslAsync(
            distro,
            packageRoot,
            OpenCodeManagedWslProcessCommandRunner.Shared,
            requireWindowsHost: true,
            stateScope: new OpenCodeManagedWslStateScope(stateLabel),
            CancellationToken.None).ConfigureAwait(false);
        WriteKeyValue("distro", resolved.Distro);
        WriteKeyValue("linuxExecutablePath", resolved.LinuxExecutablePath);
        WriteKeyValue("version", resolved.Version);
        WriteKeyValue("runtimeIdentifier", resolved.Asset.RuntimeIdentifier);
        return 0;
    }

    private static async Task<int> LaunchManagedWslAsync(IReadOnlyList<string> args)
    {
        var root = ReadRequiredOption(args, "--package-root");
        var stateLabel = ReadRequiredOption(args, "--state-label");
        var target = ReadOptionalOption(args, "--target") ?? "Wsl";
        var resolvedDistro = ReadRequiredOption(args, "--resolved-distro");
        var linuxExecutablePath = ReadRequiredOption(args, "--linux-executable-path");
        var openCodeArgs = ReadRemainder(args);

        ValidateResolvedManagedWslDistro(resolvedDistro);

        var linuxPathEmpty = string.IsNullOrWhiteSpace(linuxExecutablePath);
        var linuxPathRelative = !linuxPathEmpty && !linuxExecutablePath.StartsWith("/", StringComparison.Ordinal);
        if (linuxPathEmpty || linuxPathRelative)
        {
            throw new InvalidOperationException(
                $"Refusing final managed WSL OpenCode launch because linuxExecutablePath is not an absolute Linux path. target={target} root={root} stateLabel={stateLabel} resolvedDistro={resolvedDistro} linuxExecutablePathEmpty={linuxPathEmpty} linuxExecutablePathRelative={linuxPathRelative}.");
        }

        OpenCodeManagedWslProbeIsolation.ValidateStateEnvironmentLabel(new OpenCodeManagedWslStateScope(stateLabel));

        var wslExe = ResolveWslExe();
        var wslWorkingDirectory = OpenCodeRuntimeSidecarResolver.ResolveWslHostWorkingDirectory(wslExe);
        Console.Error.WriteLine(
            $"[OpenCode launcher] final WSL launch context: target={target}; root={root}; stateLabel={stateLabel}; resolvedDistro={resolvedDistro}; linuxExecutablePathEmpty={linuxPathEmpty}; linuxExecutablePathRelative={linuxPathRelative}; wslExe={wslExe}; wslWorkingDirectory={wslWorkingDirectory}; openCodeArgCount={openCodeArgs.Count}.");

        var startInfo = new ProcessStartInfo
        {
            FileName = wslExe,
            WorkingDirectory = wslWorkingDirectory,
            UseShellExecute = false,
            RedirectStandardInput = false,
            RedirectStandardOutput = false,
            RedirectStandardError = false,
        };
        startInfo.ArgumentList.Add("--distribution");
        startInfo.ArgumentList.Add(resolvedDistro);
        startInfo.ArgumentList.Add("--exec");
        startInfo.ArgumentList.Add("/bin/sh");
        startInfo.ArgumentList.Add("-lc");
        startInfo.ArgumentList.Add(GetWslInteractiveScript());
        startInfo.ArgumentList.Add("oca-opencode-launcher");
        startInfo.ArgumentList.Add(linuxExecutablePath);
        startInfo.ArgumentList.Add(stateLabel);
        foreach (var arg in openCodeArgs)
        {
            startInfo.ArgumentList.Add(arg);
        }

        using var process = Process.Start(startInfo)
            ?? throw new InvalidOperationException($"Failed to start wsl.exe for final managed WSL OpenCode launch. target={target} root={root} stateLabel={stateLabel} resolvedDistro={resolvedDistro} wslExe={wslExe}.");
        await process.WaitForExitAsync().ConfigureAwait(false);
        return process.ExitCode;
    }

    internal static void ValidateResolvedManagedWslDistro(string resolvedDistro)
    {
        if (!OpenCodeManagedWslWorkspaceInput.IsSupportedManagedUbuntuDistroName(resolvedDistro))
        {
            throw new InvalidOperationException(
                "Refusing final managed WSL OpenCode launch because the resolved distro is outside the exact managed Ubuntu grammar.");
        }
    }

    private static string ReadRequiredOption(IReadOnlyList<string> args, string name)
    {
        var value = ReadOptionalOption(args, name);
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new ArgumentException($"Missing required option {name}.");
        }

        return value;
    }

    private static string? ReadOptionalOption(IReadOnlyList<string> args, string name)
    {
        for (var index = 0; index < args.Count; index++)
        {
            if (string.Equals(args[index], "--", StringComparison.Ordinal))
            {
                break;
            }

            if (!string.Equals(args[index], name, StringComparison.Ordinal))
            {
                continue;
            }

            if (index + 1 >= args.Count || args[index + 1].StartsWith("--", StringComparison.Ordinal))
            {
                throw new ArgumentException($"{name} requires a value.");
            }

            return args[index + 1];
        }

        return null;
    }

    private static IReadOnlyList<string> ReadRemainder(IReadOnlyList<string> args)
    {
        for (var index = 0; index < args.Count; index++)
        {
            if (string.Equals(args[index], "--", StringComparison.Ordinal))
            {
                return args.Skip(index + 1).ToArray();
            }
        }

        return [];
    }

    private static string ResolveWslExe()
    {
        if (!OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException("Final managed WSL OpenCode launch is available only from a Windows host process.");
        }

        var windowsRoot = Environment.GetEnvironmentVariable("SystemRoot");
        if (string.IsNullOrWhiteSpace(windowsRoot))
        {
            windowsRoot = Environment.GetEnvironmentVariable("WINDIR");
        }

        if (string.IsNullOrWhiteSpace(windowsRoot))
        {
            throw new InvalidOperationException("SystemRoot/WINDIR is required to resolve wsl.exe; ambient PATH lookup is not used.");
        }

        foreach (var candidate in new[]
                 {
                     Path.Combine(windowsRoot, "System32", "wsl.exe"),
                     Path.Combine(windowsRoot, "Sysnative", "wsl.exe"),
                 })
        {
            if (File.Exists(candidate))
            {
                return candidate;
            }
        }

        throw new InvalidOperationException($"Could not resolve wsl.exe from System32 or Sysnative under '{windowsRoot}'; ambient PATH lookup is not used.");
    }

    private static string GetWslInteractiveScript()
    {
        return """
set -eu
sidecar=$1
state_label=$2
shift 2
fail() { printf '%s\n' "$1" >&2; exit 1; }
case "$sidecar" in /*) ;; *) fail 'OpenCodeAvalonia WSL launcher requires an absolute Linux OpenCode path.' ;; esac
case "$state_label" in ''|.|..|*[!A-Za-z0-9._-]*) fail 'OpenCodeAvalonia WSL launcher state label is invalid.' ;; esac
command -v realpath >/dev/null 2>&1 || fail 'OpenCodeAvalonia WSL launcher requires realpath.'
command -v stat >/dev/null 2>&1 || fail 'OpenCodeAvalonia WSL launcher requires stat.'
clear_unsupported_opencode_environment() { unset OPENCODE_AUTH_CONTENT OPENCODE_AUTO_SHARE OPENCODE_AVALONIA_BUN_PATH OPENCODE_AVALONIA_DISABLE_WORKSPACE_ROUTING OPENCODE_AVALONIA_ENABLE_DEV_SOURCE_LAUNCH OPENCODE_AVALONIA_ENVIRONMENT_ROOT OPENCODE_AVALONIA_MANAGED_WSL_ENVIRONMENT_ROOT OPENCODE_AVALONIA_MANAGED_WSL_PARENT_GRACE_MS OPENCODE_AVALONIA_MANAGED_WSL_STATE_ENVIRONMENT_LABEL OPENCODE_AVALONIA_MANAGED_WSL_STATE_ENVIRONMENT_ROOT_HASH OPENCODE_AVALONIA_MANAGED_WSL_STATE_LAYOUT_VERSION OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT OPENCODE_AVALONIA_STREAM_DIAGNOSTICS OPENCODE_AVALONIA_UPSTREAM_ROOT OPENCODE_AVALONIA_WSL_LINUX_SIDECAR_PATH OPENCODE_AVALONIA_WSL_PACKAGE_ASSET_ROOT OPENCODE_CLIENT OPENCODE_CONFIG OPENCODE_CONFIG_CONTENT OPENCODE_CONFIG_DIR OPENCODE_DB OPENCODE_DISABLE_CHANNEL_DB OPENCODE_EXPERIMENTAL OPENCODE_PERMISSION OPENCODE_PLUGIN_META_FILE OPENCODE_PURE OPENCODE_SERVER_PASSWORD OPENCODE_SERVER_USERNAME OPENCODE_TUI_CONFIG OPENCODE_WORKSPACE_ID; }
verify_native_state_path() { state_path=$1; state_description=$2; [ -d "$state_path" ] || fail "OpenCodeAvalonia WSL launcher requires $state_description to name an existing native Linux directory."; resolved_state_path=$(realpath "$state_path" 2>/dev/null) || fail "OpenCodeAvalonia WSL launcher could not resolve $state_description."; [ -n "$resolved_state_path" ] || fail "OpenCodeAvalonia WSL launcher could not resolve $state_description."; case "$resolved_state_path" in /mnt|/mnt/*) fail "OpenCodeAvalonia WSL launcher refuses mutable state under /mnt or DrvFs. Path: $state_description." ;; esac; state_path_fs=$(stat -f -c %T "$resolved_state_path" 2>/dev/null) || fail "OpenCodeAvalonia WSL launcher could not inspect $state_description filesystem."; [ -n "$state_path_fs" ] || fail "OpenCodeAvalonia WSL launcher could not inspect $state_description filesystem."; case "$state_path_fs" in drvfs|9p) fail "OpenCodeAvalonia WSL launcher refuses mutable state on DrvFs/9p filesystems. Path: $state_description." ;; esac; }
verify_existing_state_ancestors() { target_path=$1; current_path=$target_path; while [ ! -e "$current_path" ]; do parent_path=${current_path%/*}; [ -n "$parent_path" ] && [ "$parent_path" != "$current_path" ] || fail 'OpenCodeAvalonia WSL launcher could not find an existing native state root ancestor.'; current_path=$parent_path; done; verify_native_state_path "$current_path" 'native state root ancestor'; }
clear_unsupported_opencode_environment
native_home=${HOME:-}
[ -n "$native_home" ] || fail 'OpenCodeAvalonia WSL launcher requires HOME to resolve native Linux state storage.'
case "$native_home" in /*) ;; *) fail 'OpenCodeAvalonia WSL launcher requires HOME to be an absolute native Linux path.' ;; esac
verify_native_state_path "$native_home" 'HOME'
sidecar_environment_root=$native_home/.local/state/opencodeavalonia/$state_label/sidecar-state
sidecar_config_root=$sidecar_environment_root/config
sidecar_data_root=$sidecar_environment_root/data
sidecar_cache_root=$sidecar_environment_root/cache
sidecar_state_root=$sidecar_environment_root/state
sidecar_locks_root=$sidecar_environment_root/locks
verify_existing_state_ancestors "$sidecar_environment_root"
mkdir -p "$sidecar_config_root" "$sidecar_data_root" "$sidecar_cache_root" "$sidecar_state_root" "$sidecar_locks_root"
verify_native_state_path "$sidecar_environment_root" 'OpenCodeAvalonia WSL sidecar state root'
verify_native_state_path "$sidecar_config_root" 'OpenCodeAvalonia WSL sidecar config root'
verify_native_state_path "$sidecar_data_root" 'OpenCodeAvalonia WSL sidecar data root'
verify_native_state_path "$sidecar_cache_root" 'OpenCodeAvalonia WSL sidecar cache root'
verify_native_state_path "$sidecar_state_root" 'OpenCodeAvalonia WSL sidecar state child root'
verify_native_state_path "$sidecar_locks_root" 'OpenCodeAvalonia WSL sidecar locks root'
chmod 700 "$sidecar_environment_root" "$sidecar_config_root" "$sidecar_data_root" "$sidecar_cache_root" "$sidecar_state_root" "$sidecar_locks_root" 2>/dev/null || true
cd "$native_home" || fail 'OpenCodeAvalonia WSL launcher could not enter native HOME.'
export OPENCODE_AVALONIA_ENVIRONMENT_ROOT="$sidecar_environment_root"
export OPENCODE_DISABLE_AUTOUPDATE=1
exec "$sidecar" "$@"
""";
    }

    private static int FailUsage(string message)
    {
        Console.Error.WriteLine($"[OpenCode launcher] {message}");
        PrintUsage();
        return 2;
    }

    private static bool IsHelp(string value)
    {
        return string.Equals(value, "-h", StringComparison.Ordinal)
            || string.Equals(value, "--help", StringComparison.Ordinal)
            || string.Equals(value, "/?", StringComparison.Ordinal);
    }

    private static void PrintUsage()
    {
        Console.Error.WriteLine("Usage:");
        Console.Error.WriteLine("  OpenCodeAvalonia.OpenCodeLauncher resolve-current --root <app-or-artifact-root>");
        Console.Error.WriteLine("  OpenCodeAvalonia.OpenCodeLauncher resolve-managed-wsl --package-root <app-or-artifact-root> --state-label <profile-label> [--distro <Ubuntu|Ubuntu-*>]");
        Console.Error.WriteLine("  OpenCodeAvalonia.OpenCodeLauncher launch-managed-wsl --package-root <app-or-artifact-root> --state-label <profile-label> --resolved-distro <Ubuntu|Ubuntu-*> --linux-executable-path <absolute-linux-path> [-- <opencode-args>]");
    }

    private static void WriteKeyValue(string key, string value)
    {
        if (value.IndexOfAny(['\r', '\n']) >= 0)
        {
            throw new InvalidOperationException($"Resolved {key} contained a newline and cannot be returned to scripts safely.");
        }

        Console.WriteLine($"{key}={value}");
    }
}
