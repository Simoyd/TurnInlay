#!/usr/bin/env bash
set -euo pipefail

script_dir="$(cd -- "${BASH_SOURCE[0]%/*}" && pwd)"
# shellcheck source=scripts/agent-workflow-local.sh
source "$script_dir/agent-workflow-local.sh"

oca_cleanup_progress() {
  local field line='[agent-workflow:progress]'
  for field in "$@"; do
    line+=" $field"
  done
  printf '%s\n' "$line" >&2 || true
}

read_cleanup_branch() {
  local branch status
  if branch="$(git -C "$1" symbolic-ref -q HEAD)"; then
    printf '%s\n' "$branch"
  else
    status=$?
    [ "$status" -eq 1 ] || oca_fail "Unable to inspect upstream branch identity for cleanup."
  fi
}

assert_cleanup_tip() {
  local actual
  actual="$(git -C "$1" rev-parse --verify "$2")" \
    || oca_fail "Unable to inspect $4 during cleanup."
  [ "$actual" = "$3" ] || oca_fail "$4 changed during cleanup."
}

retained_root=""
retained_branch=""
if [ "$#" -eq 5 ] && [ "$1" = --into-task ]; then
  retained_root="$2"
  retained_branch="$3"
  task_root="$4"
  task_branch="$5"
  case "$retained_branch" in ai/*) ;; *) oca_fail "Retained branch must be ai/*." ;; esac
elif [ "$#" -eq 2 ]; then
  task_root="$1"
  task_branch="$2"
else
  printf 'Usage: bash scripts/agent-cleanup-task-worktree.sh [--into-task <retained-worktree> <ai/retained-branch>] <task-worktree> <ai/task-branch>\n' >&2
  exit 2
fi

case "$task_branch" in ai/*) ;; *) oca_fail "Cleanup branch must be ai/*." ;; esac

oca_cleanup_progress stage=cleanup status=started
oca_cleanup_progress stage=safety-containment status=started
caller_root="$(oca_repo_root)"
if [ -n "$retained_root" ]; then
  [ -d "$retained_root" ] && [ "$retained_root" = "$(cd -- "$retained_root" && pwd -P)" ] \
    || oca_fail "Retained path must be its exact physical absolute worktree root, without aliases."
  [ "$caller_root" = "$retained_root" ] \
    || oca_fail "Worker cleanup must run from the retained task worktree."
  dev_root="$(oca_find_dev_local_root "$caller_root")" \
    || oca_fail "Unable to identify the registered protected dev_local root."
else
  dev_root="$caller_root"
fi
[ "$(git -C "$dev_root" branch --show-current)" = dev_local ] \
  || oca_fail "Cleanup must run from the protected root on dev_local."
oca_assert_registered_worktree_branch "$dev_root" "$dev_root" dev_local
oca_assert_clean "$dev_root"
oca_assert_parent_metadata "$dev_root"
[ -d "$task_root" ] || oca_fail "Task worktree does not exist."
if [ -n "$retained_root" ]; then
  [ "$task_root" = "$(cd -- "$task_root" && pwd -P)" ] \
    || oca_fail "Worker path must be its exact physical absolute worktree root, without aliases."
  [ "$task_root" != "$retained_root" ] && [ "$task_branch" != "$retained_branch" ] \
    || oca_fail "A retained task cannot clean itself up."
fi
task_root="$(cd -- "$task_root" && pwd -P)"
oca_assert_registered_worktree_branch "$dev_root" "$task_root" "$task_branch"
oca_assert_no_upstream "$task_root" "$task_branch"

oca_acquire_lock "$dev_root"
oca_assert_clean "$dev_root"
dev_tip="$(git -C "$dev_root" rev-parse HEAD)"
oca_assert_registered_worktree_branch "$dev_root" "$task_root" "$task_branch"
hook_scope="$(oca_task_hook_scope "$task_root")" || oca_fail "Unable to verify task hook scope before cleanup."
task_tip="$(git -C "$task_root" rev-parse HEAD)"
destination_root="$dev_root"
destination_tip="$dev_tip"
if [ -n "$retained_root" ]; then
  oca_assert_registered_worktree_branch "$dev_root" "$retained_root" "$retained_branch"
  oca_assert_no_upstream "$retained_root" "$retained_branch"
  oca_assert_clean "$retained_root"
  retained_parent="$(oca_worktree_parent_from_task_root "$retained_root")"
  [ "$(oca_worktree_parent_from_task_root "$task_root")" = "$retained_parent" ] \
    || oca_fail "Worker and retained task must have the same immediate task-worktree parent."
  [ "$retained_root" = "$retained_parent/OpenCodeAvalonia-${retained_branch#ai/}" ] \
    && [ "$task_root" = "$retained_parent/OpenCodeAvalonia-${task_branch#ai/}" ] \
    || oca_fail "Worker cleanup requires exact helper-allocated task paths."
  destination_root="$retained_root"
  destination_tip="$(git -C "$retained_root" rev-parse HEAD)"
  retained_base="$(oca_read_required_dev_local_provenance "$retained_root" "$retained_branch" base)"
  oca_assert_exact_commit_identity "$retained_root" "$retained_base" "Retained task base"
  git -C "$retained_root" merge-base --is-ancestor "$retained_base" "$destination_tip" \
    || oca_fail "Retained task does not descend from its recorded allocation base."
  git -C "$retained_root" merge-base --is-ancestor "$task_tip" "$destination_tip" \
    || oca_fail "Worker tip is not contained by the retained task."
else
  git -C "$dev_root" merge-base --is-ancestor "$task_tip" dev_local \
    || oca_fail "Task tip is not contained by local dev_local."
fi
base="$(oca_read_required_dev_local_provenance "$task_root" "$task_branch" base)"
oca_assert_exact_commit_identity "$task_root" "$base" "Recorded task base"
git -C "$task_root" merge-base --is-ancestor "$base" "$task_tip" \
  || oca_fail "Task tip does not descend from its recorded dev_local allocation base."
worktree_parent="$(oca_worktree_parent_from_task_root "$task_root")"
authority="$(oca_local_upstream_authority_path "$worktree_parent")"
oca_assert_local_upstream_authority "$authority"
authority_tip="$(git -C "$authority" rev-parse "$OCA_LOCAL_UPSTREAM_REF")"
current_parent_gitlink="$(oca_gitlink_at "$dev_root" dev_local)"
[ -n "$current_parent_gitlink" ] \
  || oca_fail "Current parent dev_local does not select upstream/opencode."
oca_assert_root_upstream_ready "$dev_root" "$authority" "$current_parent_gitlink"
if [ -n "$retained_root" ]; then
  retained_upstream="$retained_root/upstream/opencode"
  retained_gitlink="$(oca_gitlink_at "$retained_root" "$destination_tip")"
  [ -n "$retained_gitlink" ] && [ -e "$retained_upstream/.git" ] \
    || oca_fail "Retained task must have its selected upstream checkout available."
  retained_upstream_head="$(git -C "$retained_upstream" rev-parse HEAD)"
  [ "$retained_upstream_head" = "$retained_gitlink" ] \
    || oca_fail "Retained upstream checkout must match its committed gitlink."
  retained_upstream_branch="$(read_cleanup_branch "$retained_upstream")" \
    || oca_fail "Unable to capture retained upstream branch."
  oca_assert_clean "$retained_upstream"
  oca_assert_upstream_remote_shape "$retained_upstream" "$authority"
fi

# Preserve the destination and both integration authorities throughout cleanup.
# This is a read-only freshness check, not authorization to advance any of them.
assert_cleanup_destination() {
  local registration current_branch
  oca_assert_registered_worktree_branch "$dev_root" "$dev_root" dev_local
  assert_cleanup_tip "$dev_root" HEAD "$dev_tip" 'Protected-root tip'
  assert_cleanup_tip "$authority" "$OCA_LOCAL_UPSTREAM_REF" "$authority_tip" 'Permanent upstream authority'
  oca_assert_root_upstream_ready "$dev_root" "$authority" "$current_parent_gitlink"
  if [ -n "$retained_root" ]; then
    oca_assert_registered_worktree_branch "$dev_root" "$retained_root" "$retained_branch"
    oca_assert_no_upstream "$retained_root" "$retained_branch"
    assert_cleanup_tip "$retained_root" HEAD "$destination_tip" 'Retained task tip'
    oca_assert_clean "$retained_root"
    oca_assert_clean "$retained_upstream"
    oca_assert_upstream_remote_shape "$retained_upstream" "$authority"
    assert_cleanup_tip "$retained_upstream" HEAD "$retained_upstream_head" 'Retained upstream HEAD'
    current_branch="$(read_cleanup_branch "$retained_upstream")" \
      || oca_fail "Unable to inspect retained upstream branch."
    [ "$current_branch" = "$retained_upstream_branch" ] \
      || oca_fail "Retained upstream checkout changed during cleanup."
    registration="$(git -C "$retained_root" submodule status -- upstream/opencode)" \
      || oca_fail "Unable to verify retained upstream registration."
    case "$registration" in ' '*) ;; *) oca_fail "Retained upstream registration or alignment is unavailable." ;; esac
  fi
}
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
  submodule_branch="$(read_cleanup_branch "$submodule_root")" \
    || oca_fail "Unable to capture worker upstream branch."
  oca_assert_tracked_clean "$task_root"
else
  oca_fail "Task upstream/opencode is not initialized; retain the worktree because task-owned upstream branch containment cannot be proven."
fi
oca_assert_cleanup_operation_state "$task_root"
assert_cleanup_destination
oca_cleanup_progress stage=safety-containment status=passed
oca_cleanup_progress stage=artifact-worker deadline=900s status=started
oca_run_cleanup_artifact_phase "$task_root" "$submodule_root"
oca_cleanup_progress stage=artifact-worker deadline=900s status=passed

assert_cleanup_destination
oca_assert_registered_worktree_branch "$dev_root" "$task_root" "$task_branch"
oca_assert_no_upstream "$task_root" "$task_branch"
assert_cleanup_tip "$task_root" HEAD "$task_tip" 'Worker tip'
oca_assert_clean "$task_root"
oca_assert_upstream_remote_shape "$submodule_root" "$authority"
assert_cleanup_tip "$submodule_root" HEAD "$submodule_head" 'Worker upstream HEAD'
current_submodule_branch="$(read_cleanup_branch "$submodule_root")" \
  || oca_fail "Unable to inspect worker upstream branch."
[ "$current_submodule_branch" = "$submodule_branch" ] \
  || oca_fail "Worker upstream checkout changed during cleanup."
oca_assert_all_local_upstream_branches_contained "$submodule_root" "$authority"

if [ "$had_initialized_submodule" = yes ]; then
  oca_cleanup_progress stage=submodule-deinit status=started
  oca_assert_cleanup_operation_state "$task_root"
  if ! git -C "$task_root" submodule deinit -f -- upstream/opencode; then
    oca_cleanup_progress stage=root-restoration mode=deinit-failure status=started
    oca_restore_root_upstream_after_cleanup "$dev_root" "$authority" "$current_parent_gitlink"
    assert_cleanup_destination
    oca_cleanup_progress stage=root-restoration mode=deinit-failure status=passed
    oca_fail "Unable to deinitialize task upstream/opencode; protected-root readiness was restored and task state was retained."
  fi
  oca_cleanup_progress stage=submodule-deinit status=passed
  oca_cleanup_progress stage=root-restoration mode=post-deinit status=started
  oca_restore_root_upstream_after_cleanup "$dev_root" "$authority" "$current_parent_gitlink"
  assert_cleanup_destination
  oca_cleanup_progress stage=root-restoration mode=post-deinit status=passed
fi

oca_assert_registered_worktree_branch "$dev_root" "$task_root" "$task_branch"
assert_cleanup_tip "$task_root" HEAD "$task_tip" 'Worker tip'
oca_assert_clean "$task_root"
oca_assert_cleanup_operation_state "$task_root"
oca_cleanup_progress stage=worktree-remove mode=normal status=started
# Preserve the caller-visible stdout destination while command substitution captures stderr.
exec {remove_stdout_fd}>&1
if normal_remove_diagnostic="$(git -C "$dev_root" worktree remove "$task_root" 2>&1 1>&"$remove_stdout_fd")"; then
  : "$normal_remove_diagnostic"
  oca_cleanup_progress stage=worktree-remove mode=normal status=passed
else
  : "$normal_remove_diagnostic"
  oca_cleanup_progress stage=worktree-remove mode=normal status=refused
  oca_cleanup_progress stage=root-restoration mode=normal-refusal status=started
  oca_restore_root_upstream_after_cleanup "$dev_root" "$authority" "$current_parent_gitlink"
  assert_cleanup_destination
  oca_cleanup_progress stage=root-restoration mode=normal-refusal status=passed
  if [ "$had_initialized_submodule" != yes ]; then
    oca_fail "Normal Git worktree removal failed; force is not authorized for this worktree."
  fi
  [ -d "$task_root" ] || oca_fail "Worktree path disappeared after failed normal removal; inspect registration before retrying."
  oca_assert_registered_worktree_branch "$dev_root" "$task_root" "$task_branch"
  assert_cleanup_tip "$task_root" HEAD "$task_tip" 'Worker tip'
  oca_assert_clean "$task_root"
  oca_assert_cleanup_operation_state "$task_root"
  oca_cleanup_progress stage=worktree-remove mode=guarded-force status=started
  if force_remove_diagnostic="$(git -C "$dev_root" worktree remove --force "$task_root" 2>&1 1>&"$remove_stdout_fd")"; then
    : "$force_remove_diagnostic"
  else
    : "$force_remove_diagnostic"
    oca_cleanup_progress stage=root-restoration mode=guarded-force-failure status=started
    oca_restore_root_upstream_after_cleanup "$dev_root" "$authority" "$current_parent_gitlink"
    assert_cleanup_destination
    oca_cleanup_progress stage=root-restoration mode=guarded-force-failure status=passed
    oca_fail "The single Git-managed force-removal attempt failed; protected-root readiness was restored; retain task registration and report the blocker."
  fi
  oca_cleanup_progress stage=worktree-remove mode=guarded-force status=passed
fi
exec {remove_stdout_fd}>&-

[ ! -e "$task_root" ] || oca_fail "Task worktree path remains after Git removal."
if git -C "$dev_root" worktree list --porcelain | grep -Fqx "worktree $task_root"; then
  oca_fail "Task worktree registration remains after Git removal."
fi
oca_cleanup_progress stage=root-restoration mode=final status=started
oca_restore_root_upstream_after_cleanup "$dev_root" "$authority" "$current_parent_gitlink"
assert_cleanup_destination
oca_cleanup_progress stage=root-restoration mode=final status=passed
oca_cleanup_progress stage=branch-provenance-cleanup status=started
oca_release_task_hooks "$dev_root" "$hook_scope"
oca_assert_no_upstream "$destination_root" "$task_branch"
assert_cleanup_tip "$destination_root" "refs/heads/$task_branch" "$task_tip" 'Worker branch'
git -C "$destination_root" branch -d "$task_branch"
oca_clear_dev_local_provenance "$dev_root" "$task_branch"
oca_assert_dev_local_provenance_absent "$dev_root" "$task_branch"
oca_cleanup_progress stage=branch-provenance-cleanup status=passed
oca_cleanup_progress stage=cleanup status=passed
if [ -n "$retained_root" ]; then
  printf 'Retained task %s remains at %s.\n' "$retained_branch" "$destination_tip"
fi
printf 'Removed contained local task worktree and branch %s. No remote was mutated.\n' "$task_branch"
