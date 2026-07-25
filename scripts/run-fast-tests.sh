#!/usr/bin/env bash
set -euo pipefail

script_dir="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)"
repo_root="$(cd -- "$script_dir/.." && pwd)"
# shellcheck source=scripts/test-watchdog.sh
source "$script_dir/test-watchdog.sh"

test_args=("$@")
has_filter=false
for argument in "${test_args[@]}"; do
  if [ "$argument" = "--" ]; then
    break
  fi
  if [ "$argument" = "--filter" ] || [[ "$argument" == --filter=* ]]; then
    has_filter=true
    break
  fi
done
if [ "$has_filter" = false ]; then
  test_args=(--filter "Speed!=Slow" "${test_args[@]}")
fi

for argument in "${test_args[@]}"; do
  if [ "$argument" = "--" ]; then
    break
  fi
  if [ "$argument" = "--blame-hang-dump-type" ] || [[ "$argument" == --blame-hang-dump-type=* ]]; then
    printf 'scripts/run-fast-tests.sh owns --blame-hang-dump-type=none; caller overrides are not supported.
' >&2
    exit 2
  fi
done

printf 'Running canonical fast selection with bounded host supervision.\n'
run_test_watchdog "fast-suite" "480s" \
  dotnet test "$repo_root/OpenCodeAvalonia.sln" \
    -m:1 \
    --blame-hang-timeout 90s \
    --blame-hang-dump-type none \
    "${test_args[@]}"
