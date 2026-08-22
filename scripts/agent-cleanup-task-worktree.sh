#!/usr/bin/env bash
set -euo pipefail

script_dir="$(cd -- "${BASH_SOURCE[0]%/*}" && pwd)"
# shellcheck source=scripts/agent-workflow-local.sh
source "$script_dir/agent-workflow-local.sh"

if [ "$#" -ne 2 ]; then
  printf 'Usage: bash scripts/agent-cleanup-task-worktree.sh <task-worktree> <ai/task-branch>\n' >&2
  exit 2
fi

task_root="$1"
task_branch="$2"
case "$task_branch" in ai/*) ;; *) oca_fail "Cleanup branch must be ai/*." ;; esac

dev_root="$(oca_repo_root)"
[ "$(git -C "$dev_root" branch --show-current)" = "dev_local" ] \
  || oca_fail "Cleanup must run from the protected root on dev_local."
oca_assert_clean "$dev_root"
oca_assert_local_only_metadata "$dev_root"
[ -d "$task_root" ] || oca_fail "Task worktree does not exist."
task_root="$(cd -- "$task_root" && pwd -P)"
oca_assert_registered_worktree_branch "$dev_root" "$task_root" "$task_branch"
oca_assert_clean "$task_root"

oca_acquire_lock "$dev_root"
task_tip="$(git -C "$task_root" rev-parse HEAD)"
git -C "$dev_root" merge-base --is-ancestor "$task_tip" dev_local \
  || oca_fail "Task tip is not contained by local dev_local."
if [ -e "$task_root/upstream/opencode/.git" ]; then
  oca_fail "Initialized upstream/opencode cleanup remains blocked until canonical local object retention is proven."
fi
oca_assert_no_ignored_artifacts "$task_root"

git -C "$dev_root" worktree remove "$task_root"
git -C "$dev_root" worktree prune
git -C "$dev_root" branch -d "$task_branch"
printf 'Removed contained local task worktree and branch %s.\n' "$task_branch"
