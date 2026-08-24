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
[ "$(git -C "$dev_root" branch --show-current)" = dev_local ] \
  || oca_fail "Cleanup must run from the protected root on dev_local."
oca_assert_registered_worktree_branch "$dev_root" "$dev_root" dev_local
oca_assert_clean "$dev_root"
oca_assert_parent_metadata "$dev_root"
[ -d "$task_root" ] || oca_fail "Task worktree does not exist."
task_root="$(cd -- "$task_root" && pwd -P)"
oca_assert_registered_worktree_branch "$dev_root" "$task_root" "$task_branch"
oca_assert_no_upstream "$task_root" "$task_branch"

oca_acquire_lock "$dev_root"
oca_assert_registered_worktree_branch "$dev_root" "$task_root" "$task_branch"
task_tip="$(git -C "$task_root" rev-parse HEAD)"
git -C "$dev_root" merge-base --is-ancestor "$task_tip" dev_local \
  || oca_fail "Task tip is not contained by local dev_local."
base="$(oca_read_required_dev_local_provenance "$task_root" "$task_branch" base)"
oca_assert_exact_commit_identity "$task_root" "$base" "Recorded task base"
git -C "$task_root" merge-base --is-ancestor "$base" "$task_tip" \
  || oca_fail "Task tip does not descend from its recorded dev_local allocation base."
worktree_parent="$(oca_worktree_parent_from_task_root "$task_root")"
authority="$(oca_local_upstream_authority_path "$worktree_parent")"
oca_assert_local_upstream_authority "$authority"
current_parent_gitlink="$(oca_gitlink_at "$dev_root" dev_local)"
[ -n "$current_parent_gitlink" ] \
  || oca_fail "Current parent dev_local does not select upstream/opencode."
oca_assert_root_upstream_ready "$dev_root" "$authority" "$current_parent_gitlink"
final_gitlink="$(oca_gitlink_at "$task_root" "$task_tip")"
[ -n "$final_gitlink" ] || oca_fail "Contained task tip does not select upstream/opencode."
outgoing_gitlinks=()
oca_collect_changed_outgoing_gitlinks "$task_root" "$base" "$task_tip" outgoing_gitlinks
oca_assert_local_upstream_contains "$authority" "$final_gitlink"
for required_gitlink in "${outgoing_gitlinks[@]}"; do
  oca_assert_local_upstream_contains "$authority" "$required_gitlink"
done
submodule_root=""
had_initialized_submodule=no
if [ -e "$task_root/upstream/opencode/.git" ]; then
  submodule_root="$task_root/upstream/opencode"
  had_initialized_submodule=yes
  oca_assert_tracked_clean "$submodule_root"
  oca_assert_upstream_remote_shape "$submodule_root" "$authority"
  oca_assert_all_local_upstream_branches_contained "$submodule_root" "$authority"
  submodule_head="$(git -C "$submodule_root" rev-parse HEAD 2>/dev/null)" \
    || oca_fail "Unable to resolve the initialized upstream/opencode HEAD; retain the task worktree."
  oca_assert_exact_commit_identity "$submodule_root" "$submodule_head" \
    "Initialized upstream/opencode HEAD"
  oca_assert_local_upstream_contains "$authority" "$submodule_head"
  oca_assert_tracked_clean "$task_root"
else
  oca_fail "Task upstream/opencode is not initialized; retain the worktree because task-owned upstream branch containment cannot be proven."
fi
oca_assert_cleanup_operation_state "$task_root"
oca_remove_live_smoke_evidence "$task_root"
oca_assert_cleanup_artifacts_safe "$task_root" "$submodule_root"
oca_assert_cleanup_operation_state "$task_root"
oca_remove_known_cleanup_artifacts
oca_assert_cleanup_artifacts_safe "$task_root" "$submodule_root"
[ "${#OCA_KNOWN_ARTIFACTS[@]}" -eq 0 ] \
  || oca_fail "Known cleanup artifacts remain after exact-path deletion and rescan."

if [ "$had_initialized_submodule" = yes ]; then
  oca_assert_cleanup_operation_state "$task_root"
  if ! git -C "$task_root" submodule deinit -f -- upstream/opencode; then
    oca_restore_root_upstream_after_cleanup "$dev_root" "$authority" "$current_parent_gitlink"
    oca_fail "Unable to deinitialize task upstream/opencode; protected-root readiness was restored and task state was retained."
  fi
  oca_restore_root_upstream_after_cleanup "$dev_root" "$authority" "$current_parent_gitlink"
fi

oca_assert_cleanup_operation_state "$task_root"
if ! git -C "$dev_root" worktree remove "$task_root"; then
  oca_restore_root_upstream_after_cleanup "$dev_root" "$authority" "$current_parent_gitlink"
  if [ "$had_initialized_submodule" != yes ]; then
    oca_fail "Normal Git worktree removal failed; force is not authorized for this worktree."
  fi
  [ -d "$task_root" ] || oca_fail "Worktree path disappeared after failed normal removal; inspect registration before retrying."
  oca_assert_registered_worktree_branch "$dev_root" "$task_root" "$task_branch"
  oca_assert_clean "$task_root"
  oca_assert_cleanup_operation_state "$task_root"
  if ! git -C "$dev_root" worktree remove --force "$task_root"; then
    oca_restore_root_upstream_after_cleanup "$dev_root" "$authority" "$current_parent_gitlink"
    oca_fail "The single Git-managed force-removal attempt failed; protected-root readiness was restored; retain task registration and report the blocker."
  fi
fi

[ ! -e "$task_root" ] || oca_fail "Task worktree path remains after Git removal."
if git -C "$dev_root" worktree list --porcelain | grep -Fqx "worktree $task_root"; then
  oca_fail "Task worktree registration remains after Git removal."
fi
oca_restore_root_upstream_after_cleanup "$dev_root" "$authority" "$current_parent_gitlink"
git -C "$dev_root" branch -d "$task_branch"
oca_clear_dev_local_provenance "$dev_root" "$task_branch"
oca_assert_dev_local_provenance_absent "$dev_root" "$task_branch"
printf 'Removed contained local task worktree and branch %s. No remote was mutated.\n' "$task_branch"
