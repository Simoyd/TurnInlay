#!/usr/bin/env bash

OCA_GIT_OPERATION_ENTRIES=(
  MERGE_HEAD
  MERGE_AUTOSTASH
  rebase-merge
  rebase-apply
  CHERRY_PICK_HEAD
  sequencer
  REVERT_HEAD
  BISECT_LOG
  BISECT_START
  NOTES_MERGE_PARTIAL
  NOTES_MERGE_REF
  NOTES_MERGE_WORKTREE
)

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

oca_assert_no_git_operation_in_progress() {
  local root="$1" entry path
  for entry in "${OCA_GIT_OPERATION_ENTRIES[@]}"; do
    path="$(git -C "$root" rev-parse --path-format=absolute --git-path "$entry" 2>/dev/null)" \
      || oca_fail "Unable to resolve Git operation state for $root."
    case "$path" in
      /*) ;;
      *) oca_fail "Git returned a non-absolute operation path for $root." ;;
    esac
    if [ -e "$path" ] || [ -L "$path" ]; then
      oca_fail "Repository has Git operation state '$entry'; preserve it for operator resolution: $root"
    fi
  done
}

oca_assert_cleanup_operation_state() {
  local task_root="$1" submodule_root
  submodule_root="$task_root/upstream/opencode"
  oca_assert_no_git_operation_in_progress "$task_root"
  if [ -e "$submodule_root/.git" ] || [ -L "$submodule_root/.git" ]; then
    oca_assert_no_git_operation_in_progress "$submodule_root"
  fi
}

oca_assert_clean() {
  local root="$1"
  [ -z "$(git -C "$root" status --short)" ] \
    || oca_fail "Worktree is not clean: $root"
  [ -z "$(git -C "$root" diff --name-only --diff-filter=U)" ] \
    || oca_fail "Worktree has unresolved conflicts: $root"
  oca_assert_no_git_operation_in_progress "$root"
}

oca_assert_tracked_clean() {
  local root="$1"
  [ -z "$(git -C "$root" status --short --untracked-files=no --ignore-submodules=untracked)" ] \
    || oca_fail "Worktree has tracked changes: $root"
  [ -z "$(git -C "$root" diff --name-only --diff-filter=U)" ] \
    || oca_fail "Worktree has unresolved conflicts: $root"
  oca_assert_no_git_operation_in_progress "$root"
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

oca_dev_local_provenance_key() {
  local branch="$1" field="$2"
  printf 'branch.%s.oca-dev-local-%s\n' "$branch" "$field"
}

oca_clear_dev_local_provenance() {
  local root="$1" branch="$2" field key
  for field in base verified pending-task pending-dev; do
    key="$(oca_dev_local_provenance_key "$branch" "$field")"
    git -C "$root" config --local --unset-all "$key" >/dev/null 2>&1 || true
  done
}

oca_assert_dev_local_provenance_absent() {
  local root="$1" branch="$2" field key
  for field in base verified pending-task pending-dev; do
    key="$(oca_dev_local_provenance_key "$branch" "$field")"
    if git -C "$root" config --local --get-all "$key" >/dev/null 2>&1; then
      oca_fail "Stale dev_local merge provenance remains for $branch."
    fi
  done
}

oca_initialize_dev_local_provenance() {
  local root="$1" branch="$2" base="$3" field key resolved
  resolved="$(git -C "$root" rev-parse "$base^{commit}" 2>/dev/null)" || return 1
  [ "$resolved" = "$base" ] || return 1
  for field in base verified pending-task pending-dev; do
    key="$(oca_dev_local_provenance_key "$branch" "$field")"
    if git -C "$root" config --local --get-all "$key" >/dev/null 2>&1; then
      return 1
    fi
  done
  git -C "$root" config --local \
    "$(oca_dev_local_provenance_key "$branch" base)" "$base" || return 1
  if ! git -C "$root" config --local \
    "$(oca_dev_local_provenance_key "$branch" verified)" "$base"; then
    oca_clear_dev_local_provenance "$root" "$branch"
    return 1
  fi
}

oca_read_required_dev_local_provenance() {
  local root="$1" branch="$2" field="$3" key
  local -a values=()
  key="$(oca_dev_local_provenance_key "$branch" "$field")"
  mapfile -t values < <(git -C "$root" config --local --get-all "$key" 2>/dev/null || true)
  [ "${#values[@]}" -eq 1 ] \
    || oca_fail "Missing or ambiguous $field dev_local merge provenance for $branch."
  [ -n "${values[0]}" ] \
    || oca_fail "Empty $field dev_local merge provenance for $branch."
  printf '%s\n' "${values[0]}"
}

oca_read_optional_dev_local_provenance() {
  local root="$1" branch="$2" field="$3" key
  local -a values=()
  key="$(oca_dev_local_provenance_key "$branch" "$field")"
  mapfile -t values < <(git -C "$root" config --local --get-all "$key" 2>/dev/null || true)
  [ "${#values[@]}" -le 1 ] \
    || oca_fail "Ambiguous $field dev_local merge provenance for $branch."
  [ "${#values[@]}" -eq 0 ] || printf '%s\n' "${values[0]}"
}

oca_assert_exact_commit_identity() {
  local root="$1" value="$2" label="$3" resolved
  resolved="$(git -C "$root" rev-parse "$value^{commit}" 2>/dev/null)" \
    || oca_fail "$label does not name a retained commit."
  [ "$resolved" = "$value" ] \
    || oca_fail "$label is not an exact commit identity."
}

oca_record_pending_dev_local_merge() {
  local root="$1" branch="$2" task_tip="$3" dev_tip="$4" task_key dev_key
  task_key="$(oca_dev_local_provenance_key "$branch" pending-task)"
  dev_key="$(oca_dev_local_provenance_key "$branch" pending-dev)"
  if git -C "$root" config --local --get-all "$task_key" >/dev/null 2>&1 \
    || git -C "$root" config --local --get-all "$dev_key" >/dev/null 2>&1; then
    oca_fail "Pending dev_local merge provenance already exists for $branch."
  fi
  git -C "$root" config --local "$task_key" "$task_tip" \
    || oca_fail "Unable to record the pending task merge parent."
  if ! git -C "$root" config --local "$dev_key" "$dev_tip"; then
    git -C "$root" config --local --unset-all "$task_key" >/dev/null 2>&1 || true
    oca_fail "Unable to record the pending dev_local merge parent."
  fi
}

oca_find_exact_first_parent_merge() {
  local root="$1" tip="$2" expected_task="$3" expected_dev="$4" commit
  local -a parents=()
  while IFS= read -r commit; do
    read -r -a parents <<< "$(git -C "$root" rev-list --parents -n 1 "$commit")"
    if [ "${#parents[@]}" -eq 3 ] \
      && [ "${parents[1]}" = "$expected_task" ] \
      && [ "${parents[2]}" = "$expected_dev" ]; then
      printf '%s\n' "$commit"
      return 0
    fi
  done < <(git -C "$root" rev-list --first-parent "$tip")
  return 1
}

oca_advance_verified_dev_local_merge() {
  local root="$1" branch="$2" dev_tip="$3" field key
  git -C "$root" config --local \
    "$(oca_dev_local_provenance_key "$branch" verified)" "$dev_tip" \
    || oca_fail "Unable to advance verified dev_local merge provenance."
  for field in pending-task pending-dev; do
    key="$(oca_dev_local_provenance_key "$branch" "$field")"
    git -C "$root" config --local --unset-all "$key" >/dev/null 2>&1 || true
    if git -C "$root" config --local --get-all "$key" >/dev/null 2>&1; then
      oca_fail "Unable to clear verified pending dev_local merge provenance."
    fi
  done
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
  local root="$1" prefix="$2" ignore_submodules="$3" entry code path relative full
  local -a args=(status --porcelain=v1 -z --ignored --untracked-files=all)
  [ "$ignore_submodules" = yes ] && args+=(--ignore-submodules=all)
  while IFS= read -r -d '' entry; do
    code="${entry:0:2}"
    case "$code" in '??'|'!!') ;; *) continue ;; esac
    path="${entry:3}"
    relative="${path%/}"
    full="$prefix$relative"
    if oca_is_known_disposable_artifact "$full"; then
      OCA_KNOWN_ARTIFACTS+=("$full")
      OCA_KNOWN_ARTIFACT_ROOTS+=("$root")
      OCA_KNOWN_ARTIFACT_PATHS+=("$relative")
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
  [ ! -L "$evidence" ] || oca_fail "artifacts/live-smoke is a symbolic link; refusing Live Smoke cleanup."
  git -C "$task_root" check-ignore --quiet -- artifacts/live-smoke \
    || oca_fail "artifacts/live-smoke is not ignored; refusing automatic deletion."
  [ -z "$(git -C "$task_root" ls-files -- artifacts/live-smoke)" ] \
    || oca_fail "Tracked files exist under artifacts/live-smoke."
  if [ -d "$evidence" ] && [ ! -L "$evidence" ]; then
    if find -P "$evidence" -mindepth 1 -type l -print -quit | grep -q .; then
      oca_fail "A symbolic link below artifacts/live-smoke blocks Live Smoke cleanup."
    fi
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
  OCA_KNOWN_ARTIFACT_ROOTS=()
  OCA_KNOWN_ARTIFACT_PATHS=()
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

oca_assert_known_cleanup_artifact_safe() {
  local root="$1" relative="$2" display="$3" canonical_root current target parent_physical
  local index
  local -a components=()
  oca_is_known_disposable_artifact "$display" \
    || oca_fail "Cleanup classification changed for $display."
  case "$relative" in
    ''|/*|.|./*|*/.|*/./*|..|../*|*/..|*/../*)
      oca_fail "Unsafe cleanup path was classified: $display"
      ;;
  esac
  canonical_root="$(cd -- "$root" && pwd -P)" \
    || oca_fail "Cleanup root is no longer accessible: $root"
  IFS='/' read -r -a components <<< "$relative"
  current="$canonical_root"
  for ((index = 0; index < ${#components[@]} - 1; index++)); do
    current="$current/${components[index]}"
    [ ! -L "$current" ] \
      || oca_fail "Symbolic-link traversal blocks cleanup of $display."
    [ -d "$current" ] \
      || oca_fail "Cleanup parent is not a directory for $display."
  done
  target="$canonical_root/$relative"
  [ -e "$target" ] || [ -L "$target" ] \
    || oca_fail "Classified cleanup path disappeared before deletion: $display"
  [ ! -L "$target" ] \
    || oca_fail "Symbolic-link cleanup target blocks deletion of $display."
  parent_physical="$(cd -- "${target%/*}" && pwd -P)" \
    || oca_fail "Unable to resolve cleanup parent for $display."
  case "$parent_physical" in
    "$canonical_root"|"$canonical_root"/*) ;;
    *) oca_fail "Cleanup path escapes its worktree: $display" ;;
  esac
  [ -z "$(git -C "$canonical_root" ls-files -- "$relative")" ] \
    || oca_fail "Tracked files block cleanup of $display."
  if [ "$display" = artifacts ] \
    && { [ -e "$canonical_root/artifacts/live-smoke" ] || [ -L "$canonical_root/artifacts/live-smoke" ]; }; then
    oca_fail "Live Smoke evidence reappeared after its dedicated cleanup step."
  fi
  case "$display" in
    artifacts/live-smoke|artifacts/live-smoke/*)
      oca_fail "Live Smoke evidence may only use its dedicated cleanup step."
      ;;
  esac
  if [ -d "$target" ] && [ ! -L "$target" ]; then
    if find -P "$target" -name .git -print -quit | grep -q .; then
      oca_fail "Nested Git metadata blocks cleanup of $display."
    fi
  fi
}

oca_remove_known_cleanup_artifacts() {
  local index root relative display target
  if [ "${#OCA_KNOWN_ARTIFACTS[@]}" -ne "${#OCA_KNOWN_ARTIFACT_ROOTS[@]}" ] \
    || [ "${#OCA_KNOWN_ARTIFACTS[@]}" -ne "${#OCA_KNOWN_ARTIFACT_PATHS[@]}" ]; then
    oca_fail "Cleanup artifact classification state is inconsistent."
  fi
  for ((index = 0; index < ${#OCA_KNOWN_ARTIFACTS[@]}; index++)); do
    oca_assert_known_cleanup_artifact_safe \
      "${OCA_KNOWN_ARTIFACT_ROOTS[index]}" \
      "${OCA_KNOWN_ARTIFACT_PATHS[index]}" \
      "${OCA_KNOWN_ARTIFACTS[index]}"
  done
  for ((index = 0; index < ${#OCA_KNOWN_ARTIFACTS[@]}; index++)); do
    root="$(cd -- "${OCA_KNOWN_ARTIFACT_ROOTS[index]}" && pwd -P)"
    relative="${OCA_KNOWN_ARTIFACT_PATHS[index]}"
    display="${OCA_KNOWN_ARTIFACTS[index]}"
    target="$root/$relative"
    if [ -L "$target" ] || [ ! -d "$target" ]; then
      rm -f -- "$target"
    else
      rm -rf --one-file-system -- "$target"
    fi
    if [ -e "$target" ] || [ -L "$target" ]; then
      oca_fail "Known cleanup artifact remains after exact-path deletion: $display"
    fi
  done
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
