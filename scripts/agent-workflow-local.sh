#!/usr/bin/env bash

oca_fail() {
  printf '[agent-workflow:blocked] %s\n' "$1" >&2
  exit 1
}

oca_repo_root() {
  git rev-parse --path-format=absolute --show-toplevel 2>/dev/null \
    || oca_fail "Current directory is not a Git worktree."
}

oca_common_git_dir() {
  git -C "$1" rev-parse --path-format=absolute --git-common-dir
}

oca_assert_no_upstream() {
  local root="$1" branch="$2"
  if git -C "$root" config --get "branch.$branch.remote" >/dev/null 2>&1 \
    || git -C "$root" config --get "branch.$branch.merge" >/dev/null 2>&1; then
    oca_fail "$branch must not have an upstream."
  fi
}

oca_assert_parent_metadata() {
  local root="$1" fetch
  [ -n "$(git -C "$root" config --get remote.origin.url 2>/dev/null || true)" ] \
    || oca_fail "remote.origin.url is required for ordinary read/fetch operations."
  fetch="$(git -C "$root" config --get-all remote.origin.fetch 2>/dev/null || true)"
  [ "$fetch" = '+refs/heads/*:refs/remotes/origin/*' ] \
    || oca_fail "remote.origin.fetch must be the single standard heads refspec."
  if git -C "$root" config --get-all remote.origin.pushurl >/dev/null 2>&1; then
    oca_fail "An explicit remote.origin.pushurl is not allowed for the ordinary agent workflow."
  fi
  oca_assert_no_upstream "$root" dev_local
}

oca_assert_clean() {
  local root="$1"
  [ -z "$(git -C "$root" status --short)" ] \
    || oca_fail "Worktree is not clean: $root"
  [ -z "$(git -C "$root" diff --name-only --diff-filter=U)" ] \
    || oca_fail "Worktree has unresolved conflicts: $root"
}

oca_assert_tracked_clean() {
  local root="$1"
  [ -z "$(git -C "$root" status --short --untracked-files=no --ignore-submodules=untracked)" ] \
    || oca_fail "Worktree has tracked changes: $root"
  [ -z "$(git -C "$root" diff --name-only --diff-filter=U)" ] \
    || oca_fail "Worktree has unresolved conflicts: $root"
}

oca_acquire_lock() {
  local root="$1"
  OCA_LOCAL_INTEGRATION_LOCK="$(oca_common_git_dir "$root")/oca-dev-local.lock"
  mkdir "$OCA_LOCAL_INTEGRATION_LOCK" 2>/dev/null \
    || oca_fail "Local integration/allocation lock is already held; no retry or stale-lock reclamation is permitted."
  trap 'rmdir "$OCA_LOCAL_INTEGRATION_LOCK" 2>/dev/null || true' EXIT
}

oca_find_dev_local_root() {
  local root="$1" worktree="" found="" line
  while IFS= read -r line; do
    case "$line" in
      worktree\ *) worktree="${line#worktree }" ;;
      "branch refs/heads/dev_local")
        [ -z "$found" ] || oca_fail "Multiple registered worktrees claim dev_local."
        found="$worktree"
        ;;
    esac
  done < <(git -C "$root" worktree list --porcelain)
  [ -n "$found" ] || return 1
  printf '%s\n' "$found"
}

oca_assert_registered_worktree_branch() {
  local coordinator="$1" task_root="$2" task_branch="$3"
  local actual_root actual_branch common_root common_task worktree="" line found=""
  actual_root="$(git -C "$task_root" rev-parse --path-format=absolute --show-toplevel 2>/dev/null)" \
    || oca_fail "Task path is not a Git worktree: $task_root"
  [ "$actual_root" = "$task_root" ] \
    || oca_fail "Task path does not exactly name its worktree root: $task_root"
  actual_branch="$(git -C "$task_root" symbolic-ref --quiet --short HEAD 2>/dev/null)" \
    || oca_fail "Task worktree is not on a branch."
  [ "$actual_branch" = "$task_branch" ] \
    || oca_fail "Task worktree branch does not match $task_branch."
  common_root="$(oca_common_git_dir "$coordinator")"
  common_task="$(oca_common_git_dir "$task_root")"
  [ "$common_root" = "$common_task" ] \
    || oca_fail "Task worktree does not belong to the protected repository."

  while IFS= read -r line; do
    case "$line" in
      worktree\ *) worktree="${line#worktree }" ;;
      "branch refs/heads/$task_branch")
        [ "$worktree" = "$task_root" ] && found=yes
        ;;
    esac
  done < <(git -C "$coordinator" worktree list --porcelain)
  [ "$found" = yes ] \
    || oca_fail "Task path and branch are not registered as the same worktree."
}

oca_gitlink_at() {
  local root="$1" commit="$2"
  git -C "$root" ls-tree "$commit" -- upstream/opencode 2>/dev/null \
    | while IFS=$' \t' read -r mode type object path; do
        [ "$mode" = 160000 ] && [ "$type" = commit ] && [ "$path" = upstream/opencode ] \
          && printf '%s\n' "$object"
      done
}

oca_assert_final_gitlink_unchanged() {
  local root="$1" base="$2" tip="$3" baseline selected
  baseline="$(oca_gitlink_at "$root" "$base")"
  selected="$(oca_gitlink_at "$root" "$tip")"
  [ "$selected" = "$baseline" ] \
    || oca_fail "Final upstream/opencode differs from dev_local. Local implementation and commits may continue, but local closeout requires an operator publication/durability handoff."
}

oca_is_known_disposable_artifact() {
  local path="${1%/}"
  case "$path" in
    artifacts|artifacts/*|TestResults|TestResults/*|.vs|.vs/*|.idea|.idea/*|coverage|coverage/*|upstream/opencode/node_modules|upstream/opencode/node_modules/*|upstream/opencode/.bun|upstream/opencode/.bun/*|upstream/opencode/.turbo|upstream/opencode/.turbo/*|upstream/opencode/.cache|upstream/opencode/.cache/*|upstream/opencode/dist|upstream/opencode/dist/*)
      return 0
      ;;
    */bin|*/bin/*|*/obj|*/obj/*)
      return 0
      ;;
  esac
  return 1
}

oca_collect_cleanup_artifacts() {
  local root="$1" prefix="$2" ignore_submodules="$3" entry code path full
  local -a args=(status --porcelain=v1 -z --ignored --untracked-files=normal)
  [ "$ignore_submodules" = yes ] && args+=(--ignore-submodules=all)
  while IFS= read -r -d '' entry; do
    code="${entry:0:2}"
    case "$code" in '??'|'!!') ;; *) continue ;; esac
    path="${entry:3}"
    full="$prefix$path"
    if oca_is_known_disposable_artifact "$full"; then
      OCA_KNOWN_ARTIFACTS+=("$full")
    else
      OCA_UNKNOWN_ARTIFACTS+=("$full")
    fi
  done < <(git -C "$root" "${args[@]}")
}

oca_remove_live_smoke_evidence() {
  local task_root="$1"
  local artifacts="$task_root/artifacts" evidence="$task_root/artifacts/live-smoke"
  [ -e "$evidence" ] || [ -L "$evidence" ] || return 0
  [ ! -L "$artifacts" ] || oca_fail "artifacts is a symbolic link; refusing Live Smoke cleanup."
  git -C "$task_root" check-ignore --quiet -- artifacts/live-smoke \
    || oca_fail "artifacts/live-smoke is not ignored; refusing automatic deletion."
  [ -z "$(git -C "$task_root" ls-files -- artifacts/live-smoke)" ] \
    || oca_fail "Tracked files exist under artifacts/live-smoke."
  if [ -d "$evidence" ] && [ ! -L "$evidence" ]; then
    if find -P "$evidence" -name .git -print -quit | grep -q .; then
      oca_fail "Nested Git metadata blocks Live Smoke cleanup."
    fi
  fi
  rm -rf --one-file-system -- "$evidence"
  if [ -e "$evidence" ] || [ -L "$evidence" ]; then
    oca_fail "artifacts/live-smoke remains after exact-path cleanup."
  fi
}

oca_assert_cleanup_artifacts_safe() {
  local task_root="$1" submodule_root="$2"
  OCA_KNOWN_ARTIFACTS=()
  OCA_UNKNOWN_ARTIFACTS=()
  oca_collect_cleanup_artifacts "$task_root" "" yes
  if [ -n "$submodule_root" ]; then
    oca_collect_cleanup_artifacts "$submodule_root" upstream/opencode/ no
  fi
  if [ "${#OCA_UNKNOWN_ARTIFACTS[@]}" -ne 0 ]; then
    printf '[agent-workflow:blocked] Unknown untracked or ignored artifacts:' >&2
    printf ' %q' "${OCA_UNKNOWN_ARTIFACTS[@]}" >&2
    printf '\n' >&2
    exit 1
  fi
}

oca_assert_submodule_branches_recoverable() {
  local submodule_root="$1" namespace=refs/agent-workflow/origin-heads branch tip proof recoverable
  local -a proof_tips=()
  git -C "$submodule_root" remote get-url origin >/dev/null \
    || oca_fail "Initialized upstream/opencode has no readable origin route."
  git -C "$submodule_root" for-each-ref --format='delete %(refname)' "$namespace" \
    | git -C "$submodule_root" update-ref --stdin
  git -C "$submodule_root" fetch --no-tags origin \
    "+refs/heads/*:$namespace/*" \
    || oca_fail "Unable to refresh read-only upstream branch recoverability proof; retain the task worktree."
  mapfile -t proof_tips < <(git -C "$submodule_root" for-each-ref --format='%(objectname)' "$namespace")
  [ "${#proof_tips[@]}" -gt 0 ] \
    || oca_fail "No fresh upstream branch tips were available for cleanup recoverability proof."
  while IFS=' ' read -r branch tip; do
    [ -n "$branch" ] || continue
    recoverable=no
    for proof in "${proof_tips[@]}"; do
      if git -C "$submodule_root" merge-base --is-ancestor "$tip" "$proof"; then
        recoverable=yes
        break
      fi
    done
    [ "$recoverable" = yes ] \
      || oca_fail "Local upstream branch $branch is not recoverable from freshly fetched remote heads; retain the task worktree."
  done < <(git -C "$submodule_root" for-each-ref --format='%(refname:short) %(objectname)' refs/heads)
}
