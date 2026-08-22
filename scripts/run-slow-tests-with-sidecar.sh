#!/usr/bin/env bash
set -euo pipefail

configuration="Debug"
test_filter="Speed=Slow"
runtime_identifier=""
dry_run=false
internal_preflight=false
extra_dotnet_test_args=()

usage() {
  cat <<'USAGE'
Usage: bash scripts/run-slow-tests-with-sidecar.sh [options] [-- <extra dotnet test args>]

Builds DebugHost without launching it so the current portable artifact-RID app-local
custom sidecar is provisioned, verifies the expected runtimes/<rid>/native/opencode
artifact, then runs the requested slow-suite test filter with
OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT pointing at that verified app-local native
directory.

Options:
  --configuration <config>        Build/test configuration. Default: Debug.
  --filter <expression>           dotnet test filter. Default: Speed=Slow.
  --runtime-identifier <rid>      Override current RID detection before artifact-RID
                                  normalization. Distro-specific Linux .NET RIDs such
                                  as ubuntu.24.04-x64 map to linux-x64/linux-arm64.
                                  Normal WSL/Linux agents should omit this.
  --dry-run                       Resolve and print the artifact RID, paths, and Bun
                                  preflight without building DebugHost or running tests.
  -h, --help                      Show this help.

Any arguments after -- are appended to the dotnet test command.

Provisioning is strictly offline: upstream/opencode and every Bun dependency must
already exist locally. The helper never initializes/fetches a submodule or downloads
dependencies. It ensures Bun is reachable by first honoring bun on
PATH, then probing common non-interactive WSL/user install locations:
BUN_INSTALL/bin/bun, HOME/.bun/bin/bun, HOME/.local/share/bun/bin/bun,
/usr/local/bin/bun, and /opt/bun/bin/bun. When a fallback executable is found,
its directory is prepended to PATH for SidecarEnsure and the dotnet build.
USAGE
}

while [ "$#" -gt 0 ]; do
  case "$1" in
    --configuration)
      configuration="${2:?--configuration requires a value}"
      shift 2
      ;;
    --filter)
      test_filter="${2:?--filter requires a value}"
      shift 2
      ;;
    --runtime-identifier)
      runtime_identifier="${2:?--runtime-identifier requires a value}"
      shift 2
      ;;
    --dry-run)
      dry_run=true
      shift
      ;;
    --internal-preflight)
      internal_preflight=true
      runtime_identifier="${2-}"
      shift 2
      ;;
    --)
      shift
      extra_dotnet_test_args=("$@")
      break
      ;;
    -h|--help)
      usage
      exit 0
      ;;
    *)
      printf 'Unknown option: %s\n' "$1" >&2
      usage >&2
      exit 2
      ;;
  esac
done

script_dir="${BASH_SOURCE[0]%/*}"
if [ "$script_dir" = "${BASH_SOURCE[0]}" ]; then
  script_dir="."
fi
script_dir="$(cd -- "$script_dir" && pwd)"
repo_root="$(cd -- "$script_dir/.." && pwd)"
# shellcheck source=scripts/test-watchdog.sh
source "$script_dir/test-watchdog.sh"
debughost_project="$repo_root/samples/OpenCodeAvalonia.DebugHost/OpenCodeAvalonia.DebugHost.csproj"
solution="$repo_root/OpenCodeAvalonia.sln"

resolve_dotnet_info_rid() {
  local rid
  rid="$(dotnet --info | awk -F: '/^[[:space:]]*RID:/{ gsub(/^[[:space:]]+|[[:space:]]+$/, "", $2); print $2; exit }')"
  printf '%s\n' "$rid"
}

resolve_uname_artifact_rid() {
  local os architecture
  os="$(uname -s | tr '[:upper:]' '[:lower:]')"
  architecture="$(uname -m | tr '[:upper:]' '[:lower:]')"
  case "$os:$architecture" in
    linux:x86_64|linux:amd64)
      printf 'linux-x64\n'
      ;;
    linux:aarch64|linux:arm64)
      printf 'linux-arm64\n'
      ;;
    darwin:x86_64|darwin:amd64)
      printf 'osx-x64\n'
      ;;
    darwin:aarch64|darwin:arm64)
      printf 'osx-arm64\n'
      ;;
    *)
      printf 'Unable to resolve current sidecar artifact RID from uname (%s/%s).\n' "$os" "$architecture" >&2
      return 1
      ;;
  esac
}

normalize_artifact_rid() {
  local rid os architecture
  rid="$1"
  case "$rid" in
    win-x64|win-arm64|linux-x64|linux-arm64|osx-x64|osx-arm64)
      printf '%s\n' "$rid"
      return 0
      ;;
  esac

  os="$(uname -s | tr '[:upper:]' '[:lower:]')"
  architecture="$(uname -m | tr '[:upper:]' '[:lower:]')"
  if [ "$os" = "linux" ]; then
    case "$rid:$architecture" in
      *-x64:x86_64|*-x64:amd64)
        printf 'linux-x64\n'
        return 0
        ;;
      *-arm64:aarch64|*-arm64:arm64)
        printf 'linux-arm64\n'
        return 0
        ;;
    esac
  fi

  printf 'Unsupported current-RID sidecar artifact: %s. Supported portable artifact RIDs: win-x64, win-arm64, linux-x64, linux-arm64, osx-x64, osx-arm64.\n' "$rid" >&2
  return 1
}

resolve_current_artifact_rid() {
  local dotnet_rid artifact_rid
  dotnet_rid="$(resolve_dotnet_info_rid || true)"
  if [ -n "$dotnet_rid" ]; then
    artifact_rid="$(normalize_artifact_rid "$dotnet_rid")"
    if [ "$artifact_rid" != "$dotnet_rid" ]; then
      printf 'Normalized .NET RID %s to sidecar artifact RID %s.\n' "$dotnet_rid" "$artifact_rid" >&2
    fi

    printf '%s\n' "$artifact_rid"
    return 0
  fi

  resolve_uname_artifact_rid
}

executable_name_for_rid() {
  case "$1" in
    win-x64|win-arm64)
      printf 'opencode.exe\n'
      ;;
    linux-x64|linux-arm64|osx-x64|osx-arm64)
      printf 'opencode\n'
      ;;
    *)
      printf 'Unsupported current-RID sidecar artifact: %s\n' "$1" >&2
      return 1
      ;;
  esac
}

resolve_bun_executable() {
  local bun_on_path candidate
  if bun_on_path="$(command -v bun 2>/dev/null)"; then
    printf '%s\n' "$bun_on_path"
    return 0
  fi

  local candidates=()
  if [ -n "${BUN_INSTALL:-}" ]; then
    candidates+=("${BUN_INSTALL%/}/bin/bun")
  fi

  if [ -n "${HOME:-}" ]; then
    candidates+=("$HOME/.bun/bin/bun")
    candidates+=("$HOME/.local/share/bun/bin/bun")
  fi

  candidates+=("/usr/local/bin/bun")
  candidates+=("/opt/bun/bin/bun")

  for candidate in "${candidates[@]}"; do
    if [ -x "$candidate" ]; then
      printf '%s\n' "$candidate"
      return 0
    fi
  done

  return 1
}

ensure_bun_on_path() {
  local resolved_bun_executable bun_dir
  if ! resolved_bun_executable="$(resolve_bun_executable)"; then
    return 1
  fi

  bun_dir="$(cd -- "$(dirname -- "$resolved_bun_executable")" && pwd)"
  case ":$PATH:" in
    *":$bun_dir:"*)
      ;;
    *)
      export PATH="$bun_dir:$PATH"
      ;;
  esac

  bun_executable="$resolved_bun_executable"
}

if [ "$internal_preflight" = true ]; then
  if [ -z "$runtime_identifier" ]; then
    runtime_identifier="$(resolve_current_artifact_rid)"
  else
    runtime_identifier="$(normalize_artifact_rid "$runtime_identifier")"
  fi
  bun_executable="$(resolve_bun_executable || true)"
  printf 'OCA_SLOW_PREFLIGHT_RID=%s\n' "$runtime_identifier"
  printf 'OCA_SLOW_PREFLIGHT_BUN=%s\n' "$bun_executable"
  exit 0
fi

requested_runtime_identifier="$runtime_identifier"
preflight_output=""
if preflight_output="$(run_test_watchdog "slow-preflight" "30s" bash "$script_dir/run-slow-tests-with-sidecar.sh" --internal-preflight "$requested_runtime_identifier")"; then
  :
else
  preflight_status=$?
  printf '%s\n' "$preflight_output"
  exit "$preflight_status"
fi

runtime_identifier=""
bun_executable=""
while IFS= read -r preflight_line; do
  case "$preflight_line" in
    OCA_SLOW_PREFLIGHT_RID=*)
      runtime_identifier="${preflight_line#OCA_SLOW_PREFLIGHT_RID=}"
      ;;
    OCA_SLOW_PREFLIGHT_BUN=*)
      bun_executable="${preflight_line#OCA_SLOW_PREFLIGHT_BUN=}"
      ;;
    *)
      printf '%s\n' "$preflight_line"
      ;;
  esac
done <<< "$preflight_output"

if [ -z "$runtime_identifier" ]; then
  printf 'The bounded slow preflight did not return a current sidecar artifact RID.\n' >&2
  exit 2
fi

if [ -n "$requested_runtime_identifier" ] && [ "$runtime_identifier" != "$requested_runtime_identifier" ]; then
  printf 'Normalized requested RID %s to sidecar artifact RID %s.\n' "$requested_runtime_identifier" "$runtime_identifier" >&2
fi

executable_name="$(executable_name_for_rid "$runtime_identifier")"
asset_root="$repo_root/samples/OpenCodeAvalonia.DebugHost/bin/$configuration/net10.0/runtimes/$runtime_identifier/native"
sidecar_executable="$asset_root/$executable_name"
bun_path_status="not found; provisioning would fail before sidecar build"
if [ -n "$bun_executable" ]; then
  bun_dir="$(cd -- "${bun_executable%/*}" && pwd)"
  case ":$PATH:" in
    *":$bun_dir:"*) ;;
    *) export PATH="$bun_dir:$PATH" ;;
  esac
  bun_path_status="$bun_executable"
fi

if [ "$dry_run" = true ]; then
  printf 'Resolved sidecar artifact RID=%s\n' "$runtime_identifier"
  printf 'Planned OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT=%s\n' "$asset_root"
  printf 'Planned sidecar executable=%s\n' "$sidecar_executable"
  printf 'Resolved Bun executable=%s\n' "$bun_path_status"
  effective_bun_on_path="$(command -v bun 2>/dev/null || true)"
  printf 'Effective provisioning PATH bun=%s\n' "${effective_bun_on_path:-not found}"
  exit 0
fi

if [ -z "$bun_executable" ]; then
  printf 'Required tool bun was not found on PATH or common WSL/user install locations. Install Bun or set PATH/BUN_INSTALL so SidecarEnsure can build the repo-recorded OpenCode dev sidecar. Checked: BUN_INSTALL/bin/bun, HOME/.bun/bin/bun, HOME/.local/share/bun/bin/bun, /usr/local/bin/bun, /opt/bun/bin/bun.\n' >&2
  exit 2
fi

printf 'Using Bun executable: %s\n' "$bun_executable"

printf 'Provisioning current portable artifact-RID DebugHost sidecar artifact for %s...\n' "$runtime_identifier"
run_test_watchdog "slow-sidecar-provision" "300s" \
  dotnet build "$debughost_project" \
    --configuration "$configuration" \
    -p:OpenCodeAvaloniaEnsureDevSidecar=true \
    -p:OpenCodeAvaloniaPackageManagedWslSidecar=false

if [ ! -d "$asset_root" ]; then
  printf 'DebugHost sidecar asset root was not created: %s\n' "$asset_root" >&2
  exit 2
fi

if [ ! -f "$sidecar_executable" ]; then
  printf 'DebugHost sidecar executable was not created: %s\n' "$sidecar_executable" >&2
  exit 2
fi

if [[ "$runtime_identifier" != win-* ]] && [ ! -x "$sidecar_executable" ]; then
  printf 'DebugHost sidecar executable is not executable: %s\n' "$sidecar_executable" >&2
  exit 2
fi

printf 'Verified OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT=%s\n' "$asset_root"
printf 'Running slow-suite filter: %s\n' "$test_filter"

run_test_watchdog "slow-test-suite" "360s" \
  env \
    OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT="$asset_root" \
    OPENCODE_AVALONIA_ENABLE_DEV_SOURCE_LAUNCH=0 \
  dotnet test "$solution" \
    --configuration "$configuration" \
    --filter "$test_filter" \
    -m:1 \
    --blame-hang-timeout 90s \
    --blame-hang-dump-type none \
    -p:OpenCodeAvaloniaEnsureDevSidecar=false \
    -p:OpenCodeAvaloniaPackageManagedWslSidecar=false \
    -- \
    "${extra_dotnet_test_args[@]}"
