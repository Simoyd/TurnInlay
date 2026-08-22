#!/usr/bin/env bash
set -euo pipefail

script_dir="$(cd -- "${BASH_SOURCE[0]%/*}" && pwd)"
# shellcheck source=scripts/agent-workflow-local.sh
source "$script_dir/agent-workflow-local.sh"

mode=""
evidence=""
if [ "$#" -eq 1 ] && [ "$1" = --prepare-divergence ]; then
  mode=prepare
elif [ "$#" -eq 2 ] && [ "$1" = --validation-evidence ] && [ -n "$2" ]; then
  mode=closeout
  evidence="$2"
else
  printf 'Usage: bash scripts/agent-closeout-dev-local.sh --prepare-divergence\n' >&2
  printf '   or: bash scripts/agent-closeout-dev-local.sh --validation-evidence <summary>\n' >&2
  exit 2
fi

task_root="$(oca_repo_root)"
task_branch="$(git -C "$task_root" branch --show-current)"
case "$task_branch" in ai/*) ;; *) oca_fail "Local closeout must run from an ai/* task branch." ;; esac
oca_assert_clean "$task_root"
oca_assert_parent_metadata "$task_root"
oca_assert_no_upstream "$task_root" "$task_branch"

dev_root="$(oca_find_dev_local_root "$task_root" || true)"
[ -n "$dev_root" ] || oca_fail "No registered protected root is checked out on dev_local."
[ "$dev_root" != "$task_root" ] || oca_fail "Task closeout cannot run from the protected root."
oca_assert_registered_worktree_branch "$dev_root" "$task_root" "$task_branch"

oca_acquire_lock "$task_root"
oca_assert_registered_worktree_branch "$dev_root" "$dev_root" dev_local
oca_assert_clean "$task_root"
oca_assert_clean "$dev_root"
oca_assert_parent_metadata "$dev_root"

task_tip="$(git -C "$task_root" rev-parse HEAD)"
dev_tip="$(git -C "$dev_root" rev-parse dev_local)"
oca_assert_final_gitlink_unchanged "$task_root" "$dev_tip" "$task_tip"

if git -C "$task_root" merge-base --is-ancestor "$task_tip" "$dev_tip"; then
  [ "$mode" = closeout ] || oca_fail "Task tip is already contained by dev_local; divergence preparation is not applicable."
  printf 'Task tip is already contained by local dev_local; no integration was needed.\n'
  exit 0
fi

if ! git -C "$task_root" merge-base --is-ancestor "$dev_tip" "$task_tip"; then
  if [ "$mode" != prepare ]; then
    oca_fail "Task branch diverged from dev_local. Rerun with --prepare-divergence, preserve the active merge, resolve if needed, commit the real two-parent merge, obtain final QA proof, then retry closeout."
  fi
  if ! git -C "$task_root" merge --no-ff --no-commit "$dev_tip"; then
    oca_fail "Divergence merge is active with conflicts. Resolve it in this task worktree and commit the real two-parent merge; do not abort and substitute another history strategy."
  fi
  printf 'Prepared a real no-ff merge of dev_local %s into %s. Commit it after review and validation; dev_local was not advanced.\n' "$dev_tip" "$task_branch"
  exit 0
fi

[ "$mode" = closeout ] || oca_fail "dev_local is already an ancestor of the task tip; divergence preparation is not applicable."
git -C "$dev_root" merge --ff-only "$task_tip"
[ "$(git -C "$dev_root" rev-parse HEAD)" = "$task_tip" ] \
  || oca_fail "Protected-root fast-forward did not reach the expected task tip."
printf 'Local closeout advanced dev_local to %s. Validation evidence: %s. No remote was mutated.\n' "$task_tip" "$evidence"
