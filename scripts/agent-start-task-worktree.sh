#!/usr/bin/env bash
set -euo pipefail

script_dir="$(cd -- "${BASH_SOURCE[0]%/*}" && pwd)"
# shellcheck source=scripts/agent-workflow-local.sh
source "$script_dir/agent-workflow-local.sh"

if [ "$#" -ne 2 ]; then
  printf 'Usage: bash scripts/agent-start-task-worktree.sh <task-slug> <worktree-parent>\n' >&2
  exit 2
fi

slug="$1"
worktree_parent="$2"
case "$slug" in ''|*[!a-z0-9-]*|-*|*-) oca_fail "Task slug must use lowercase ASCII letters, digits, and internal hyphens." ;; esac

root="$(oca_repo_root)"
[ "$(git -C "$root" branch --show-current)" = dev_local ] \
  || oca_fail "Task allocation must run from the protected root on dev_local."
oca_assert_registered_worktree_branch "$root" "$root" dev_local
oca_assert_clean "$root"
oca_assert_parent_metadata "$root"
worktree_parent="$(oca_canonical_worktree_parent "$worktree_parent")"
authority="$(oca_local_upstream_authority_path "$worktree_parent")"

oca_acquire_lock "$root"
oca_assert_clean "$root"
base="$(git -C "$root" rev-parse dev_local)"
selected_upstream="$(oca_gitlink_at "$root" "$base")"
[ -n "$selected_upstream" ] || oca_fail "Protected-root dev_local does not select upstream/opencode."
oca_assert_local_upstream_authority "$authority" "$selected_upstream"
branch="ai/$slug"
target="$worktree_parent/OpenCodeAvalonia-$slug"
git -C "$root" show-ref --verify --quiet "refs/heads/$branch" \
  && oca_fail "Task branch already exists: $branch"
if [ -e "$target" ] || [ -L "$target" ]; then
  oca_fail "Task worktree path already exists: $target"
fi
oca_assert_dev_local_provenance_absent "$root" "$branch"

if ! git -C "$root" worktree add -b "$branch" "$target" "$base"; then
  registration="$(oca_classify_task_allocation_registration "$root" "$target" "$branch")"
  if [ "$registration" = exact ]; then
    oca_rollback_created_task_allocation "$root" "$target" "$branch" "$base"
    oca_fail "Task worktree creation failed after completed registration; exact registered allocation rollback succeeded."
  fi
  oca_rollback_partial_task_allocation "$root" "$target" "$branch" "$base"
  oca_fail "Task worktree creation failed before completed registration; exact partial allocation rollback succeeded."
fi
if ! (
  oca_assert_registered_worktree_branch "$root" "$target" "$branch"
  oca_assert_clean "$target"
  oca_assert_no_upstream "$target" "$branch"
  (cd -- "$target" && python3 -I "$script_dir/privacy-guard.py" install) \
    || oca_fail "Cannot install task-scoped privacy hooks."
  oca_initialize_task_upstream_submodule "$target" "$authority" "$selected_upstream"
  oca_initialize_dev_local_provenance "$target" "$branch" "$base" \
    || oca_fail "Exact dev_local merge provenance could not be initialized."
); then
  oca_rollback_created_task_allocation "$root" "$target" "$branch" "$base"
  oca_fail "Task allocation failed after worktree creation; exact branch, worktree, submodule, and provenance rollback succeeded."
fi
printf 'Created %s at %s from local dev_local %s with detached upstream/opencode %s from permanent local authority. No network remote was mutated.\n' \
  "$branch" "$target" "$base" "$selected_upstream"
