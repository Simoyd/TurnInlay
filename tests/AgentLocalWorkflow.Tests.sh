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
cp "$repo_root/scripts/agent-cleanup-task-worktree.sh" "$fixture/scripts/"
printf 'base\n' > "$fixture/state.txt"
printf 'artifacts/\nupstream/opencode/\n' > "$fixture/.gitignore"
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

(cd "$fixture" && bash scripts/agent-start-task-worktree.sh gitlink-history "$worktrees") >/dev/null
gitlink_history="$worktrees/OpenCodeAvalonia-gitlink-history"
mkdir -p "$gitlink_history/upstream"
git -C "$gitlink_history" update-index --add --cacheinfo "160000,$(git -C "$fixture" rev-parse HEAD),upstream/opencode"
git -C "$gitlink_history" commit --quiet -m 'temporary gitlink change'
git -C "$gitlink_history" rm --quiet --cached upstream/opencode
git -C "$gitlink_history" commit --quiet -m 'restore gitlink endpoint'
dev_before_rejected_closeout="$(git -C "$fixture" rev-parse dev_local)"
if (cd "$gitlink_history" && bash scripts/agent-closeout-dev-local.sh --validation-evidence fixture) >/dev/null 2>&1; then
  printf 'Change-then-restore gitlink history was not rejected.\n' >&2
  exit 1
fi
[ "$(git -C "$fixture" rev-parse dev_local)" = "$dev_before_rejected_closeout" ]
if (cd "$fixture" && bash scripts/agent-cleanup-task-worktree.sh "$gitlink_history" ai/gitlink-history) >/dev/null 2>&1; then
  printf 'Cleanup accepted a task tip that was not contained by dev_local.\n' >&2
  exit 1
fi
[ -d "$gitlink_history" ]
git -C "$fixture" show-ref --verify --quiet refs/heads/ai/gitlink-history
[ "$(git -C "$fixture" rev-parse dev_local)" = "$dev_before_rejected_closeout" ]

mkdir -p "$first/upstream/opencode"
printf 'gitdir: retained-for-test\n' > "$first/upstream/opencode/.git"
initialized_output=""
if initialized_output="$(cd "$fixture" && bash scripts/agent-cleanup-task-worktree.sh "$first" ai/first 2>&1)"; then
  printf 'Cleanup accepted a worktree with an initialized upstream/opencode checkout.\n' >&2
  exit 1
fi
case "$initialized_output" in
  *"Initialized upstream/opencode cleanup remains blocked"*) ;;
  *)
    printf 'Cleanup did not reject through the initialized upstream/opencode guard.\n' >&2
    exit 1
    ;;
esac
[ -d "$first" ]
git -C "$fixture" show-ref --verify --quiet refs/heads/ai/first
[ "$(git -C "$fixture" rev-parse dev_local)" = "$dev_before_rejected_closeout" ]
rm -f "$first/upstream/opencode/.git"
rmdir "$first/upstream/opencode" "$first/upstream"

if (cd "$fixture" && bash scripts/agent-cleanup-task-worktree.sh "$second" ai/first) >/dev/null 2>&1; then
  printf 'Cleanup accepted a mismatched task branch.\n' >&2
  exit 1
fi
mkdir "$second/nested"
if (cd "$fixture" && bash scripts/agent-cleanup-task-worktree.sh "$second/nested" ai/second) >/dev/null 2>&1; then
  printf 'Cleanup accepted a path that was not the exact registered worktree root.\n' >&2
  exit 1
fi
rmdir "$second/nested"
mkdir -p "$second/artifacts"
printf 'generated\n' > "$second/artifacts/generated.txt"
if (cd "$fixture" && bash scripts/agent-cleanup-task-worktree.sh "$second" ai/second) >/dev/null 2>&1; then
  printf 'Cleanup accepted an unclassified ignored artifact.\n' >&2
  exit 1
fi
rm -f "$second/artifacts/generated.txt"
rmdir "$second/artifacts"
(cd "$fixture" && bash scripts/agent-cleanup-task-worktree.sh "$second" ai/second) >/dev/null
[ ! -e "$second" ]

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
bash "$repo_root/scripts/agent-local-exec.sh" node --experimental-strip-types "$repo_root/tests/OpenCodePolicy.Tests.mjs"

printf 'Local-only allocation, closeout, metadata, and no-egress checks passed.\n'
