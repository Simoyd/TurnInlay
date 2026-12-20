using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json;
using Microsoft.Win32.SafeHandles;
using TurnInlay.Core;
using TurnInlay.Runtime;

namespace TurnInlay.SidecarLauncher;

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
                "launch-current" => await LaunchCurrentAsync(args[1..]).ConfigureAwait(false),
                "launch-managed-wsl" => await LaunchManagedWslAsync(args[1..]).ConfigureAwait(false),
                "connect-current" => await LaunchCurrentAsync(args[1..], hold: true).ConfigureAwait(false),
                "connect-managed-wsl" => await LaunchManagedWslAsync(args[1..], hold: true).ConfigureAwait(false),
                _ => FailUsage($"Unknown command '{args[0]}'."),
            };
        }
        catch (OperationCanceledException)
        {
            Console.Error.WriteLine("[OpenCode launcher] Connection scope ended before acquisition completed.");
            return 1;
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine($"[OpenCode launcher] {exception.Message}");
            return 1;
        }
    }

    private static async Task<int> LaunchCurrentAsync(IReadOnlyList<string> args, bool hold = false)
    {
        var (options, openCodeArgs) = ReadOptions(args, managedWsl: false);
        var root = options.GetValueOrDefault("--root") ?? throw new ArgumentException("Missing required option --root.");
        var sidecarEnvironmentRoot = TurnInlaySidecarConnectionSecurity.ResolvePrivateSidecarStateRoot(
            options.GetValueOrDefault("--profile-root") ?? Environment.GetEnvironmentVariable("TURNINLAY_ENVIRONMENT_ROOT"));
        ValidateClientArguments(openCodeArgs);
        ValidateHold(hold, openCodeArgs);
        using var lifetime = new CancellationTokenSource();
        var input = hold ? ObserveConnectionInputAsync(lifetime) : null;
        var launch = await TurnInlayServerProcess.CreateLaunchAsync(
            new TurnInlaySidecarLeaseRequest(Environment.CurrentDirectory, "127.0.0.1", 0, !hold,
                SidecarEnvironmentRoot: sidecarEnvironmentRoot, NativeApiConnect: true), lifetime.Token, root).ConfigureAwait(false);
        // Native stdio is a foreground server with an OS-owned stdin lease, not
        // standalone self-spawn. Owner death closes the pipe even without finally.
        launch.StartInfo.ArgumentList.Add("--stdio");
        launch.StartInfo.RedirectStandardInput = true;
        await using var server = await TurnInlayServerProcess.StartAsync(launch, lifetime.Token).ConfigureAwait(false);
        if (hold) return await HoldConnectionAsync(server, "current", null, sidecarEnvironmentRoot, input!, lifetime.Token).ConfigureAwait(false);
        using var ticket = launch.LaunchTicketFactory!();
        var startInfo = new ProcessStartInfo
        {
            FileName = launch.StartInfo.FileName,
            WorkingDirectory = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            UseShellExecute = false,
            RedirectStandardInput = false,
            RedirectStandardOutput = false,
            RedirectStandardError = false,
        };
        TurnInlaySidecarConnectionSecurity.ApplyLaunchEnvironment(startInfo, server.NativeConnection!.Credentials);
        startInfo.Environment["TURNINLAY_ENVIRONMENT_ROOT"] = sidecarEnvironmentRoot;
        startInfo.Environment["OPENCODE_DISABLE_AUTOUPDATE"] = "1";
        startInfo.ArgumentList.Add("--server");
        startInfo.ArgumentList.Add(server.Endpoint.AbsoluteUri);
        foreach (var arg in openCodeArgs)
        {
            startInfo.ArgumentList.Add(arg);
        }

        using var process = TurnInlayManagedSidecarProcessLauncher.StartInteractive(startInfo, ticket);
        await process.WaitForExitAsync().ConfigureAwait(false);
        return process.ExitCode;
    }

    private static async Task<int> LaunchManagedWslAsync(IReadOnlyList<string> args, bool hold = false)
    {
        var (options, openCodeArgs) = ReadOptions(args, managedWsl: true);
        var root = options.GetValueOrDefault("--package-root") ?? throw new ArgumentException("Missing required option --package-root.");
        var stateLabel = options.GetValueOrDefault("--state-label") ?? throw new ArgumentException("Missing required option --state-label.");
        var target = options.GetValueOrDefault("--target") ?? "Wsl";
        var requestedDistro = options.GetValueOrDefault("--distro");
        ValidateClientArguments(openCodeArgs);
        ValidateHold(hold, openCodeArgs);
        using var lifetime = new CancellationTokenSource();
        var input = hold ? ObserveConnectionInputAsync(lifetime) : null;

        var stateScope = new TurnInlayManagedWslStateScope(stateLabel);
        TurnInlayManagedWslProbeIsolation.ValidateStateEnvironmentLabel(stateScope);
        Environment.SetEnvironmentVariable("TURNINLAY_WSL_LINUX_SIDECAR_PATH", null);
        Environment.SetEnvironmentVariable("TURNINLAY_WSL_PACKAGE_ASSET_ROOT", null);
        var resolved = await TurnInlayRuntimeSidecarResolver.ResolveManagedWslAsync(
            requestedDistro,
            root,
            TurnInlayManagedWslProcessCommandRunner.Shared,
            requireWindowsHost: true,
            stateScope,
            lifetime.Token).ConfigureAwait(false);
        ValidateResolvedManagedWslDistro(resolved.Distro);

        var launch = await TurnInlayServerProcess.CreateLaunchAsync(
            new TurnInlaySidecarLeaseRequest("/", "127.0.0.1", 0, !hold,
                TurnInlayRuntimeAcquisitionKind.ManagedWsl, TurnInlayRuntimeTargetKind.WslDistro,
                resolved.Distro, ManagedWslStateScope: stateScope, NativeApiConnect: true), lifetime.Token, root).ConfigureAwait(false);
        await using var server = await TurnInlayServerProcess.StartAsync(launch, lifetime.Token).ConfigureAwait(false);
        if (hold) return await HoldConnectionAsync(server, "managed-wsl", resolved.Distro, stateLabel, input!, lifetime.Token).ConfigureAwait(false);

        var wslExe = ResolveWslExe();
        var wslWorkingDirectory = TurnInlayRuntimeSidecarResolver.ResolveWslHostWorkingDirectory(wslExe);
        Console.Error.WriteLine(
            $"[OpenCode launcher] verified WSL launch context: target={target}; root={root}; stateLabel={stateLabel}; resolvedDistro={resolved.Distro}; wslExe={wslExe}; wslWorkingDirectory={wslWorkingDirectory}; openCodeArgCount={openCodeArgs.Count}.");

        var startInfo = new ProcessStartInfo
        {
            FileName = wslExe,
            WorkingDirectory = wslWorkingDirectory,
            UseShellExecute = false,
            RedirectStandardInput = false,
            RedirectStandardOutput = false,
            RedirectStandardError = false,
        };
        TurnInlaySidecarConnectionSecurity.ApplyWslLaunchEnvironment(startInfo, server.NativeConnection!.Credentials);
        startInfo.ArgumentList.Add("--distribution");
        startInfo.ArgumentList.Add(resolved.Distro);
        startInfo.ArgumentList.Add("--exec");
        startInfo.ArgumentList.Add("/bin/sh");
        startInfo.ArgumentList.Add("-lc");
        startInfo.ArgumentList.Add(GetWslInteractiveScript());
        startInfo.ArgumentList.Add("turninlay-opencode-launcher");
        startInfo.ArgumentList.Add(resolved.LinuxExecutablePath);
        startInfo.ArgumentList.Add(TurnInlayManagedWslRunnerSupervisor.EncodeExpectedFacts(
            resolved.StampSchemaVersion,
            resolved.ExecutableSha256,
            resolved.StampSha256));
        startInfo.ArgumentList.Add(stateLabel);
        startInfo.ArgumentList.Add(server.Endpoint.AbsoluteUri);
        foreach (var arg in openCodeArgs)
        {
            startInfo.ArgumentList.Add(arg);
        }

        using var process = Process.Start(startInfo)
            ?? throw new InvalidOperationException($"Failed to start wsl.exe for verified managed WSL OpenCode launch. target={target} root={root} stateLabel={stateLabel} resolvedDistro={resolved.Distro} wslExe={wslExe}.");
        await process.WaitForExitAsync().ConfigureAwait(false);
        return process.ExitCode;
    }

    private static void ValidateHold(bool hold, IReadOnlyList<string> clientArguments)
    {
        if (!hold) return;
        if (!Console.IsOutputRedirected || !Console.IsInputRedirected)
            throw new ArgumentException("Native API connect requires redirected stdout and stdin; closing stdin releases the connection scope.");
        if (clientArguments.Count != 0)
            throw new ArgumentException("Native API connect does not accept a client command; use the returned native HTTP/SSE/RPC connection until stdin EOF.");
    }

    private static async Task ObserveConnectionInputAsync(CancellationTokenSource lifetime)
    {
        try { await Console.OpenStandardInput().CopyToAsync(Stream.Null).ConfigureAwait(false); }
        catch (IOException) { /* A broken input pipe releases the scope just like EOF. */ }
        finally
        {
            // Startup failure can end this one-command process before stdin closes.
            try { lifetime.Cancel(); }
            catch (ObjectDisposedException) { }
        }
    }

    private static async Task<int> HoldConnectionAsync(TurnInlayServerProcess server, string target, string? distro, string profile,
        Task input, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var connection = server.NativeConnection ?? throw new InvalidOperationException("Missing native API connection grant.");
        // This single machine-readable line is deliberately privileged. Do not
        // mirror it to diagnostics, snapshots, provenance, or an interactive TTY.
        var payload = JsonSerializer.SerializeToUtf8Bytes(new
        {
            schemaVersion = 1,
            url = connection.Endpoint.AbsoluteUri,
            username = connection.Credentials.Username,
            password = connection.Credentials.Password,
            id = connection.Id,
            version = connection.Version,
            pid = connection.ProcessId,
            borrowed = connection.Borrowed,
            identity = new { source = connection.Source, sha256 = connection.Sha256, rid = connection.RuntimeIdentifier },
            target, distro, profile,
            lifetime = "stdin-eof",
        });
        // Console.Out intentionally suppresses broken-pipe errors. This privileged
        // IPC write must observe failure so its temporary owner is disposed.
        using (var output = new FileStream(new SafeFileHandle(OperatingSystem.IsWindows() ? GetStdHandle(-11) : (IntPtr)1, ownsHandle: false), FileAccess.Write))
        {
            await output.WriteAsync(payload, cancellationToken).ConfigureAwait(false);
            await output.WriteAsync("\n"u8.ToArray(), cancellationToken).ConfigureAwait(false);
            await output.FlushAsync(cancellationToken).ConfigureAwait(false);
        }
        await input.ConfigureAwait(false);
        return 0;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr GetStdHandle(int standardHandle);

    internal static void ValidateResolvedManagedWslDistro(string resolvedDistro)
    {
        if (!TurnInlayManagedWslWorkspaceInput.IsSupportedManagedUbuntuDistroName(resolvedDistro))
        {
            throw new InvalidOperationException(
                "Refusing final managed WSL OpenCode launch because the resolved distro is outside the exact managed Ubuntu grammar.");
        }
    }

    internal static void ValidateClientArguments(IReadOnlyList<string> args)
    {
        foreach (var arg in args)
        {
            var name = arg.Split('=', 2)[0];
            // Effect's registered header alias also accepts --H. Its wizard is
            // an action even with a false/negated value, and can generate new
            // connection arguments after this parent validation has completed.
            if (name is "--server" or "--standalone" or "--service" or "--stdio" or "--header" or "--H" or "--wizard" or "--no-wizard"
                || arg.StartsWith("-H", StringComparison.Ordinal)
                || arg.StartsWith("//", StringComparison.Ordinal)
                || (arg.StartsWith('/') && (arg.Contains('\\') || arg.Any(char.IsControl))))
            {
                throw new ArgumentException("The native launcher owns the server connection; server/bootstrap overrides are unsupported.");
            }
            // Reject reserved control words even after global flags. The helper
            // does not reimplement native parsing or guess which token is a value.
            if (arg is "serve" or "service" or "upgrade" or "update" or "uninstall" or "attach" or "pair" or "web" or "acp")
            {
                throw new ArgumentException("Control-command tokens are unsupported by the private native launcher; use client commands or an explicit connect scope.");
            }
        }
    }

    internal static (Dictionary<string, string> Options, IReadOnlyList<string> ClientArguments) ReadOptions(
        IReadOnlyList<string> args, bool managedWsl)
    {
        // Never infer a default profile from an unrecognized or ambiguous selector.
        var options = new Dictionary<string, string>(StringComparer.Ordinal);
        for (var index = 0; index < args.Count; index += 2)
        {
            var name = args[index];
            if (name == "--") return (options, args.Skip(index + 1).ToArray());
            var known = managedWsl
                ? name is "--package-root" or "--state-label" or "--target" or "--distro"
                : name is "--root" or "--profile-root";
            if (!known) throw new ArgumentException("Unknown launcher option. Use separate option and value arguments.");
            if (index + 1 >= args.Count || args[index + 1].StartsWith("--", StringComparison.Ordinal)
                || string.IsNullOrWhiteSpace(args[index + 1]))
                throw new ArgumentException($"{name} requires a value.");
            if (!options.TryAdd(name, args[index + 1]))
                throw new ArgumentException($"{name} may be specified only once.");
        }
        return (options, []);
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
expected_facts=$2
state_label=$3
endpoint=$4
shift 4
fail() { printf '%s\n' "$1" >&2; exit 1; }
case "$sidecar" in /*) ;; *) fail 'TurnInlay WSL launcher requires an absolute Linux OpenCode path.' ;; esac
case "$expected_facts" in ''|*[!A-Za-z0-9_-]*) fail 'TurnInlay WSL launcher expected provenance facts are invalid.' ;; esac
case "$state_label" in ''|.|..|*[!A-Za-z0-9._-]*) fail 'TurnInlay WSL launcher state label is invalid.' ;; esac
command -v realpath >/dev/null 2>&1 || fail 'TurnInlay WSL launcher requires realpath.'
command -v stat >/dev/null 2>&1 || fail 'TurnInlay WSL launcher requires stat.'
clear_unsupported_opencode_environment() { unset TURNINLAY_NATIVE_API_ACCESS TURNINLAY_NATIVE_API_MODE TURNINLAY_NATIVE_SOURCE TURNINLAY_NATIVE_SHA256 TURNINLAY_NATIVE_RID OPENCODE_AUTH_CONTENT OPENCODE_AUTO_SHARE TURNINLAY_BUN_PATH TURNINLAY_DISABLE_WORKSPACE_ROUTING TURNINLAY_ENABLE_DEV_SOURCE_LAUNCH TURNINLAY_ENVIRONMENT_ROOT TURNINLAY_MANAGED_WSL_ENVIRONMENT_ROOT TURNINLAY_MANAGED_WSL_PARENT_GRACE_MS TURNINLAY_MANAGED_WSL_STATE_ENVIRONMENT_LABEL TURNINLAY_MANAGED_WSL_STATE_ENVIRONMENT_ROOT_HASH TURNINLAY_MANAGED_WSL_STATE_LAYOUT_VERSION TURNINLAY_RUNTIME_ASSET_ROOT TURNINLAY_UPSTREAM_ROOT TURNINLAY_WSL_LINUX_SIDECAR_PATH TURNINLAY_WSL_PACKAGE_ASSET_ROOT OPENCODE_CLIENT OPENCODE_CONFIG OPENCODE_CONFIG_CONTENT OPENCODE_CLI_CONFIG_CONTENT OPENCODE_FLAGS OPENCODE_CONFIG_DIR OPENCODE_DB OPENCODE_DISABLE_CHANNEL_DB OPENCODE_EXPERIMENTAL OPENCODE_PERMISSION OPENCODE_PLUGIN_META_FILE OPENCODE_PURE OPENCODE_PASSWORD OPENCODE_SERVER_PASSWORD OPENCODE_SERVER_USERNAME OPENCODE_TUI_CONFIG OPENCODE_WORKSPACE_ID; }
verify_native_state_path() { state_path=$1; state_description=$2; [ -d "$state_path" ] || fail "TurnInlay WSL launcher requires $state_description to name an existing native Linux directory."; resolved_state_path=$(realpath "$state_path" 2>/dev/null) || fail "TurnInlay WSL launcher could not resolve $state_description."; [ -n "$resolved_state_path" ] || fail "TurnInlay WSL launcher could not resolve $state_description."; case "$resolved_state_path" in /mnt|/mnt/*) fail "TurnInlay WSL launcher refuses mutable state under /mnt or DrvFs. Path: $state_description." ;; esac; state_path_fs=$(stat -f -c %T "$resolved_state_path" 2>/dev/null) || fail "TurnInlay WSL launcher could not inspect $state_description filesystem."; [ -n "$state_path_fs" ] || fail "TurnInlay WSL launcher could not inspect $state_description filesystem."; case "$state_path_fs" in drvfs|9p) fail "TurnInlay WSL launcher refuses mutable state on DrvFs/9p filesystems. Path: $state_description." ;; esac; }
verify_existing_state_ancestors() { target_path=$1; current_path=$target_path; while [ ! -e "$current_path" ]; do parent_path=${current_path%/*}; [ -n "$parent_path" ] && [ "$parent_path" != "$current_path" ] || fail 'TurnInlay WSL launcher could not find an existing native state root ancestor.'; current_path=$parent_path; done; verify_native_state_path "$current_path" 'native state root ancestor'; }
owned_password=${OPENCODE_PASSWORD:?Owned server password is required.}
clear_unsupported_opencode_environment
native_home=${HOME:-}
[ -n "$native_home" ] || fail 'TurnInlay WSL launcher requires HOME to resolve native Linux state storage.'
case "$native_home" in /*) ;; *) fail 'TurnInlay WSL launcher requires HOME to be an absolute native Linux path.' ;; esac
verify_native_state_path "$native_home" 'HOME'
sidecar_environment_root=$native_home/.local/state/turninlay/$state_label/sidecar-state
sidecar_config_root=$sidecar_environment_root/config
sidecar_data_root=$sidecar_environment_root/data
sidecar_cache_root=$sidecar_environment_root/cache
sidecar_state_root=$sidecar_environment_root/state
sidecar_locks_root=$sidecar_environment_root/locks
verify_existing_state_ancestors "$sidecar_environment_root"
mkdir -p "$sidecar_config_root" "$sidecar_data_root" "$sidecar_cache_root" "$sidecar_state_root" "$sidecar_locks_root"
verify_native_state_path "$sidecar_environment_root" 'TurnInlay WSL sidecar state root'
verify_native_state_path "$sidecar_config_root" 'TurnInlay WSL sidecar config root'
verify_native_state_path "$sidecar_data_root" 'TurnInlay WSL sidecar data root'
verify_native_state_path "$sidecar_cache_root" 'TurnInlay WSL sidecar cache root'
verify_native_state_path "$sidecar_state_root" 'TurnInlay WSL sidecar state child root'
verify_native_state_path "$sidecar_locks_root" 'TurnInlay WSL sidecar locks root'
chmod 700 "$sidecar_environment_root" "$sidecar_config_root" "$sidecar_data_root" "$sidecar_cache_root" "$sidecar_state_root" "$sidecar_locks_root" 2>/dev/null || true
cd "$native_home" || fail 'TurnInlay WSL launcher could not enter native HOME.'
export TURNINLAY_ENVIRONMENT_ROOT="$sidecar_environment_root"
export OPENCODE_PASSWORD="$owned_password"
unset owned_password
export OPENCODE_DISABLE_AUTOUPDATE=1
verifier=__TURNINLAY_VERIFIER__
exec /usr/bin/python3 -I -S -c "$verifier" "$expected_facts" "$sidecar" --server "$endpoint" "$@"
""".Replace("__TURNINLAY_VERIFIER__", TurnInlayManagedWslRunnerSupervisor.ShellQuote(TurnInlayManagedWslRunnerSupervisor.VerifiedExecPython), StringComparison.Ordinal);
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
        Console.Error.WriteLine("  TurnInlay.SidecarLauncher launch-current --root <app-or-artifact-root> [--profile-root <private-profile>] [-- <opencode-args>]");
        Console.Error.WriteLine("  TurnInlay.SidecarLauncher launch-managed-wsl --package-root <app-or-artifact-root> --state-label <profile-label> [--distro <Ubuntu|Ubuntu-*>] [-- <opencode-args>]");
        Console.Error.WriteLine("  TurnInlay.SidecarLauncher connect-current --root <app-or-artifact-root> [--profile-root <private-profile>]");
        Console.Error.WriteLine("  TurnInlay.SidecarLauncher connect-managed-wsl --package-root <app-or-artifact-root> --state-label <profile-label> [--distro <Ubuntu|Ubuntu-*>]");
        Console.Error.WriteLine("Connect emits one privileged JSON connection on redirected stdout and holds until redirected stdin EOF. Borrowers cannot extend or stop the owner.");
    }
}
