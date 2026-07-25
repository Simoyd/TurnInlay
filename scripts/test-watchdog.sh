#!/usr/bin/env bash

run_test_watchdog() {
  if [ "$#" -lt 3 ]; then
    printf 'run_test_watchdog requires <stage> <duration> <command...>.\n' >&2
    return 2
  fi

  local stage="$1"
  local duration="$2"
  shift 2
  if ! command -v timeout >/dev/null 2>&1; then
    printf '[test-watchdog] stage=%s status=blocked reason=missing-gnu-timeout\n' "$stage" >&2
    return 2
  fi

  printf '[test-watchdog] stage=%s status=started deadline=%s\n' "$stage" "$duration"
  if timeout --signal=TERM --kill-after=15s "$duration" "$@"; then
    printf '[test-watchdog] stage=%s status=passed deadline=%s\n' "$stage" "$duration"
    return 0
  else
    local status=$?
    case "$status" in
      124|137)
        printf '[test-watchdog] stage=%s status=timed-out deadline=%s exit=%s cleanup=term-then-kill-process-group\n' "$stage" "$duration" "$status" >&2
        ;;
      *)
        printf '[test-watchdog] stage=%s status=failed deadline=%s exit=%s\n' "$stage" "$duration" "$status" >&2
        ;;
    esac
    return "$status"
  fi
}
