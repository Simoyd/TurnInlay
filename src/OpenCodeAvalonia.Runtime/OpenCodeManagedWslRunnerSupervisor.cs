using System.Diagnostics;
using System.Text.Json;
using OpenCodeAvalonia.Core;

namespace OpenCodeAvalonia.Runtime;

internal static class OpenCodeManagedWslRunnerSupervisor
{
    internal const string ReadyMarker = "__OCA_MANAGED_WSL_READY__";
    internal const string ChildOutputPrefix = "__OCA_MANAGED_WSL_CHILD__";
    internal const string ParentGracefulShutdownTimeoutMillisecondsEnvironmentVariable = "OPENCODE_AVALONIA_MANAGED_WSL_PARENT_GRACE_MS";
    internal const string SidecarEnvironmentRootEnvironmentVariable = "OPENCODE_AVALONIA_MANAGED_WSL_ENVIRONMENT_ROOT";
    internal const int RunnerTerminateThenKillBudgetMilliseconds = 5000;
    internal const int RunnerTerminatePollIntervalMilliseconds = 100;
    internal const int RunnerTerminatePollCount = RunnerTerminateThenKillBudgetMilliseconds / RunnerTerminatePollIntervalMilliseconds;
    internal const int ParentGracefulShutdownTimeoutMilliseconds = RunnerTerminateThenKillBudgetMilliseconds + 2000;

    internal static (ProcessStartInfo StartInfo, string Description) CreateLaunch(
        string distro,
        string linuxExecutablePath,
        string description,
        string hostname,
        int port,
        bool pureMode,
        OpenCodeSidecarConnectionCredentials credentials,
        bool streamDiagnosticsEnabled,
        string? wslExecutablePath = null,
        string? sidecarEnvironmentRoot = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(distro);
        ArgumentException.ThrowIfNullOrWhiteSpace(linuxExecutablePath);

        if (port <= 0 || port > 65535)
        {
            throw new InvalidOperationException("Managed WSL runner launch requires a concrete non-zero port selected by the parent.");
        }

        if (!linuxExecutablePath.StartsWith("/", StringComparison.Ordinal))
        {
            throw new InvalidOperationException("Managed WSL runner launch requires an absolute Linux sidecar path.");
        }

        var normalized = OpenCodeSidecarConnectionSecurity.NormalizeBuiltInRequest(
            new OpenCodeSidecarLeaseRequest("/", hostname, port, pureMode, OpenCodeRuntimeAcquisitionKind.ManagedWsl, OpenCodeRuntimeTargetKind.WslDistro, distro));
        var launchId = "oca-" + Guid.NewGuid().ToString("N");
        var startInfo = new ProcessStartInfo
        {
            FileName = string.IsNullOrWhiteSpace(wslExecutablePath)
                ? OpenCodeRuntimeSidecarResolver.ResolveWslExecutablePath()
                : wslExecutablePath,
            WorkingDirectory = OpenCodeServerProcess.ResolveNeutralSidecarStartupDirectory(),
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
        };

        OpenCodeSidecarConnectionSecurity.ApplyWslLaunchEnvironment(startInfo, credentials);
        startInfo.Environment[ParentGracefulShutdownTimeoutMillisecondsEnvironmentVariable] = ParentGracefulShutdownTimeoutMilliseconds.ToString();
        ApplyManagedWslSidecarStateEnvironment(startInfo, sidecarEnvironmentRoot);
        if (streamDiagnosticsEnabled)
        {
            startInfo.Environment[OpenCodeRuntimeStreamDiagnostics.EnvironmentVariableName] = "1";
            OpenCodeSidecarConnectionSecurity.ExportWslEnvironmentVariable(startInfo, OpenCodeRuntimeStreamDiagnostics.EnvironmentVariableName);
        }
        else
        {
            startInfo.Environment.Remove(OpenCodeRuntimeStreamDiagnostics.EnvironmentVariableName);
        }

        startInfo.ArgumentList.Add("--distribution");
        startInfo.ArgumentList.Add(distro);
        startInfo.ArgumentList.Add("--exec");
        startInfo.ArgumentList.Add("/bin/sh");
        startInfo.ArgumentList.Add("-lc");
        startInfo.ArgumentList.Add(CreateRunnerScript());
        startInfo.ArgumentList.Add("oca-managed-wsl-runner");
        startInfo.ArgumentList.Add(linuxExecutablePath);
        startInfo.ArgumentList.Add(normalized.Hostname);
        startInfo.ArgumentList.Add(normalized.Port.ToString());
        startInfo.ArgumentList.Add(normalized.PureMode ? "1" : "0");
        startInfo.ArgumentList.Add(streamDiagnosticsEnabled ? "1" : "0");
        startInfo.ArgumentList.Add(launchId);

        return (startInfo, description + " via managed WSL runner/supervisor");
    }

    private static void ApplyManagedWslSidecarStateEnvironment(ProcessStartInfo startInfo, string? sidecarEnvironmentRoot)
    {
        if (string.IsNullOrWhiteSpace(sidecarEnvironmentRoot))
        {
            return;
        }

        var root = Path.GetFullPath(sidecarEnvironmentRoot);
        Directory.CreateDirectory(root);
        Directory.CreateDirectory(Path.Combine(root, "config"));
        Directory.CreateDirectory(Path.Combine(root, "data"));
        Directory.CreateDirectory(Path.Combine(root, "cache"));
        Directory.CreateDirectory(Path.Combine(root, "state"));
        Directory.CreateDirectory(Path.Combine(root, "home"));
        startInfo.Environment[SidecarEnvironmentRootEnvironmentVariable] = root;
        OpenCodeSidecarConnectionSecurity.ExportWslPathEnvironmentVariable(startInfo, SidecarEnvironmentRootEnvironmentVariable);
    }

    internal static bool TryParseReadiness(string line, out Uri endpoint)
    {
        endpoint = null!;
        if (string.IsNullOrWhiteSpace(line) || !line.StartsWith(ReadyMarker + " ", StringComparison.Ordinal))
        {
            return false;
        }

        var payload = line[(ReadyMarker.Length + 1)..].Trim();
        try
        {
            using var document = JsonDocument.Parse(payload);
            if (!document.RootElement.TryGetProperty("endpoint", out var value)
                || value.ValueKind != JsonValueKind.String
                || !Uri.TryCreate(value.GetString(), UriKind.Absolute, out var parsed))
            {
                return false;
            }

            endpoint = parsed;
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    internal static bool IsRunnerLaunch(ProcessStartInfo startInfo)
    {
        ArgumentNullException.ThrowIfNull(startInfo);

        if (!string.Equals(Path.GetFileName(startInfo.FileName), "wsl.exe", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var execIndex = startInfo.ArgumentList.IndexOf("--exec");
        var scriptIndex = startInfo.ArgumentList.IndexOf("-lc");
        return execIndex >= 0
            && execIndex + 1 < startInfo.ArgumentList.Count
            && string.Equals(startInfo.ArgumentList[execIndex + 1], "/bin/sh", StringComparison.Ordinal)
            && scriptIndex >= 0
            && scriptIndex + 2 < startInfo.ArgumentList.Count
            && string.Equals(startInfo.ArgumentList[scriptIndex + 2], "oca-managed-wsl-runner", StringComparison.Ordinal);
    }

    internal static string CreateRunnerScript()
    {
        var lines = new[]
        {
            "set -eu",
            "fail() { printf '%s\\n' \"$1\" >&2; exit 1; }",
            "sidecar=$1",
            "hostname=$2",
            "port=$3",
            "pure=$4",
            "diagnostics=$5",
            "launch_id=$6",
            "case \"$sidecar\" in /*) ;; *) fail 'Managed WSL runner requires an absolute sidecar path.' ;; esac",
            "case \"$hostname\" in 127.0.0.1|localhost|::1) ;; *) fail 'Managed WSL runner requires loopback hostname.' ;; esac",
            "case \"$port\" in ''|*[!0-9]*) fail 'Managed WSL runner requires a numeric port.' ;; esac",
            "[ \"$port\" -ge 1 ] && [ \"$port\" -le 65535 ] || fail 'Managed WSL runner requires a concrete non-zero port.'",
            "case \"$pure\" in 0|1) ;; *) fail 'Managed WSL runner pure flag is invalid.' ;; esac",
            "case \"$diagnostics\" in 0|1) ;; *) fail 'Managed WSL runner diagnostics flag is invalid.' ;; esac",
            "case \"$launch_id\" in oca-[A-Za-z0-9]*) ;; *) fail 'Managed WSL runner launch id is invalid.' ;; esac",
            "umask 077",
            "sidecar_environment_root=${" + SidecarEnvironmentRootEnvironmentVariable + ":-}",
            "if [ -n \"$sidecar_environment_root\" ]; then",
            "case \"$sidecar_environment_root\" in /*) ;; *) converted_sidecar_environment_root=$(wslpath -u \"$sidecar_environment_root\" 2>/dev/null || true); case \"$converted_sidecar_environment_root\" in /*) sidecar_environment_root=$converted_sidecar_environment_root ;; *) fail 'Managed WSL runner environment root must be an absolute Linux path or convertible to one with wslpath.' ;; esac ;; esac",
            "sidecar_config_root=$sidecar_environment_root/config",
            "sidecar_data_root=$sidecar_environment_root/data",
            "sidecar_cache_root=$sidecar_environment_root/cache",
            "sidecar_state_root=$sidecar_environment_root/state",
            "sidecar_home=$sidecar_environment_root/home",
            "mkdir -p \"$sidecar_config_root\" \"$sidecar_data_root\" \"$sidecar_cache_root\" \"$sidecar_state_root\" \"$sidecar_home\"",
            "chmod 700 \"$sidecar_environment_root\" \"$sidecar_config_root\" \"$sidecar_data_root\" \"$sidecar_cache_root\" \"$sidecar_state_root\" \"$sidecar_home\" 2>/dev/null || true",
            "export HOME=\"$sidecar_home\"",
            "export XDG_CONFIG_HOME=\"$sidecar_config_root\"",
            "export XDG_DATA_HOME=\"$sidecar_data_root\"",
            "export XDG_CACHE_HOME=\"$sidecar_cache_root\"",
            "export XDG_STATE_HOME=\"$sidecar_state_root\"",
            "export OPENCODE_CONFIG_DIR=\"$sidecar_config_root\"",
            "export OPENCODE_DB=\"$sidecar_data_root/opencode.db\"",
            "export OPENCODE_PLUGIN_META_FILE=\"$sidecar_state_root/plugin-meta.json\"",
            "export OPENCODE_AVALONIA_ENVIRONMENT_ROOT=\"$sidecar_environment_root\"",
            "unset OPENCODE_CONFIG OPENCODE_CONFIG_CONTENT OPENCODE_TUI_CONFIG OPENCODE_WORKSPACE_ID OPENCODE_PURE OPENCODE_PERMISSION",
            "fi",
            "runtime_root=${XDG_RUNTIME_DIR:-${TMPDIR:-/tmp}}/opencode-avalonia/managed-wsl-runner",
            "mkdir -p \"$runtime_root\"",
            "exec 3<&0",
            "metadata=$runtime_root/$launch_id.metadata",
            "stdout_log=$runtime_root/$launch_id.stdout",
            "stderr_log=$runtime_root/$launch_id.stderr",
            "stdout_pipe=$runtime_root/$launch_id.stdout.pipe",
            "stderr_pipe=$runtime_root/$launch_id.stderr.pipe",
            "rm -f -- \"$stdout_pipe\" \"$stderr_pipe\"",
            "mkfifo \"$stdout_pipe\" \"$stderr_pipe\"",
            ": > \"$stdout_log\"",
            ": > \"$stderr_log\"",
            ": > \"$metadata\"",
            "ready_sent=0",
            "sidecar_resolved=$(readlink -f \"$sidecar\" 2>/dev/null || true)",
            "validate_endpoint() { endpoint=$1; case \"$endpoint\" in http://127.0.0.1:*|http://localhost:*|http://\\[::1\\]:*) ;; *) return 1 ;; esac; case \"$endpoint\" in *:\"$port\"|*:\"$port\"/) ;; *) return 1 ;; esac; return 0; }",
            "json_escape() { printf '%s' \"$1\" | sed 's/\\\\/\\\\\\\\/g; s/\"/\\\\\"/g'; }",
            "emit_ready() { endpoint=$1; [ \"$ready_sent\" = \"0\" ] || return 0; validate_endpoint \"$endpoint\" || return 0; escaped=$(json_escape \"$endpoint\"); printf '%s {\"endpoint\":\"%s\"}\\n' '" + ReadyMarker + "' \"$escaped\"; ready_sent=1; }",
            "handle_line() { line=$1; case \"$line\" in *'opencode server listening on '*) endpoint=${line##*opencode server listening on }; emit_ready \"$endpoint\" ;; esac; printf '%s %s\\n' '" + ChildOutputPrefix + "' \"$line\"; }",
            "group_has_live_members() { [ -n \"${sidecar_pgid:-}\" ] || return 1; awk -v pgid=\"$sidecar_pgid\" 'BEGIN { found=0 } { rest=$0; sub(/^[0-9]+ \\([^)]*\\) /, \"\", rest); split(rest, f, \" \" ); if (f[1] != \"Z\" && f[3] == pgid) found=1 } END { exit found ? 0 : 1 }' /proc/[0-9]*/stat 2>/dev/null; }",
            "sidecar_command_matches() { current_cmdline=$(tr '\\0' '\\n' < \"/proc/$sidecar_pid/cmdline\" 2>/dev/null || true); printf '%s\\n' \"$current_cmdline\" | grep -Fx -- \"$sidecar\" >/dev/null 2>&1 && return 0; [ -n \"$sidecar_resolved\" ] && printf '%s\\n' \"$current_cmdline\" | grep -Fx -- \"$sidecar_resolved\" >/dev/null 2>&1; }",
            "classify_target_group() { cleanup_status=no-live-target; cleanup_evidence=no-sidecar-launched; [ -n \"${sidecar_pid:-}\" ] || return 2; [ -n \"${sidecar_pgid:-}\" ] || { cleanup_status=uncertain; cleanup_evidence=missing-sidecar-pgid; return 1; }; [ \"$sidecar_pgid\" = \"$sidecar_pid\" ] || { cleanup_status=uncertain; cleanup_evidence=sidecar-pgid-mismatch; return 1; }; if ! kill -0 \"$sidecar_pid\" 2>/dev/null && ! group_has_live_members; then cleanup_status=no-live-target; cleanup_evidence=target-group-not-running; return 2; fi; current_start=$(awk '{print $22}' \"/proc/$sidecar_pid/stat\" 2>/dev/null || true); [ -n \"$current_start\" ] || { if ! group_has_live_members; then cleanup_status=no-live-target; cleanup_evidence=target-group-not-running; return 2; fi; cleanup_status=uncertain; cleanup_evidence=target-process-metadata-unavailable; return 1; }; [ -n \"${sidecar_start:-}\" ] || { cleanup_status=uncertain; cleanup_evidence=missing-sidecar-start; return 1; }; [ \"$current_start\" = \"$sidecar_start\" ] || { cleanup_status=uncertain; cleanup_evidence=target-start-mismatch; return 1; }; current_exe=$(readlink -f \"/proc/$sidecar_pid/exe\" 2>/dev/null || true); cleanup_status=live-owned-target; cleanup_evidence=pid-start-pgid-verified; if [ -n \"$current_exe\" ] && [ -n \"${sidecar_exe:-}\" ] && [ \"$current_exe\" != \"$sidecar_exe\" ]; then if sidecar_command_matches; then cleanup_evidence=pid-start-pgid-and-script-cmdline-verified; else cleanup_evidence=pid-start-pgid-verified-exe-different; fi; fi; return 0; }",
            "wait_for_group_exit() { i=0; while group_has_live_members && [ $i -lt " + RunnerTerminatePollCount + " ]; do i=$((i + 1)); sleep 0.1; done; ! group_has_live_members; }",
            "stop_owned_group() { classify_target_group; stop_evidence=$cleanup_evidence; stop_uncertain=0; case \"$cleanup_status\" in no-live-target) return 0 ;; uncertain) [ -n \"${sidecar_pid:-}\" ] && [ -n \"${sidecar_pgid:-}\" ] && [ \"$sidecar_pgid\" = \"$sidecar_pid\" ] && group_has_live_members || return 1; stop_uncertain=1 ;; esac; kill -TERM -\"$sidecar_pgid\" 2>/dev/null || true; if wait_for_group_exit; then if [ \"$stop_uncertain\" = \"1\" ]; then cleanup_status=uncertain; cleanup_evidence=term-stopped-in-memory-group-after-$stop_evidence; return 1; else cleanup_status=cleanup-success; cleanup_evidence=term-stopped-owned-group; return 0; fi; fi; kill -KILL -\"$sidecar_pgid\" 2>/dev/null || true; if wait_for_group_exit; then if [ \"$stop_uncertain\" = \"1\" ]; then cleanup_status=uncertain; cleanup_evidence=kill-stopped-in-memory-group-after-$stop_evidence; return 1; else cleanup_status=cleanup-success; cleanup_evidence=kill-stopped-owned-group; return 0; fi; fi; cleanup_status=uncertain; cleanup_evidence=owned-group-survived-kill-after-$stop_evidence; return 1; }",
            "mark_cleanup_uncertain() { { printf 'cleanup_status=%s\\n' \"$cleanup_status\"; printf 'cleanup_evidence=%s\\n' \"$cleanup_evidence\"; } >> \"$metadata\" 2>/dev/null || true; }",
            "stop_log_readers() { [ -n \"${stdout_tail:-}\" ] && kill \"$stdout_tail\" 2>/dev/null || true; [ -n \"${stderr_tail:-}\" ] && kill \"$stderr_tail\" 2>/dev/null || true; [ -n \"${stdout_reader:-}\" ] && kill \"$stdout_reader\" 2>/dev/null || true; [ -n \"${stderr_reader:-}\" ] && kill \"$stderr_reader\" 2>/dev/null || true; [ -n \"${stdout_tail:-}\" ] && wait \"$stdout_tail\" 2>/dev/null || true; [ -n \"${stderr_tail:-}\" ] && wait \"$stderr_tail\" 2>/dev/null || true; [ -n \"${stdout_reader:-}\" ] && wait \"$stdout_reader\" 2>/dev/null || true; [ -n \"${stderr_reader:-}\" ] && wait \"$stderr_reader\" 2>/dev/null || true; }",
            "cleanup_resources() { cleanup_succeeded=0; if stop_owned_group; then cleanup_succeeded=1; else mark_cleanup_uncertain; fi; stop_log_readers; rm -f -- \"$stdout_pipe\" \"$stderr_pipe\"; [ \"$cleanup_succeeded\" = \"1\" ] && rm -f -- \"$metadata\" \"$stdout_log\" \"$stderr_log\"; }",
            "cleanup() { status=$?; set +e; trap - EXIT INT TERM HUP; cleanup_resources; [ -n \"${liveness_reader:-}\" ] && kill \"$liveness_reader\" 2>/dev/null || true; [ -n \"${liveness_reader:-}\" ] && wait \"$liveness_reader\" 2>/dev/null || true; exit $status; }",
            "trap cleanup EXIT INT TERM HUP",
            "setsid -- \"$sidecar\" serve --hostname \"$hostname\" --port \"$port\" --print-logs $([ \"$pure\" = \"1\" ] && printf '%s' --pure) 3<&- </dev/null >\"$stdout_log\" 2>\"$stderr_log\" &",
            "sidecar_pid=$!",
            "sidecar_pgid=$sidecar_pid",
            "sidecar_start=$(awk '{print $22}' \"/proc/$sidecar_pid/stat\" 2>/dev/null || true)",
            "sidecar_exe=$(readlink -f \"/proc/$sidecar_pid/exe\" 2>/dev/null || true)",
            "[ -n \"$sidecar_start\" ] || fail 'Managed WSL runner could not read sidecar process metadata.'",
            "[ -n \"$sidecar_exe\" ] || fail 'Managed WSL runner could not read sidecar executable metadata.'",
            "if [ -n \"$sidecar_resolved\" ] && [ \"$sidecar_exe\" != \"$sidecar_resolved\" ] && ! sidecar_command_matches; then fail 'Managed WSL runner sidecar executable metadata mismatch.'; fi",
            "{ printf 'launch_id=%s\\n' \"$launch_id\"; printf 'sidecar_path=%s\\n' \"$sidecar\"; printf 'sidecar_pid=%s\\n' \"$sidecar_pid\"; printf 'sidecar_pgid=%s\\n' \"$sidecar_pgid\"; printf 'sidecar_start=%s\\n' \"$sidecar_start\"; printf 'hostname=%s\\n' \"$hostname\"; printf 'port=%s\\n' \"$port\"; printf 'pure=%s\\n' \"$pure\"; printf 'diagnostics=%s\\n' \"$diagnostics\"; } > \"$metadata\"",
            "while IFS= read -r line; do handle_line \"$line\"; done < \"$stdout_pipe\" & stdout_reader=$!",
            "while IFS= read -r line; do handle_line \"$line\"; done < \"$stderr_pipe\" & stderr_reader=$!",
            "tail -n +1 -f \"$stdout_log\" > \"$stdout_pipe\" & stdout_tail=$!",
            "tail -n +1 -f \"$stderr_log\" > \"$stderr_pipe\" & stderr_tail=$!",
            "( set +e; while IFS= read -r _; do :; done; cleanup_resources; kill -TERM $$ 2>/dev/null || true ) <&3 & liveness_reader=$!",
            "wait \"$sidecar_pid\"",
        };

        return string.Join("\n", lines) + "\n";
    }
}
