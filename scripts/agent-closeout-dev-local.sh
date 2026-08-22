#!/usr/bin/env bash
set -euo pipefail

script_dir="$(cd -- "${BASH_SOURCE[0]%/*}" && pwd)"
# shellcheck source=scripts/agent-workflow-local.sh
source "$script_dir/agent-workflow-local.sh"

if [ "$#" -ne 2 ] || [ "$1" != "--validation-evidence" ] || [ -z "$2" ]; then
  printf 'Usage: bash scripts/agent-closeout-dev-local.sh --validation-evidence <summary>\n' >&2
  exit 2
fi

task_root="$(oca_repo_root)"
task_branch="$(git -C "$task_root" branch --show-current)"
case "$task_branch" in
  ai/*) ;;
  *) oca_fail "Local closeout must run from an ai/* task branch." ;;
esac
oca_assert_clean "$task_root"
oca_assert_local_only_metadata "$task_root"

dev_root="$(oca_find_dev_local_root "$task_root" || true)"
[ -n "$dev_root" ] || oca_fail "No registered protected root is checked out on dev_local."
[ "$dev_root" != "$task_root" ] || oca_fail "Task closeout cannot run from the protected root."

oca_acquire_lock "$task_root"
[ "$(git -C "$dev_root" branch --show-current)" = "dev_local" ] \
  || oca_fail "Protected root is not on dev_local."
oca_assert_clean "$dev_root"
oca_assert_local_only_metadata "$dev_root"

task_tip="$(git -C "$task_root" rev-parse HEAD)"
dev_tip="$(git -C "$dev_root" rev-parse dev_local)"
dev_gitlink=""
task_gitlink=""
if git -C "$dev_root" cat-file -e 'dev_local:upstream/opencode' 2>/dev/null; then
  dev_gitlink="$(git -C "$dev_root" rev-parse 'dev_local:upstream/opencode')"
fi
if git -C "$task_root" cat-file -e 'HEAD:upstream/opencode' 2>/dev/null; then
  task_gitlink="$(git -C "$task_root" rev-parse 'HEAD:upstream/opencode')"
fi
if [ "$dev_gitlink" != "$task_gitlink" ]; then
  oca_fail "Changed upstream/opencode gitlinks require a separately proven canonical local object owner; retain this task worktree."
fi

if git -C "$task_root" merge-base --is-ancestor "$task_tip" "$dev_tip"; then
  printf 'Task tip is already contained by local dev_local; no integration was needed.\n'
  exit 0
fi
if ! git -C "$task_root" merge-base --is-ancestor "$dev_tip" "$task_tip"; then
  oca_fail "Task branch diverged from dev_local. Merge dev_local into the task branch with --no-ff, validate, commit, and retry."
fi

git -C "$dev_root" merge --ff-only "$task_tip"
[ "$(git -C "$dev_root" rev-parse HEAD)" = "$task_tip" ] \
  || oca_fail "Protected-root fast-forward did not reach the expected task tip."
printf 'Local closeout advanced dev_local to %s. Validation evidence: %s\n' "$task_tip" "$2"
