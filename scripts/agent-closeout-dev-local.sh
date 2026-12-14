#!/usr/bin/env bash
set -euo pipefail

script_dir="$(cd -- "${BASH_SOURCE[0]%/*}" && pwd)"
# shellcheck source=scripts/agent-workflow-local.sh
source "$script_dir/agent-workflow-local.sh"

mode=""
evidence=""
if [ "$#" -eq 1 ] && [ "$1" = --prepare-divergence ]; then
  mode=prepare
elif [ "$#" -eq 1 ] && [ "$1" = --cleanup-preflight ]; then
  mode=preflight
elif [ "$#" -eq 2 ] && [ "$1" = --validation-evidence ] && [ -n "$2" ]; then
  mode=closeout
  evidence="$2"
else
  printf 'Usage: bash scripts/agent-closeout-dev-local.sh --prepare-divergence\n' >&2
  printf '   or: bash scripts/agent-closeout-dev-local.sh --cleanup-preflight\n' >&2
  printf '   or: bash scripts/agent-closeout-dev-local.sh --validation-evidence <summary>\n' >&2
  exit 2
fi

task_root="$(oca_repo_root)"
task_branch="$(git -C "$task_root" branch --show-current)"
case "$task_branch" in ai/*) ;; *) oca_fail "Local closeout must run from an ai/* task branch." ;; esac
oca_assert_tracked_clean "$task_root"
oca_assert_parent_metadata "$task_root"
oca_assert_no_upstream "$task_root" "$task_branch"

dev_root="$(oca_find_dev_local_root "$task_root" || true)"
[ -n "$dev_root" ] || oca_fail "No registered protected root is checked out on dev_local."
[ "$dev_root" != "$task_root" ] || oca_fail "Task closeout cannot run from the protected root."
oca_assert_registered_worktree_branch "$dev_root" "$task_root" "$task_branch"

oca_acquire_lock "$task_root"
oca_assert_registered_worktree_branch "$dev_root" "$dev_root" dev_local
oca_assert_tracked_clean "$task_root"
oca_assert_parent_metadata "$dev_root"
worktree_parent="$(oca_worktree_parent_from_task_root "$task_root")"
authority="$(oca_local_upstream_authority_path "$worktree_parent")"
oca_assert_local_upstream_authority "$authority"

task_tip="$(git -C "$task_root" rev-parse HEAD)"
final_gitlink="$(oca_gitlink_at "$task_root" "$task_tip")"
[ -n "$final_gitlink" ] || oca_fail "Final parent task commit does not select upstream/opencode."
submodule_root="$task_root/upstream/opencode"
oca_assert_task_upstream_matches_gitlink "$task_root" "$final_gitlink"
oca_assert_upstream_remote_shape "$submodule_root" "$authority"
dev_tip="$(git -C "$dev_root" rev-parse dev_local)"
dev_gitlink="$(oca_gitlink_at "$dev_root" "$dev_tip")"
[ -n "$dev_gitlink" ] || oca_fail "Current parent dev_local does not select upstream/opencode."
root_alignment_recovery_required=no
if root_status="$(git -C "$dev_root" status --short --ignore-submodules=none)"; then
  :
else
  oca_fail "Unable to inspect protected-root worktree status."
fi
if [ -n "$root_status" ]; then
  root_alignment_recovery_required=yes
else
  oca_assert_clean "$dev_root"
fi
base="$(oca_read_required_dev_local_provenance "$task_root" "$task_branch" base)"
verified_dev="$(oca_read_required_dev_local_provenance "$task_root" "$task_branch" verified)"
effective_verified_dev="$verified_dev"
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
  effective_verified_dev="$pending_dev"
fi
if [ "$mode" != preflight ]; then
  python3 -I "$script_dir/privacy-guard.py" history "$task_tip" "$dev_tip" \
    || oca_fail "Parent outgoing-history privacy check failed before local integration."
fi
if [ "$mode" != prepare ]; then
  oca_run_cleanup_preflight "$task_root" "$submodule_root"
  if [ "$mode" = preflight ]; then
    printf 'Cleanup preflight passed without refreshing refs, aligning the protected root, advancing local authorities, updating provenance, or deleting artifacts.\n'
    exit 0
  fi
fi
current_authority_tip="$(oca_refresh_local_upstream_ref "$submodule_root" "$authority")"
changed_gitlinks=()
oca_collect_changed_outgoing_gitlinks "$task_root" "$base" "$task_tip" changed_gitlinks
if [ "$root_alignment_recovery_required" = yes ]; then
  oca_recover_post_ff_root_alignment "$dev_root" "$authority" "$task_tip" "$dev_gitlink"
fi

if git -C "$task_root" merge-base --is-ancestor "$task_tip" "$dev_tip"; then
  [ "$mode" = closeout ] || oca_fail "Task tip is already contained by dev_local; divergence preparation is not applicable."
  [ "$(git -C "$authority" rev-parse "$OCA_LOCAL_UPSTREAM_REF^{commit}")" = "$current_authority_tip" ] \
    || oca_fail "Permanent upstream dev_local changed after its direct tip identity was frozen."
  oca_assert_local_upstream_contains "$authority" "$final_gitlink"
  for required_gitlink in "${changed_gitlinks[@]}"; do
    oca_assert_local_upstream_contains "$authority" "$required_gitlink"
  done
  oca_prepare_root_upstream_gitlink "$dev_root" "$authority" "$dev_gitlink"
  oca_align_root_upstream_gitlink "$dev_root" "$dev_gitlink"
  oca_assert_root_upstream_ready "$dev_root" "$authority" "$dev_gitlink"
  oca_complete_dev_local_merge \
    "$task_root" "$task_branch" "$verified_dev" "$pending_task" "$pending_dev" "$task_tip"
  printf 'Task tip is already contained by local dev_local and all recorded outgoing upstream gitlinks are contained by permanent upstream dev_local; no integration was needed.\n'
  exit 0
fi

needs_upstream_integration=no
for required_gitlink in "${changed_gitlinks[@]}"; do
  oca_assert_exact_commit_identity "$submodule_root" "$required_gitlink" "Outgoing upstream gitlink"
  if ! git -C "$submodule_root" merge-base --is-ancestor "$required_gitlink" "$current_authority_tip"; then
    needs_upstream_integration=yes
  fi
done

if [ "$needs_upstream_integration" = yes ]; then
  oca_assert_upstream_task_branch "$submodule_root" >/dev/null
  preceding_gitlink="$(
    oca_preceding_gitlink_for_final_transition \
      "$task_root" "$base" "$task_tip" "$final_gitlink" || true
  )"
  if [ -n "$preceding_gitlink" ]; then
    oca_assert_exact_commit_identity \
      "$submodule_root" "$preceding_gitlink" "Immediately preceding upstream gitlink"
    oca_assert_exact_final_upstream_divergence_merge \
      "$submodule_root" "$final_gitlink" "$preceding_gitlink" "$current_authority_tip"
  fi
  for required_gitlink in "${changed_gitlinks[@]}"; do
    git -C "$submodule_root" merge-base --is-ancestor "$required_gitlink" "$final_gitlink" \
      || oca_fail "Final upstream task history does not retain outgoing gitlink $required_gitlink."
  done
  [ "$(git -C "$authority" rev-parse "$OCA_LOCAL_UPSTREAM_REF^{commit}")" = "$current_authority_tip" ] \
    || oca_fail "Permanent upstream dev_local changed after its direct tip identity was frozen."
  if [ "$final_gitlink" = "$current_authority_tip" ]; then
    :
  elif git -C "$submodule_root" merge-base --is-ancestor "$current_authority_tip" "$final_gitlink"; then
    oca_assert_effective_local_destination "$submodule_root" remote local push "$authority"
    git -C "$submodule_root" -c push.followTags=false -c remote.local.mirror=false \
      push local "$final_gitlink:$OCA_LOCAL_UPSTREAM_REF" \
      || oca_fail "Unable to fast-forward permanent upstream dev_local through exact filesystem remote local."
    oca_assert_local_upstream_authority "$authority" "$final_gitlink"
  elif git -C "$submodule_root" merge-base --is-ancestor "$final_gitlink" "$current_authority_tip"; then
    oca_fail "Task upstream tip is stale behind permanent dev_local; update the parent gitlink to select the containing local tip, commit, revalidate, and retry."
  else
    if [ "$mode" != prepare ]; then
      oca_fail "Task upstream branch diverged from permanent dev_local. Rerun with --prepare-divergence, preserve and commit the ordered upstream merge, update and commit the parent gitlink, revalidate, then retry closeout."
    fi
    if ! git -C "$submodule_root" merge --no-ff --no-commit "$current_authority_tip"; then
      oca_fail "Ordered upstream divergence merge is active with conflicts. Resolve it in this task submodule and commit it; do not abort and substitute another history strategy."
    fi
    printf 'Prepared a real no-ff upstream merge with task tip %s first and local dev_local %s second. Commit it, update and commit the parent gitlink, then revalidate; neither parent dev_local nor any network remote was mutated.\n' \
      "$final_gitlink" "$current_authority_tip"
    exit 0
  fi
fi

oca_assert_local_upstream_contains "$authority" "$final_gitlink"
for required_gitlink in "${changed_gitlinks[@]}"; do
  oca_assert_local_upstream_contains "$authority" "$required_gitlink"
done
local_tip="$(git -C "$authority" rev-parse "$OCA_LOCAL_UPSTREAM_REF^{commit}")"
if [ "$final_gitlink" != "$local_tip" ] \
  && git -C "$submodule_root" merge-base --is-ancestor "$final_gitlink" "$local_tip"; then
  oca_fail "Final parent gitlink is stale behind permanent upstream dev_local; select the containing local tip, commit, revalidate, and retry."
fi

if ! git -C "$task_root" merge-base --is-ancestor "$dev_tip" "$task_tip"; then
  if [ "$mode" != prepare ]; then
    oca_fail "Task branch diverged from dev_local. Rerun with --prepare-divergence, preserve the active merge, resolve if needed, commit the real two-parent merge, obtain final QA proof, then retry closeout."
  fi
  mapfile -t merge_bases < <(git -C "$task_root" merge-base --all "$task_tip" "$dev_tip")
  if [ "${#merge_bases[@]}" -ne 1 ] || [ "${merge_bases[0]}" != "$effective_verified_dev" ]; then
    oca_fail "Task history incorporated unrecorded dev_local history or no longer diverges from the last verified dev_local tip."
  fi
  if [ -n "$pending_task" ]; then
    oca_replace_pending_dev_local_merge \
      "$task_root" "$task_branch" "$pending_task" "$pending_dev" "$task_tip" "$dev_tip"
  else
    oca_record_pending_dev_local_merge "$task_root" "$task_branch" "$task_tip" "$dev_tip"
  fi
  if ! git -C "$task_root" merge --no-ff --no-commit "$dev_tip"; then
    oca_fail "Divergence merge is active with conflicts. Resolve it in this task worktree and commit the real two-parent merge; do not abort and substitute another history strategy."
  fi
  printf 'Prepared a real no-ff merge of dev_local %s into %s. Commit it after review and validation; dev_local was not advanced.\n' "$dev_tip" "$task_branch"
  exit 0
fi

[ "$mode" = closeout ] || oca_fail "dev_local is already an ancestor of the task tip; divergence preparation is not applicable."
[ "$effective_verified_dev" = "$dev_tip" ] \
  || oca_fail "Task history incorporated a newer dev_local tip without its recorded exact two-parent merge."
oca_prepare_root_upstream_gitlink "$dev_root" "$authority" "$final_gitlink"
git -C "$dev_root" merge --ff-only "$task_tip"
[ "$(git -C "$dev_root" rev-parse HEAD)" = "$task_tip" ] \
  || oca_fail "Protected-root fast-forward did not reach the expected task tip."
oca_align_root_upstream_gitlink "$dev_root" "$final_gitlink"
oca_assert_root_upstream_ready "$dev_root" "$authority" "$final_gitlink"
oca_complete_dev_local_merge \
  "$task_root" "$task_branch" "$verified_dev" "$pending_task" "$pending_dev" "$task_tip"
printf 'Local closeout advanced upstream dev_local before parent dev_local %s and aligned protected-root upstream/opencode to %s. Validation evidence: %s. No network remote was mutated.\n' \
  "$task_tip" "$final_gitlink" "$evidence"
