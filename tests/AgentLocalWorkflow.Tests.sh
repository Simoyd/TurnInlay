#!/usr/bin/env bash
set -euo pipefail

repo_root="$(cd -- "${BASH_SOURCE[0]%/*}/.." && pwd)"
test_root="$(mktemp -d)"
trap 'rm -rf -- "$test_root"' EXIT

fixture="$test_root/repo"
worktrees="$test_root/worktrees"
mkdir -p -- "$fixture/scripts" "$worktrees"
git init --quiet --initial-branch=dev_local "$fixture"
git -C "$fixture" config user.name "Local Workflow Tests"
git -C "$fixture" config user.email "workflow-tests@example.invalid"
cp "$repo_root/scripts/agent-workflow-local.sh" "$fixture/scripts/"
cp "$repo_root/scripts/agent-start-task-worktree.sh" "$fixture/scripts/"
cp "$repo_root/scripts/agent-closeout-dev-local.sh" "$fixture/scripts/"
printf 'base\n' > "$fixture/state.txt"
git -C "$fixture" add .
git -C "$fixture" commit --quiet -m base

(cd "$fixture" && bash scripts/agent-start-task-worktree.sh first "$worktrees") >/dev/null
first="$worktrees/OpenCodeAvalonia-first"
git -C "$first" config user.name "Local Workflow Tests"
git -C "$first" config user.email "workflow-tests@example.invalid"
printf 'first\n' >> "$first/state.txt"
git -C "$first" add state.txt
git -C "$first" commit --quiet -m first
first_tip="$(git -C "$first" rev-parse HEAD)"
(cd "$first" && bash scripts/agent-closeout-dev-local.sh --validation-evidence fixture) >/dev/null
[ "$(git -C "$fixture" rev-parse dev_local)" = "$first_tip" ]

(cd "$fixture" && bash scripts/agent-start-task-worktree.sh second "$worktrees") >/dev/null
second="$worktrees/OpenCodeAvalonia-second"
git -C "$second" config user.name "Local Workflow Tests"
git -C "$second" config user.email "workflow-tests@example.invalid"
printf 'second\n' > "$second/second.txt"
git -C "$second" add second.txt
git -C "$second" commit --quiet -m second
(cd "$second" && bash scripts/agent-closeout-dev-local.sh --validation-evidence fixture) >/dev/null
[ "$(git -C "$fixture" rev-parse dev_local)" = "$(git -C "$second" rev-parse HEAD)" ]

if git -C "$fixture" config --get-regexp '^remote\.' >/dev/null 2>&1; then
  printf 'Fixture unexpectedly configured a remote.\n' >&2
  exit 1
fi

bash "$repo_root/scripts/agent-local-exec.sh" git -C "$repo_root" status --short >/dev/null
if bash "$repo_root/scripts/agent-local-exec.sh" git fetch >/dev/null 2>&1; then
  printf 'Remote-capable Git command was not rejected.\n' >&2
  exit 1
fi
bash "$repo_root/scripts/agent-local-exec.sh" bash -c 'test -z "$(ip route show default)"; test "$(ip -o link show | wc -l)" -eq 1; ip -o link show | grep -q " lo:"'

printf 'Local-only allocation, closeout, metadata, and no-egress checks passed.\n'
