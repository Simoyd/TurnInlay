#!/usr/bin/env bash
set -euo pipefail

if [ "$#" -eq 0 ]; then
  printf 'Usage: bash scripts/agent-local-exec.sh <command> [args...]\n' >&2
  exit 2
fi

case "${1##*/}" in
  curl|wget|ssh|scp|sftp|gh|nc|ncat|socat)
    printf 'Agent local execution rejected a network-capable command.\n' >&2
    exit 64
    ;;
esac

if [ "${1##*/}" = "git" ]; then
  for argument in "$@"; do
    case "$argument" in
      fetch|push|pull|clone|ls-remote)
        printf 'Agent local execution rejected a remote-capable Git operation.\n' >&2
        exit 64
        ;;
    esac
  done
fi

unshare_path="$(command -v unshare 2>/dev/null || true)"
ip_path="$(command -v ip 2>/dev/null || true)"
if [ -z "$unshare_path" ] || [ -z "$ip_path" ]; then
  printf 'Agent local execution is blocked: the existing no-egress namespace capability is unavailable.\n' >&2
  exit 69
fi

export GIT_ALLOW_PROTOCOL=""
export GIT_TERMINAL_PROMPT=0
export GIT_ASKPASS=/bin/false
export PIP_NO_INDEX=1
export npm_config_offline=true
export YARN_ENABLE_NETWORK=0

exec "$unshare_path" --user --map-current-user --keep-caps --net -- \
  bash -c 'set -euo pipefail; "$1" link set lo up; shift; exec "$@"' \
  bash "$ip_path" "$@"
