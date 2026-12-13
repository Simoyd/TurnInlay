using System.Diagnostics;
using System.Text;
using System.Text.Json;
using OpenCodeAvalonia.Core;

namespace OpenCodeAvalonia.Runtime;

internal static class OpenCodeManagedWslRunnerSupervisor
{
    internal const string ReadyMarker = "__OCA_MANAGED_WSL_READY__";
    internal const string ChildOutputPrefix = "__OCA_MANAGED_WSL_CHILD__";
    internal const string ParentGracefulShutdownTimeoutMillisecondsEnvironmentVariable = "OPENCODE_AVALONIA_MANAGED_WSL_PARENT_GRACE_MS";
    internal const string SidecarEnvironmentRootEnvironmentVariable = "OPENCODE_AVALONIA_MANAGED_WSL_ENVIRONMENT_ROOT";
    internal const string StateEnvironmentLabelEnvironmentVariable = "OPENCODE_AVALONIA_MANAGED_WSL_STATE_ENVIRONMENT_LABEL";
    internal const int RunnerTerminateThenKillBudgetMilliseconds = 5000;
    internal const int RunnerTerminatePollIntervalMilliseconds = 100;
    internal const int RunnerTerminatePollCount = RunnerTerminateThenKillBudgetMilliseconds / RunnerTerminatePollIntervalMilliseconds;
    internal const int ParentGracefulShutdownTimeoutMilliseconds = RunnerTerminateThenKillBudgetMilliseconds + 2000;
    private const int ExpectedSha256Characters = 64;

    internal const string VerifiedExecPython = """
import base64, fcntl, hashlib, json, os, stat, sys

MAX_STAMP = 1024 * 1024
MAX_SCALAR = 4096
MAX_DEPTH = 32

def fail(message):
    raise RuntimeError(message)

def object_no_duplicates(pairs):
    result = {}
    for key, value in pairs:
        if key in result:
            fail("duplicate JSON property: " + key)
        result[key] = value
    return result

def check_scalars(value, depth=0):
    if depth > MAX_DEPTH:
        fail("JSON depth exceeds verifier limit")
    if isinstance(value, str):
        if len(value) > MAX_SCALAR:
            fail("oversized JSON string")
    elif isinstance(value, list):
        for item in value:
            check_scalars(item, depth + 1)
    elif isinstance(value, dict):
        for key, item in value.items():
            if len(key) > MAX_SCALAR:
                fail("oversized JSON property name")
            check_scalars(item, depth + 1)

def decode_json(encoded):
    if len(encoded) > 16384:
        fail("expected facts are oversized")
    padding = "=" * ((4 - len(encoded) % 4) % 4)
    raw = base64.urlsafe_b64decode((encoded + padding).encode("ascii"))
    value = json.loads(raw.decode("utf-8", "strict"), object_pairs_hook=object_no_duplicates)
    check_scalars(value)
    return value

def open_parent_no_follow(path):
    if not path.startswith("/"):
        fail("candidate path must be absolute")
    components = [item for item in path.split("/") if item]
    if not components:
        fail("candidate path is invalid")
    parent = os.open("/", os.O_RDONLY | os.O_DIRECTORY | os.O_CLOEXEC)
    try:
        for component in components[:-1]:
            if component in (".", ".."):
                fail("dot path components are forbidden")
            next_fd = os.open(component, os.O_RDONLY | os.O_DIRECTORY | os.O_NOFOLLOW | os.O_CLOEXEC, dir_fd=parent)
            os.close(parent)
            parent = next_fd
        return parent, components[-1]
    except:
        os.close(parent)
        raise

def read_bounded(fd):
    chunks = []
    total = 0
    while True:
        chunk = os.read(fd, min(65536, MAX_STAMP + 1 - total))
        if not chunk:
            break
        chunks.append(chunk)
        total += len(chunk)
        if total > MAX_STAMP:
            fail("stamp is oversized")
    if total == 0:
        fail("stamp is empty")
    return b"".join(chunks)

expected = decode_json(sys.argv[1])
candidate = sys.argv[2]
sidecar_args = sys.argv[3:]
parent, executable_name = open_parent_no_follow(candidate)
try:
    if executable_name != expected["executableName"]:
        fail("executable name mismatch")
    stamp_fd = os.open("opencode-dev-sidecar.stamp.json", os.O_RDONLY | os.O_NONBLOCK | os.O_NOFOLLOW | os.O_CLOEXEC, dir_fd=parent)
    try:
        stamp_stat = os.fstat(stamp_fd)
        if not stat.S_ISREG(stamp_stat.st_mode) or stamp_stat.st_size <= 0 or stamp_stat.st_size > MAX_STAMP:
            fail("stamp is not a bounded nonempty regular file")
        stamp_bytes = read_bounded(stamp_fd)
    finally:
        os.close(stamp_fd)
    stamp_doc = json.loads(stamp_bytes.decode("utf-8", "strict"), object_pairs_hook=object_no_duplicates)
    check_scalars(stamp_doc)
    if hashlib.sha256(stamp_bytes).hexdigest().lower() != expected["stampSha256"].lower():
        fail("provenance stamp digest mismatch")
    identity = stamp_doc["identity"]
    stamped_hash = stamp_doc.get("appLocal", stamp_doc.get("cache", {})).get("executableSha256")
    if stamp_doc["schemaVersion"] != expected["schemaVersion"] or identity["devVersion"] != expected["devVersion"] or identity["runtimeIdentifier"] != expected["runtimeIdentifier"] or identity["parentGitlink"] != expected["parentGitlink"] or identity["upstreamCommit"] != expected["upstreamCommit"] or identity["executableName"] != expected["executableName"] or stamped_hash.lower() != expected["executableSha256"].lower():
        fail("provenance stamp mismatch")
    source = os.open(executable_name, os.O_RDONLY | os.O_NONBLOCK | os.O_NOFOLLOW | os.O_CLOEXEC, dir_fd=parent)
finally:
    os.close(parent)

try:
    source_stat = os.fstat(source)
    if not stat.S_ISREG(source_stat.st_mode) or source_stat.st_size <= 0 or source_stat.st_mode & 0o111 == 0:
        fail("candidate is not a nonempty executable regular file")
    if not hasattr(os, "memfd_create"):
        fail("memfd_create is unavailable")
    sealed = os.memfd_create("opencodeavalonia-sidecar", os.MFD_CLOEXEC | os.MFD_ALLOW_SEALING)
    digest = hashlib.sha256()
    copied = 0
    while True:
        chunk = os.read(source, 65536)
        if not chunk:
            break
        digest.update(chunk)
        view = memoryview(chunk)
        while view:
            written = os.write(sealed, view)
            if written <= 0:
                fail("sealed copy write failed")
            view = view[written:]
        copied += len(chunk)
    if copied != source_stat.st_size or digest.hexdigest().lower() != expected["executableSha256"].lower():
        fail("candidate executable hash mismatch")
finally:
    os.close(source)

required_names = ("F_SEAL_SEAL", "F_SEAL_SHRINK", "F_SEAL_GROW", "F_SEAL_WRITE")
if any(not hasattr(fcntl, name) for name in required_names) or not hasattr(fcntl, "F_ADD_SEALS") or not hasattr(fcntl, "F_GET_SEALS"):
    fail("required memfd seals are unavailable")
required_seals = sum(getattr(fcntl, name) for name in required_names) | getattr(fcntl, "F_SEAL_FUTURE_WRITE", 0x0010)
os.fchmod(sealed, 0o500)
fcntl.fcntl(sealed, fcntl.F_ADD_SEALS, required_seals)
actual_seals = fcntl.fcntl(sealed, fcntl.F_GET_SEALS)
if actual_seals & required_seals != required_seals:
    fail("required memfd seals were not applied")
os.set_inheritable(sealed, True)
sealed_path = "/proc/self/fd/" + str(sealed)
if not os.path.exists(sealed_path):
    fail("/proc/self/fd is unavailable")
os.execve(sealed_path, [sealed_path] + sidecar_args, os.environ)
""";

    private const string BoundedOutputRelayPython = """
import json, os, sys

MAX_LINE = 8192
needle = b"server listening on "
port = sys.argv[1]
ready_marker = sys.argv[2]
child_prefix = sys.argv[3]
ready = False
buffer = bytearray()

def emit(raw):
    global ready
    if raw == b"__OCA_NATIVE_PROFILE_BUSY__":
        print(raw.decode("ascii"), flush=True)
        return
    if os.environ.get("OPENCODE_AVALONIA_NATIVE_API_MODE") == "connect":
        if not ready and raw.startswith(b"__OCA_NATIVE_CONNECTION__ "):
            # This is an intentional privileged parent channel, never diagnostics.
            # The parent validates origin and exact artifact identity before use.
            print(raw.decode("utf-8", "strict"), flush=True)
            ready = True
        print(child_prefix + " [sidecar output content omitted]", flush=True)
        return
    if not ready:
        index = raw.find(needle)
        if index >= 0:
            endpoint = raw[index + len(needle):].decode("utf-8", "replace").strip().split()[0]
            if endpoint.rstrip("/") in ("http://127.0.0.1:" + port, "http://localhost:" + port, "http://[::1]:" + port):
                print(ready_marker + " " + json.dumps({"endpoint": endpoint}, separators=(",", ":")), flush=True)
                ready = True
    print(child_prefix + " [sidecar output content omitted]", flush=True)

while True:
    chunk = sys.stdin.buffer.read1(4096)
    if not chunk:
        break
    buffer.extend(chunk)
    while True:
        newline = buffer.find(b"\n")
        if newline < 0:
            break
        emit(bytes(buffer[:newline]))
        del buffer[:newline + 1]
    if len(buffer) > MAX_LINE:
        emit(bytes(buffer[:MAX_LINE]))
        buffer.clear()

if buffer:
    emit(bytes(buffer))
""";

    internal static (ProcessStartInfo StartInfo, string Description) CreateLaunch(
        string distro,
        string linuxExecutablePath,
        string description,
        string hostname,
        int port,
        bool pureMode,
        OpenCodeSidecarConnectionCredentials credentials,
        string? wslExecutablePath = null,
        OpenCodeManagedWslStateScope? managedWslStateScope = null,
        string? expectedExecutableSha256 = null,
        string? expectedStampSha256 = null,
        int expectedStampSchemaVersion = 1)
    {
        if (!OpenCodeManagedWslWorkspaceInput.IsSupportedManagedUbuntuDistroName(distro))
        {
            throw new ArgumentException("Managed WSL runner distro must be exactly 'Ubuntu' or 'Ubuntu-' followed by ASCII letters, digits, dot, underscore, or hyphen.", nameof(distro));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(linuxExecutablePath);

        if (port <= 0 || port > 65535)
        {
            throw new InvalidOperationException("Managed WSL runner launch requires a concrete non-zero port selected by the parent.");
        }

        if (!linuxExecutablePath.StartsWith("/", StringComparison.Ordinal))
        {
            throw new InvalidOperationException("Managed WSL runner launch requires an absolute Linux sidecar path.");
        }

        expectedExecutableSha256 ??= new string('0', ExpectedSha256Characters);
        if (expectedExecutableSha256.Length != ExpectedSha256Characters
            || expectedExecutableSha256.Any(static character => !Uri.IsHexDigit(character)))
        {
            throw new InvalidOperationException("Managed WSL runner launch requires an exact SHA-256 executable identity.");
        }
        expectedStampSha256 ??= new string('0', ExpectedSha256Characters);
        if (expectedStampSha256.Length != ExpectedSha256Characters
            || expectedStampSha256.Any(static character => !Uri.IsHexDigit(character)))
        {
            throw new InvalidOperationException("Managed WSL runner launch requires an exact SHA-256 provenance stamp identity.");
        }

        if (expectedStampSchemaVersion is not (1 or 2))
        {
            throw new InvalidOperationException("Managed WSL runner launch requires a supported exact stamp schema version.");
        }

        var normalized = OpenCodeSidecarConnectionSecurity.NormalizeBuiltInRequest(
            new OpenCodeSidecarLeaseRequest("/", hostname, port, pureMode, OpenCodeRuntimeAcquisitionKind.ManagedWsl, OpenCodeRuntimeTargetKind.WslDistro, distro));
        var launchId = "oca-" + Guid.NewGuid().ToString("N");
        var expectedFacts = EncodeExpectedFacts(expectedStampSchemaVersion, expectedExecutableSha256, expectedStampSha256);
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
        ApplyManagedWslSidecarStateEnvironment(startInfo, managedWslStateScope);

        startInfo.ArgumentList.Add("--distribution");
        startInfo.ArgumentList.Add(distro);
        startInfo.ArgumentList.Add("--exec");
        startInfo.ArgumentList.Add("/bin/sh");
        startInfo.ArgumentList.Add("-c");
        startInfo.ArgumentList.Add(CreateRunnerScript());
        startInfo.ArgumentList.Add("oca-managed-wsl-runner");
        startInfo.ArgumentList.Add(linuxExecutablePath);
        startInfo.ArgumentList.Add(expectedFacts);
        startInfo.ArgumentList.Add(normalized.Hostname);
        startInfo.ArgumentList.Add(normalized.Port.ToString());
        startInfo.ArgumentList.Add(normalized.PureMode ? "1" : "0");
        startInfo.ArgumentList.Add(launchId);

        return (startInfo, description + " via managed WSL runner/supervisor");
    }

    private static void ApplyManagedWslSidecarStateEnvironment(ProcessStartInfo startInfo, OpenCodeManagedWslStateScope? managedWslStateScope)
    {
        if (managedWslStateScope is null)
        {
            throw new InvalidOperationException("Managed WSL runner launch requires a state label; refusing to fall back to the distro user's default OpenCode config/state.");
        }

        if (string.IsNullOrWhiteSpace(managedWslStateScope.EnvironmentLabel)
            || managedWslStateScope.EnvironmentLabel is "." or ".."
            || managedWslStateScope.EnvironmentLabel.Any(static character => !(char.IsAsciiLetterOrDigit(character) || character is '.' or '_' or '-')))
        {
            throw new InvalidOperationException("Managed WSL runner launch received an invalid state scope identity.");
        }

        startInfo.Environment[StateEnvironmentLabelEnvironmentVariable] = managedWslStateScope.EnvironmentLabel;
        OpenCodeSidecarConnectionSecurity.ExportWslEnvironmentVariable(startInfo, StateEnvironmentLabelEnvironmentVariable);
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
        var scriptIndex = startInfo.ArgumentList.IndexOf("-c");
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
            "expected_facts=$2",
            "hostname=$3",
            "port=$4",
            "pure=$5",
            "launch_id=$6",
            "case \"$sidecar\" in /*) ;; *) fail 'Managed WSL runner requires an absolute sidecar path.' ;; esac",
            "case \"$hostname\" in 127.0.0.1|localhost|::1) ;; *) fail 'Managed WSL runner requires loopback hostname.' ;; esac",
            "case \"$port\" in ''|*[!0-9]*) fail 'Managed WSL runner requires a numeric port.' ;; esac",
            "[ \"$port\" -ge 1 ] && [ \"$port\" -le 65535 ] || fail 'Managed WSL runner requires a concrete non-zero port.'",
            "case \"$pure\" in 0|1) ;; *) fail 'Managed WSL runner pure flag is invalid.' ;; esac",
            "case \"$launch_id\" in oca-[A-Za-z0-9]*) ;; *) fail 'Managed WSL runner launch id is invalid.' ;; esac",
            "case \"$expected_facts\" in ''|*[!A-Za-z0-9_-]*) fail 'Managed WSL runner expected provenance facts are invalid.' ;; esac",
            "[ -x /usr/bin/python3 ] || fail 'Managed WSL runner requires executable /usr/bin/python3.'",
            "umask 077",
            "owned_password=${OPENCODE_PASSWORD:-}",
            "[ -n \"$owned_password\" ] || fail 'Managed WSL runner requires the injected native server password.'",
            "state_environment_label=${" + StateEnvironmentLabelEnvironmentVariable + ":-}",
            "case \"$state_environment_label\" in ''|.|..|*[!A-Za-z0-9._-]*) fail 'Managed WSL runner state environment label is invalid.' ;; esac",
            "command -v realpath >/dev/null 2>&1 || fail 'Managed WSL runner requires realpath to validate native Linux state storage.'",
            "command -v stat >/dev/null 2>&1 || fail 'Managed WSL runner requires stat to validate native Linux state storage.'",
            "clear_unsupported_opencode_environment() { unset OPENCODE_AUTH_CONTENT OPENCODE_AUTO_SHARE OPENCODE_AVALONIA_BUN_PATH OPENCODE_AVALONIA_DISABLE_WORKSPACE_ROUTING OPENCODE_AVALONIA_ENABLE_DEV_SOURCE_LAUNCH OPENCODE_AVALONIA_ENVIRONMENT_ROOT OPENCODE_AVALONIA_MANAGED_WSL_PARENT_GRACE_MS OPENCODE_AVALONIA_MANAGED_WSL_STATE_ENVIRONMENT_LABEL OPENCODE_AVALONIA_MANAGED_WSL_STATE_ENVIRONMENT_ROOT_HASH OPENCODE_AVALONIA_MANAGED_WSL_STATE_LAYOUT_VERSION OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT OPENCODE_AVALONIA_UPSTREAM_ROOT OPENCODE_AVALONIA_WSL_LINUX_SIDECAR_PATH OPENCODE_AVALONIA_WSL_PACKAGE_ASSET_ROOT OPENCODE_CLIENT OPENCODE_CONFIG OPENCODE_CONFIG_CONTENT OPENCODE_FLAGS OPENCODE_CONFIG_DIR OPENCODE_DB OPENCODE_DISABLE_CHANNEL_DB OPENCODE_EXPERIMENTAL OPENCODE_PERMISSION OPENCODE_PLUGIN_META_FILE OPENCODE_PURE OPENCODE_PASSWORD OPENCODE_SERVER_PASSWORD OPENCODE_SERVER_USERNAME OPENCODE_TUI_CONFIG OPENCODE_WORKSPACE_ID " + SidecarEnvironmentRootEnvironmentVariable + "; }",
            "verify_native_state_path() { state_path=$1; state_description=$2; [ -d \"$state_path\" ] || fail \"Managed WSL runner requires $state_description to name an existing native Linux directory.\"; resolved_state_path=$(realpath \"$state_path\" 2>/dev/null) || fail \"Managed WSL runner could not resolve $state_description.\"; [ -n \"$resolved_state_path\" ] || fail \"Managed WSL runner could not resolve $state_description.\"; case \"$resolved_state_path\" in /mnt|/mnt/*) fail \"Managed WSL runner refuses to place mutable state under /mnt or DrvFs. Path: $state_description.\" ;; esac; state_path_fs=$(stat -f -c %T \"$resolved_state_path\" 2>/dev/null) || fail \"Managed WSL runner could not inspect $state_description filesystem.\"; [ -n \"$state_path_fs\" ] || fail \"Managed WSL runner could not inspect $state_description filesystem.\"; case \"$state_path_fs\" in drvfs|9p) fail \"Managed WSL runner refuses to place mutable state on DrvFs/9p filesystems. Path: $state_description.\" ;; esac; }",
            "verify_existing_state_ancestors() { target_path=$1; current_path=$target_path; while [ ! -e \"$current_path\" ]; do parent_path=${current_path%/*}; [ -n \"$parent_path\" ] && [ \"$parent_path\" != \"$current_path\" ] || fail 'Managed WSL runner could not find an existing native state root ancestor.'; current_path=$parent_path; done; verify_native_state_path \"$current_path\" 'native state root ancestor'; }",
            "native_home=${HOME:-}",
            "[ -n \"$native_home\" ] || fail 'Managed WSL runner requires HOME to resolve native Linux state storage.'",
            "case \"$native_home\" in /*) ;; *) fail 'Managed WSL runner requires HOME to be an absolute native Linux path.' ;; esac",
            "case \"$native_home\" in /mnt|/mnt/*) fail 'Managed WSL runner refuses to place mutable state under /mnt or DrvFs.' ;; esac",
            "verify_native_state_path \"$native_home\" 'HOME'",
            "sidecar_environment_root=$native_home/.local/state/opencodeavalonia/$state_environment_label/sidecar-state",
            "case \"$sidecar_environment_root\" in /mnt|/mnt/*) fail 'Managed WSL runner refuses to place mutable state under /mnt or DrvFs.' ;; esac",
            "verify_existing_state_ancestors \"$sidecar_environment_root\"",
            "sidecar_config_root=$sidecar_environment_root/config",
            "sidecar_data_root=$sidecar_environment_root/data",
            "sidecar_cache_root=$sidecar_environment_root/cache",
            "sidecar_state_root=$sidecar_environment_root/state",
            "sidecar_locks_root=$sidecar_environment_root/locks",
            "mkdir -p \"$sidecar_config_root\" \"$sidecar_data_root\" \"$sidecar_cache_root\" \"$sidecar_state_root\" \"$sidecar_locks_root\"",
            "verify_native_state_path \"$sidecar_environment_root\" 'managed WSL state root'",
            "verify_native_state_path \"$sidecar_config_root\" 'managed WSL config root'",
            "verify_native_state_path \"$sidecar_data_root\" 'managed WSL data root'",
            "verify_native_state_path \"$sidecar_cache_root\" 'managed WSL cache root'",
            "verify_native_state_path \"$sidecar_state_root\" 'managed WSL state child root'",
            "verify_native_state_path \"$sidecar_locks_root\" 'managed WSL locks root'",
            "chmod 700 \"$sidecar_environment_root\" \"$sidecar_config_root\" \"$sidecar_data_root\" \"$sidecar_cache_root\" \"$sidecar_state_root\" \"$sidecar_locks_root\" 2>/dev/null || true",
            "unset " + StateEnvironmentLabelEnvironmentVariable,
            "clear_unsupported_opencode_environment",
            "export OPENCODE_PASSWORD=\"$owned_password\"",
            "unset owned_password",
            "[ \"$pure\" = \"0\" ] || export OPENCODE_PURE=1",
            "cd \"$native_home\" || fail 'Managed WSL runner could not change to native HOME.'",
            "export OPENCODE_AVALONIA_ENVIRONMENT_ROOT=\"$sidecar_environment_root\"",
            "runtime_root=${XDG_RUNTIME_DIR:-${TMPDIR:-/tmp}}/opencodeavalonia/managed-wsl-runner",
            "mkdir -p \"$runtime_root\"",
            "exec 3<&0",
            "metadata=$runtime_root/$launch_id.metadata",
            "stdout_pipe=$runtime_root/$launch_id.stdout.pipe",
            "stderr_pipe=$runtime_root/$launch_id.stderr.pipe",
            "rm -f -- \"$stdout_pipe\" \"$stderr_pipe\"",
            "mkfifo \"$stdout_pipe\" \"$stderr_pipe\"",
            ": > \"$metadata\"",
            "verifier=" + ShellQuote(VerifiedExecPython),
            "output_relay=" + ShellQuote(BoundedOutputRelayPython),
            "read_process_start() { stat_path=$1; stat_line=$(cat -- \"$stat_path\" 2>/dev/null || true); [ -n \"$stat_line\" ] || return 1; stat_fields=${stat_line##*) }; set -- $stat_fields; [ \"$#\" -ge 20 ] || return 1; shift 19; printf '%s\\n' \"$1\"; }",
            "group_has_live_members() { [ -n \"${sidecar_pgid:-}\" ] || return 1; awk -v pgid=\"$sidecar_pgid\" 'BEGIN { found=0 } { rest=$0; sub(/^[0-9]+ \\(.*\\) /, \"\", rest); split(rest, f, \" \" ); if (f[1] != \"Z\" && f[3] == pgid && f[4] == pgid) found=1 } END { exit found ? 0 : 1 }' /proc/[0-9]*/stat 2>/dev/null; }",
            "sidecar_is_verified_image() { target_pid=$1; target_exe=$(readlink \"/proc/$target_pid/exe\" 2>/dev/null || true); case \"$target_exe\" in /memfd:opencodeavalonia-sidecar*|memfd:opencodeavalonia-sidecar*) return 0 ;; esac; target_cmdline=$(tr '\\0' '\\n' < \"/proc/$target_pid/cmdline\" 2>/dev/null || true); printf '%s\\n' \"$target_cmdline\" | grep -E '^/proc/self/fd/[0-9]+$' >/dev/null 2>&1; }",
            "classify_target_group() { cleanup_status=no-live-target; cleanup_evidence=no-sidecar-launched; [ -n \"${sidecar_pid:-}\" ] || return 2; [ -n \"${sidecar_pgid:-}\" ] || { cleanup_status=uncertain; cleanup_evidence=missing-sidecar-pgid; return 1; }; [ \"$sidecar_pgid\" = \"$sidecar_pid\" ] || { cleanup_status=uncertain; cleanup_evidence=sidecar-pgid-mismatch; return 1; }; if ! kill -0 \"$sidecar_pid\" 2>/dev/null; then if group_has_live_members; then cleanup_status=live-owned-target; cleanup_evidence=leader-exited-owned-session-members; return 0; fi; cleanup_status=no-live-target; cleanup_evidence=target-group-not-running; return 2; fi; current_start=$(read_process_start \"/proc/$sidecar_pid/stat\" || true); [ -n \"$current_start\" ] || { cleanup_status=uncertain; cleanup_evidence=target-process-metadata-unavailable; return 1; }; [ -n \"${sidecar_start:-}\" ] || { cleanup_status=uncertain; cleanup_evidence=missing-sidecar-start; return 1; }; [ \"$current_start\" = \"$sidecar_start\" ] || { cleanup_status=uncertain; cleanup_evidence=target-start-mismatch; return 1; }; sidecar_is_verified_image \"$sidecar_pid\" || { cleanup_status=uncertain; cleanup_evidence=target-executable-is-not-sealed-image; return 1; }; cleanup_status=live-owned-target; cleanup_evidence=pid-start-pgid-sealed-image-verified; return 0; }",
            "wait_for_group_exit() { i=0; while group_has_live_members && [ $i -lt " + RunnerTerminatePollCount + " ]; do i=$((i + 1)); sleep 0.1; done; ! group_has_live_members; }",
            "stop_owned_group() { classify_target_group; stop_evidence=$cleanup_evidence; case \"$cleanup_status\" in no-live-target) return 0 ;; uncertain) return 1 ;; esac; kill -TERM -\"$sidecar_pgid\" 2>/dev/null || true; if wait_for_group_exit; then cleanup_status=cleanup-success; cleanup_evidence=term-stopped-owned-group; return 0; fi; kill -KILL -\"$sidecar_pgid\" 2>/dev/null || true; if wait_for_group_exit; then cleanup_status=cleanup-success; cleanup_evidence=kill-stopped-owned-group; return 0; fi; cleanup_status=uncertain; cleanup_evidence=owned-group-survived-kill-after-$stop_evidence; return 1; }",
            "mark_cleanup_uncertain() { { printf 'cleanup_status=%s\\n' \"$cleanup_status\"; printf 'cleanup_evidence=%s\\n' \"$cleanup_evidence\"; } >> \"$metadata\" 2>/dev/null || true; }",
            "stop_log_readers() { [ -n \"${stdout_reader:-}\" ] && kill \"$stdout_reader\" 2>/dev/null || true; [ -n \"${stderr_reader:-}\" ] && kill \"$stderr_reader\" 2>/dev/null || true; [ -n \"${stdout_reader:-}\" ] && wait \"$stdout_reader\" 2>/dev/null || true; [ -n \"${stderr_reader:-}\" ] && wait \"$stderr_reader\" 2>/dev/null || true; }",
            "cleanup_resources() { cleanup_succeeded=0; if stop_owned_group; then cleanup_succeeded=1; else mark_cleanup_uncertain; fi; stop_log_readers; rm -f -- \"$stdout_pipe\" \"$stderr_pipe\"; [ \"$cleanup_succeeded\" = \"1\" ] && rm -f -- \"$metadata\"; }",
            "cleanup() { status=$?; set +e; trap - EXIT INT TERM HUP; cleanup_resources; [ -n \"${liveness_reader:-}\" ] && kill \"$liveness_reader\" 2>/dev/null || true; [ -n \"${liveness_reader:-}\" ] && wait \"$liveness_reader\" 2>/dev/null || true; exit $status; }",
            "trap cleanup EXIT INT TERM HUP",
            "/usr/bin/python3 -I -S -c \"$output_relay\" \"$port\" '" + ReadyMarker + "' '" + ChildOutputPrefix + "' < \"$stdout_pipe\" & stdout_reader=$!",
            "/usr/bin/python3 -I -S -c \"$output_relay\" \"$port\" '" + ReadyMarker + "' '" + ChildOutputPrefix + "' < \"$stderr_pipe\" & stderr_reader=$!",
            "setsid -- /usr/bin/python3 -I -S -c \"$verifier\" \"$expected_facts\" \"$sidecar\" serve --hostname \"$hostname\" --port \"$port\" --print-logs 3<&- </dev/null >\"$stdout_pipe\" 2>\"$stderr_pipe\" &",
            "sidecar_pid=$!",
            "sidecar_pgid=$sidecar_pid",
            "sidecar_start=$(read_process_start \"/proc/$sidecar_pid/stat\" || true)",
            "sidecar_exe=$(readlink -f \"/proc/$sidecar_pid/exe\" 2>/dev/null || true)",
            "[ -n \"$sidecar_start\" ] || fail 'Managed WSL runner could not read sidecar process metadata.'",
            "[ -n \"$sidecar_exe\" ] || fail 'Managed WSL runner could not read sidecar executable metadata.'",
            "image_wait=0; while ! sidecar_is_verified_image \"$sidecar_pid\" && kill -0 \"$sidecar_pid\" 2>/dev/null && [ \"$image_wait\" -lt 200 ]; do image_wait=$((image_wait + 1)); sleep 0.01; done",
            "sidecar_is_verified_image \"$sidecar_pid\" || fail 'Managed WSL runner sidecar executable is not the sealed verified image.'",
            "{ printf 'launch_id=%s\\n' \"$launch_id\"; printf 'sidecar_source_path=%s\\n' \"$sidecar\"; printf 'sidecar_executable_identity=%s\\n' \"$sidecar_exe\"; printf 'sidecar_expected_facts=%s\\n' \"$expected_facts\"; printf 'sidecar_pid=%s\\n' \"$sidecar_pid\"; printf 'sidecar_pgid=%s\\n' \"$sidecar_pgid\"; printf 'sidecar_start=%s\\n' \"$sidecar_start\"; printf 'hostname=%s\\n' \"$hostname\"; printf 'port=%s\\n' \"$port\"; printf 'pure=%s\\n' \"$pure\"; } > \"$metadata\"",
            "( set +e; while IFS= read -r _; do :; done; kill -TERM $$ 2>/dev/null || true ) <&3 & liveness_reader=$!",
            "wait \"$sidecar_pid\"",
        };

        return string.Join("\n", lines) + "\n";
    }

    internal static string EncodeExpectedFacts(
        int schemaVersion,
        string executableSha256,
        string? stampSha256 = null,
        string executableName = "opencode")
    {
        stampSha256 ??= new string('0', ExpectedSha256Characters);
        var json = JsonSerializer.SerializeToUtf8Bytes(new
        {
            schemaVersion,
            devVersion = OpenCodeRuntimeSidecarResolver.ExpectedCustomDevVersion,
            runtimeIdentifier = "linux-x64",
            parentGitlink = OpenCodeRuntimeSidecarResolver.ExpectedForkSourceCommit,
            upstreamCommit = OpenCodeRuntimeSidecarResolver.ExpectedForkSourceCommit,
            executableName,
            executableSha256 = executableSha256.ToUpperInvariant(),
            stampSha256 = stampSha256.ToUpperInvariant(),
        });
        return Convert.ToBase64String(json).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }

    internal static string ShellQuote(string value)
    {
        return "'" + value.Replace("'", "'\\''", StringComparison.Ordinal) + "'";
    }
}
