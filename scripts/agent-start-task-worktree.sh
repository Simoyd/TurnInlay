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
[ -d "$worktree_parent" ] || oca_fail "Worktree parent does not exist."
worktree_parent="$(cd -- "$worktree_parent" && pwd -P)"

oca_acquire_lock "$root"
oca_assert_clean "$root"
base="$(git -C "$root" rev-parse dev_local)"
branch="ai/$slug"
target="$worktree_parent/OpenCodeAvalonia-$slug"
git -C "$root" show-ref --verify --quiet "refs/heads/$branch" \
  && oca_fail "Task branch already exists: $branch"
if [ -e "$target" ] || [ -L "$target" ]; then
  oca_fail "Task worktree path already exists: $target"
fi

git -C "$root" worktree add -b "$branch" "$target" "$base"
oca_assert_registered_worktree_branch "$root" "$target" "$branch"
oca_assert_clean "$target"
oca_assert_no_upstream "$target" "$branch"
if ! oca_initialize_dev_local_provenance "$target" "$branch" "$base"; then
  oca_clear_dev_local_provenance "$target" "$branch"
  oca_fail "Task worktree exists, but exact dev_local merge provenance could not be initialized; allocation is incomplete."
fi
printf 'Created %s at %s from local dev_local %s. No remote was mutated.\n' "$branch" "$target" "$base"
