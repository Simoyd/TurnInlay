#!/usr/bin/env bash
set -euo pipefail

script_dir="$(cd -- "${BASH_SOURCE[0]%/*}" && pwd)"
repo_root="$(cd -- "$script_dir/.." && pwd)"
test_root="$(mktemp -d)"
config="ScriptRouteTest-$$"
asset_root="$repo_root/samples/TurnInlay.DebugHost/bin/$config/net10.0/runtimes/linux-x64/native"
cleanup() {
  rm -rf -- "$test_root" "$repo_root/samples/TurnInlay.DebugHost/bin/$config"
}
trap cleanup EXIT

fake_bin="$test_root/bin"
real_timeout="$(command -v timeout)"
export TURNINLAY_REAL_TIMEOUT="$real_timeout"
export TURNINLAY_WATCHDOG_LOG="$test_root/watchdog-args.bin"
mkdir -p -- "$fake_bin"
cat > "$fake_bin/timeout" <<'FAKE'
#!/usr/bin/env bash
set -euo pipefail
printf '%s\0' "$@" >> "$TURNINLAY_WATCHDOG_LOG"
exec "$TURNINLAY_REAL_TIMEOUT" "$@"
FAKE
cat > "$fake_bin/dotnet" <<'FAKE'
#!/usr/bin/env bash
set -euo pipefail
if [ "${1-}" = "--info" ]; then
  if [ "${TURNINLAY_FAKE_DOTNET_INFO_HANG:-0}" = "1" ]; then
    trap '' TERM
    sleep 60
  fi
  printf ' .NET SDK:\n  RID: ubuntu.24.04-x64\n'
  exit 0
fi
if [ -n "${TURNINLAY_FAKE_LOG:-}" ]; then
  printf '%s\0' "$@" >> "$TURNINLAY_FAKE_LOG"
fi
if [ "${1-}" = "build" ] && [ -n "${TURNINLAY_FAKE_ASSET_ROOT:-}" ]; then
  mkdir -p -- "$TURNINLAY_FAKE_ASSET_ROOT"
  printf 'fake sidecar\n' > "$TURNINLAY_FAKE_ASSET_ROOT/opencode"
  chmod +x "$TURNINLAY_FAKE_ASSET_ROOT/opencode"
fi
exit "${TURNINLAY_FAKE_EXIT:-0}"
FAKE
cat > "$fake_bin/bun" <<'FAKE'
#!/usr/bin/env bash
exit 0
FAKE
chmod +x "$fake_bin/dotnet" "$fake_bin/bun" "$fake_bin/timeout"

export PATH="$fake_bin:/usr/bin:/bin"
export TURNINLAY_FAKE_LOG="$test_root/args.bin"
export TURNINLAY_FAKE_ASSET_ROOT="$asset_root"

read_args() {
  mapfile -d '' captured_args < "$TURNINLAY_FAKE_LOG"
}
contains_arg() {
  local expected="$1" argument
  for argument in "${captured_args[@]}"; do
    [ "$argument" = "$expected" ] && return 0
  done
  return 1
}
arg_index() {
  local expected="$1" index
  for index in "${!captured_args[@]}"; do
    if [ "${captured_args[$index]}" = "$expected" ]; then
      printf '%s\n' "$index"
      return 0
    fi
  done
  return 1
}

: > "$TURNINLAY_FAKE_LOG"
bash "$repo_root/scripts/run-fast-tests.sh" >/dev/null
read_args
contains_arg "Speed!=Slow"

: > "$TURNINLAY_FAKE_LOG"
bash "$repo_root/scripts/run-fast-tests.sh" --filter "Risk=Focused & Name~quoted value" >/dev/null
read_args
contains_arg "Risk=Focused & Name~quoted value"
if contains_arg "Speed!=Slow"; then
  printf 'Pre-boundary fast filter did not override the default.\n' >&2
  exit 1
fi

: > "$TURNINLAY_FAKE_LOG"
bash "$repo_root/scripts/run-fast-tests.sh" -- --filter=RunSettingsToken "quoted runsettings value" >/dev/null
read_args
contains_arg "Speed!=Slow"
contains_arg "--filter=RunSettingsToken"
contains_arg "quoted runsettings value"
[ "$(arg_index 'Speed!=Slow')" -lt "$(arg_index --)" ]
[ "$(arg_index --filter=RunSettingsToken)" -gt "$(arg_index --)" ]

: > "$TURNINLAY_FAKE_LOG"
set +e
TURNINLAY_FAKE_EXIT=23 bash "$repo_root/scripts/run-fast-tests.sh" >/dev/null 2>&1
status=$?
set -e
[ "$status" -eq 23 ]

: > "$TURNINLAY_FAKE_LOG"
: > "$TURNINLAY_WATCHDOG_LOG"
bash "$repo_root/scripts/run-slow-tests-with-sidecar.sh" --configuration "$config" >/dev/null
read_args
contains_arg "Speed=Slow"
contains_arg "-m:1"
[ "$(arg_index '-m:1')" -lt "$(arg_index test)" ]
contains_arg "console;verbosity=detailed"
[ "${captured_args[$(($(arg_index --logger) + 1))]}" = "console;verbosity=detailed" ]
[ "$(arg_index --logger)" -lt "$(arg_index --)" ]
[ "${captured_args[$(($(arg_index --blame-hang-timeout) + 1))]}" = "90s" ]
[ "${captured_args[$(($(arg_index --blame-hang-dump-type) + 1))]}" = "none" ]
[ "$(arg_index --blame-hang-timeout)" -lt "$(arg_index --)" ]
[ "$(arg_index --blame-hang-dump-type)" -lt "$(arg_index --)" ]
mapfile -d '' watchdog_args < "$TURNINLAY_WATCHDOG_LOG"
deadlines=()
for index in "${!watchdog_args[@]}"; do
  if [ "${watchdog_args[$index]}" = "--signal=TERM" ]; then
    [ "${watchdog_args[$((index + 1))]}" = "--kill-after=15s" ]
    deadlines+=("${watchdog_args[$((index + 2))]}")
  fi
done
[ "${deadlines[*]}" = "30s 300s 360s" ]

: > "$TURNINLAY_FAKE_LOG"
bash "$repo_root/scripts/run-slow-tests-with-sidecar.sh" --configuration "$config" --filter "Risk=RuntimeSidecar" -- --blame-hang-dump-type=full "quoted runsettings value" >/dev/null
read_args
contains_arg "Risk=RuntimeSidecar"
contains_arg "--blame-hang-dump-type"
contains_arg "none"
contains_arg "--blame-hang-dump-type=full"
contains_arg "quoted runsettings value"
[ "$(arg_index --blame-hang-dump-type)" -lt "$(arg_index --)" ]
[ "$(arg_index --blame-hang-dump-type=full)" -gt "$(arg_index --)" ]
[ "$(arg_index --logger)" -lt "$(arg_index --)" ]

set +e
preflight_output="$(TURNINLAY_FAKE_DOTNET_INFO_HANG=1 bash "$repo_root/scripts/run-slow-tests-with-sidecar.sh" --dry-run 2>&1)"
status=$?
set -e
if [ "$status" -ne 124 ] && [ "$status" -ne 137 ]; then
  printf 'Resistant slow preflight returned %s instead of timeout status.\n%s\n' "$status" "$preflight_output" >&2
  exit 1
fi
case "$preflight_output" in
  *"stage=slow-preflight status=timed-out"*) ;;
  *) printf 'Slow preflight timeout did not identify its stage.\n%s\n' "$preflight_output" >&2; exit 1 ;;
esac

printf 'Test route script argument, status, artifact, and preflight watchdog checks passed.\n'
