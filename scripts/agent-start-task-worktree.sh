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
case "$slug" in
  ''|*[!a-z0-9-]*|-*|*-)
    oca_fail "Task slug must use lowercase ASCII letters, digits, and internal hyphens."
    ;;
esac

root="$(oca_repo_root)"
[ "$(git -C "$root" branch --show-current)" = "dev_local" ] \
  || oca_fail "Task allocation must run from the protected root on dev_local."
oca_assert_clean "$root"
oca_assert_local_only_metadata "$root"
[ -d "$worktree_parent" ] || oca_fail "Worktree parent does not exist."

oca_acquire_lock "$root"
base="$(git -C "$root" rev-parse dev_local)"
branch="ai/$slug"
target="$worktree_parent/OpenCodeAvalonia-$slug"
git -C "$root" show-ref --verify --quiet "refs/heads/$branch" \
  && oca_fail "Task branch already exists: $branch"
[ ! -e "$target" ] || oca_fail "Task worktree path already exists: $target"

git -C "$root" worktree add -b "$branch" "$target" "$base"
printf 'Created %s at %s from local dev_local %s.\n' "$branch" "$target" "$base"
