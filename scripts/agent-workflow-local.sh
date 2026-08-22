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
