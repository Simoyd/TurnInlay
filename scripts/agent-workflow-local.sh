#!/usr/bin/env bash

oca_fail() {
  printf '[agent-workflow:blocked] %s\n' "$1" >&2
  exit 1
}

oca_repo_root() {
  git rev-parse --show-toplevel 2>/dev/null || oca_fail "Current directory is not a Git worktree."
}

oca_assert_clean() {
  local root="$1"
  [ -z "$(git -C "$root" status --short)" ] || oca_fail "Worktree is not clean: $root"
  [ -z "$(git -C "$root" diff --name-only --diff-filter=U)" ] || oca_fail "Worktree has unresolved conflicts: $root"
}

oca_assert_local_only_metadata() {
  local root="$1"
  if git -C "$root" config --get-regexp '^remote\..*\.(url|pushurl)$' >/dev/null 2>&1; then
    oca_fail "Repository has a configured remote URL. Remove the repo-local remote configuration before agent workflow operations."
  fi
  if git -C "$root" config --get branch.dev_local.remote >/dev/null 2>&1 \
    || git -C "$root" config --get branch.dev_local.merge >/dev/null 2>&1; then
    oca_fail "dev_local must not have an upstream."
  fi
}

oca_common_git_dir() {
  git -C "$1" rev-parse --path-format=absolute --git-common-dir
}

oca_acquire_lock() {
  local root="$1"
  OCA_LOCAL_INTEGRATION_LOCK="$(oca_common_git_dir "$root")/oca-dev-local.lock"
  mkdir "$OCA_LOCAL_INTEGRATION_LOCK" 2>/dev/null \
    || oca_fail "Local integration/allocation lock is already held; no retry or stale-lock reclamation is permitted."
  trap 'rmdir "$OCA_LOCAL_INTEGRATION_LOCK" 2>/dev/null || true' EXIT
}

oca_find_dev_local_root() {
  local root="$1" worktree="" line
  while IFS= read -r line; do
    case "$line" in
      worktree\ *) worktree="${line#worktree }" ;;
      "branch refs/heads/dev_local")
        printf '%s\n' "$worktree"
        return 0
        ;;
    esac
  done < <(git -C "$root" worktree list --porcelain)
  return 1
}

oca_gitlink_at() {
  local root="$1" commit="$2"
  if git -C "$root" cat-file -e "$commit:upstream/opencode" 2>/dev/null; then
    git -C "$root" rev-parse "$commit:upstream/opencode"
  fi
}

oca_assert_no_outgoing_gitlink_changes() {
  local root="$1" base="$2" tip="$3" baseline commit selected
  baseline="$(oca_gitlink_at "$root" "$base")"
  while IFS= read -r commit; do
    selected="$(oca_gitlink_at "$root" "$commit")"
    [ "$selected" = "$baseline" ] \
      || oca_fail "Outgoing task history changes upstream/opencode; retain this task worktree."
  done < <(git -C "$root" rev-list "$base..$tip")
}

oca_assert_registered_worktree_branch() {
  local root="$1" task_root="$2" task_branch="$3"
  local actual_root actual_branch common_root common_task worktree="" line found=""
  actual_root="$(git -C "$task_root" rev-parse --path-format=absolute --show-toplevel 2>/dev/null)" \
    || oca_fail "Task path is not a registered Git worktree: $task_root"
  [ "$actual_root" = "$task_root" ] \
    || oca_fail "Task path does not exactly name its worktree root: $task_root"
  actual_branch="$(git -C "$task_root" symbolic-ref --quiet --short HEAD 2>/dev/null)" \
    || oca_fail "Task worktree is not on a branch."
  [ "$actual_branch" = "$task_branch" ] \
    || oca_fail "Task worktree branch does not match the requested cleanup branch."
  common_root="$(oca_common_git_dir "$root")"
  common_task="$(oca_common_git_dir "$task_root")"
  [ "$common_root" = "$common_task" ] \
    || oca_fail "Task worktree does not belong to the protected repository."

  while IFS= read -r line; do
    case "$line" in
      worktree\ *) worktree="${line#worktree }" ;;
      "branch refs/heads/$task_branch")
        if [ "$worktree" = "$task_root" ]; then
          found="yes"
        fi
        ;;
    esac
  done < <(git -C "$root" worktree list --porcelain)
  [ "$found" = "yes" ] \
    || oca_fail "Task path and branch are not registered as the same worktree."
}

oca_assert_no_ignored_artifacts() {
  local root="$1"
  [ -z "$(git -C "$root" status --porcelain=v1 --ignored --untracked-files=all | grep '^!! ')" ] \
    || oca_fail "Task worktree contains ignored artifacts; classify and remove them before cleanup."
}
