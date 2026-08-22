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
base="$(oca_read_required_dev_local_provenance "$task_root" "$task_branch" base)"
verified_dev="$(oca_read_required_dev_local_provenance "$task_root" "$task_branch" verified)"
pending_task="$(oca_read_optional_dev_local_provenance "$task_root" "$task_branch" pending-task)"
pending_dev="$(oca_read_optional_dev_local_provenance "$task_root" "$task_branch" pending-dev)"
oca_assert_exact_commit_identity "$task_root" "$base" "Recorded task base"
oca_assert_exact_commit_identity "$task_root" "$verified_dev" "Last verified dev_local tip"
git -C "$task_root" merge-base --is-ancestor "$base" "$verified_dev" \
  || oca_fail "Last verified dev_local tip does not descend from the recorded task base."
git -C "$task_root" merge-base --is-ancestor "$verified_dev" "$task_tip" \
  || oca_fail "Task history no longer retains its last verified dev_local tip."
git -C "$task_root" merge-base --is-ancestor "$verified_dev" "$dev_tip" \
  || oca_fail "Current dev_local no longer retains the task's last verified dev_local tip."
if { [ -n "$pending_task" ] && [ -z "$pending_dev" ]; } \
  || { [ -z "$pending_task" ] && [ -n "$pending_dev" ]; }; then
  oca_fail "Pending dev_local merge provenance is incomplete for $task_branch."
fi
if [ -n "$pending_task" ]; then
  oca_assert_exact_commit_identity "$task_root" "$pending_task" "Pending task merge parent"
  oca_assert_exact_commit_identity "$task_root" "$pending_dev" "Pending dev_local merge parent"
  git -C "$task_root" merge-base --is-ancestor "$verified_dev" "$pending_dev" \
    || oca_fail "Pending dev_local merge parent predates the last verified dev_local tip."
  git -C "$task_root" merge-base --is-ancestor "$pending_dev" "$dev_tip" \
    || oca_fail "Current dev_local no longer retains the pending merge parent."
  exact_merge="$(oca_find_exact_first_parent_merge "$task_root" "$task_tip" "$pending_task" "$pending_dev" || true)"
  [ -n "$exact_merge" ] \
    || oca_fail "The recorded exact two-parent dev_local merge is missing from the retained first-parent task history; rebase, squash, replacement, wrong-parent merge, or an aborted merge cannot close out."
  oca_advance_verified_dev_local_merge "$task_root" "$task_branch" "$pending_dev"
  verified_dev="$pending_dev"
fi
oca_assert_final_gitlink_unchanged "$task_root" "$dev_tip" "$task_tip"

if git -C "$task_root" merge-base --is-ancestor "$task_tip" "$dev_tip"; then
  [ "$mode" = closeout ] || oca_fail "Task tip is already contained by dev_local; divergence preparation is not applicable."
  oca_advance_verified_dev_local_merge "$task_root" "$task_branch" "$task_tip"
  printf 'Task tip is already contained by local dev_local; no integration was needed.\n'
  exit 0
fi

if ! git -C "$task_root" merge-base --is-ancestor "$dev_tip" "$task_tip"; then
  if [ "$mode" != prepare ]; then
    oca_fail "Task branch diverged from dev_local. Rerun with --prepare-divergence, preserve the active merge, resolve if needed, commit the real two-parent merge, obtain final QA proof, then retry closeout."
  fi
  mapfile -t merge_bases < <(git -C "$task_root" merge-base --all "$task_tip" "$dev_tip")
  if [ "${#merge_bases[@]}" -ne 1 ] || [ "${merge_bases[0]}" != "$verified_dev" ]; then
    oca_fail "Task history incorporated unrecorded dev_local history or no longer diverges from the last verified dev_local tip."
  fi
  oca_record_pending_dev_local_merge "$task_root" "$task_branch" "$task_tip" "$dev_tip"
  if ! git -C "$task_root" merge --no-ff --no-commit "$dev_tip"; then
    oca_fail "Divergence merge is active with conflicts. Resolve it in this task worktree and commit the real two-parent merge; do not abort and substitute another history strategy."
  fi
  printf 'Prepared a real no-ff merge of dev_local %s into %s. Commit it after review and validation; dev_local was not advanced.\n' "$dev_tip" "$task_branch"
  exit 0
fi

[ "$mode" = closeout ] || oca_fail "dev_local is already an ancestor of the task tip; divergence preparation is not applicable."
[ "$verified_dev" = "$dev_tip" ] \
  || oca_fail "Task history incorporated a newer dev_local tip without its recorded exact two-parent merge."
git -C "$dev_root" merge --ff-only "$task_tip"
[ "$(git -C "$dev_root" rev-parse HEAD)" = "$task_tip" ] \
  || oca_fail "Protected-root fast-forward did not reach the expected task tip."
oca_advance_verified_dev_local_merge "$task_root" "$task_branch" "$task_tip"
printf 'Local closeout advanced dev_local to %s. Validation evidence: %s. No remote was mutated.\n' "$task_tip" "$evidence"
