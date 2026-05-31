using System.Diagnostics;
using System.Text;
using System.Text.Json;
using OpenCodeAvalonia.Core;

namespace OpenCodeAvalonia.Runtime;

internal static class OpenCodeManagedWslRunnerSupervisor
{
    internal const string ReadyMarker = "__OCA_MANAGED_WSL_READY__";
    internal const string ParentGracefulShutdownTimeoutMillisecondsEnvironmentVariable = "OPENCODE_AVALONIA_MANAGED_WSL_PARENT_GRACE_MS";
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
        string? wslExecutablePath = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(distro);
        ArgumentException.ThrowIfNullOrWhiteSpace(linuxExecutablePath);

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
        var builder = new StringBuilder();
        foreach (var line in new[]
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
                     "[ \"$port\" -ge 0 ] && [ \"$port\" -le 65535 ] || fail 'Managed WSL runner port is outside the valid range.'",
                     "case \"$pure\" in 0|1) ;; *) fail 'Managed WSL runner pure flag is invalid.' ;; esac",
                     "case \"$diagnostics\" in 0|1) ;; *) fail 'Managed WSL runner diagnostics flag is invalid.' ;; esac",
                     "case \"$launch_id\" in oca-[A-Za-z0-9]*) ;; *) fail 'Managed WSL runner launch id is invalid.' ;; esac",
                     "runtime_root=${XDG_RUNTIME_DIR:-${TMPDIR:-/tmp}}/opencode-avalonia/managed-wsl-runner",
                     "umask 077",
                     "mkdir -p \"$runtime_root\"",
                     "metadata=$runtime_root/$launch_id.metadata",
                     "stdout_log=$runtime_root/$launch_id.stdout",
                     "stderr_log=$runtime_root/$launch_id.stderr",
                     ": > \"$stdout_log\"",
                     ": > \"$stderr_log\"",
                     ": > \"$metadata\"",
                     "ready_sent=0",
                     "validate_endpoint() { endpoint=$1; case \"$endpoint\" in http://127.0.0.1:*|http://localhost:*|http://[::1]:*) ;; *) return 1 ;; esac; if [ \"$port\" != \"0\" ]; then case \"$endpoint\" in *:\"$port\"|*:\"$port\"/) ;; *) return 1 ;; esac; fi; return 0; }",
                     "json_escape() { printf '%s' \"$1\" | sed 's/\\\\/\\\\\\\\/g; s/\"/\\\\\"/g'; }",
                     "emit_ready() { endpoint=$1; [ \"$ready_sent\" = \"0\" ] || return 0; validate_endpoint \"$endpoint\" || return 0; escaped=$(json_escape \"$endpoint\"); printf '%s {\"endpoint\":\"%s\"}\\n' '" + ReadyMarker + "' \"$escaped\"; ready_sent=1; }",
                     "handle_line() { line=$1; case \"$line\" in *'opencode server listening on '*) endpoint=${line##*opencode server listening on }; emit_ready \"$endpoint\" ;; esac; printf '%s\\n' \"$line\"; }",
                     "verify_target_group() { [ -n \"${sidecar_pid:-}\" ] || return 1; [ -n \"${sidecar_pgid:-}\" ] || return 1; [ -n \"${sidecar_start:-}\" ] || return 1; [ \"$sidecar_pgid\" = \"$sidecar_pid\" ] || return 1; current_start=$(awk '{print $22}' \"/proc/$sidecar_pid/stat\" 2>/dev/null || true); [ \"$current_start\" = \"$sidecar_start\" ] || return 1; current_exe=$(readlink -f \"/proc/$sidecar_pid/exe\" 2>/dev/null || true); [ \"$current_exe\" = \"$sidecar_exe\" ] || return 1; grep -qx \"sidecar_pgid=$sidecar_pgid\" \"$metadata\" 2>/dev/null || return 1; return 0; }",
                      "stop_verified_group() { verify_target_group || return 0; kill -TERM -- -\"$sidecar_pgid\" 2>/dev/null || true; i=0; while kill -0 -- -\"$sidecar_pgid\" 2>/dev/null && [ $i -lt " + RunnerTerminatePollCount + " ]; do i=$((i + 1)); sleep 0.1; done; if kill -0 -- -\"$sidecar_pgid\" 2>/dev/null; then kill -KILL -- -\"$sidecar_pgid\" 2>/dev/null || true; fi; }",
                     "cleanup() { status=$?; trap - EXIT INT TERM HUP; stop_verified_group; [ -n \"${stdout_reader:-}\" ] && kill \"$stdout_reader\" 2>/dev/null || true; [ -n \"${stderr_reader:-}\" ] && kill \"$stderr_reader\" 2>/dev/null || true; [ -n \"${liveness_reader:-}\" ] && kill \"$liveness_reader\" 2>/dev/null || true; rm -f -- \"$metadata\" \"$stdout_log\" \"$stderr_log\"; exit $status; }",
                     "trap cleanup EXIT INT TERM HUP",
                     "args='serve --hostname \"$hostname\" --port \"$port\" --print-logs'",
                     "[ \"$pure\" = \"0\" ] || args=$args' --pure'",
                     "setsid -- \"$sidecar\" serve --hostname \"$hostname\" --port \"$port\" --print-logs $([ \"$pure\" = \"1\" ] && printf '%s' --pure) >\"$stdout_log\" 2>\"$stderr_log\" &",
                     "sidecar_pid=$!",
                     "sidecar_pgid=$sidecar_pid",
                     "sidecar_start=$(awk '{print $22}' \"/proc/$sidecar_pid/stat\" 2>/dev/null || true)",
                     "sidecar_exe=$(readlink -f \"/proc/$sidecar_pid/exe\" 2>/dev/null || true)",
                     "[ -n \"$sidecar_start\" ] || fail 'Managed WSL runner could not read sidecar process metadata.'",
                     "[ \"$sidecar_exe\" = \"$sidecar\" ] || fail 'Managed WSL runner sidecar executable metadata mismatch.'",
                     "{ printf 'launch_id=%s\\n' \"$launch_id\"; printf 'sidecar_path=%s\\n' \"$sidecar\"; printf 'sidecar_pid=%s\\n' \"$sidecar_pid\"; printf 'sidecar_pgid=%s\\n' \"$sidecar_pgid\"; printf 'sidecar_start=%s\\n' \"$sidecar_start\"; printf 'hostname=%s\\n' \"$hostname\"; printf 'port=%s\\n' \"$port\"; printf 'pure=%s\\n' \"$pure\"; printf 'diagnostics=%s\\n' \"$diagnostics\"; } > \"$metadata\"",
                     "tail -n +1 -f \"$stdout_log\" | while IFS= read -r line; do handle_line \"$line\"; done & stdout_reader=$!",
                     "tail -n +1 -f \"$stderr_log\" | while IFS= read -r line; do handle_line \"$line\"; done & stderr_reader=$!",
                     "( while IFS= read -r _; do :; done; stop_verified_group ) & liveness_reader=$!",
                     "wait \"$sidecar_pid\"",
                 })
        {
            builder.AppendLine(line);
        }

        return builder.ToString();
    }
}
