#!/usr/bin/env bash

OCA_PARENT_ORIGIN_URL=https://github.com/Simoyd/OpenCodeAvalonia.git
OCA_UPSTREAM_ORIGIN_URL=https://github.com/Simoyd/opencode.git
OCA_LOCAL_UPSTREAM_REPOSITORY=OpenCodeAvalonia-upstream-opencode.git
OCA_LOCAL_UPSTREAM_BRANCH=dev_local
OCA_LOCAL_UPSTREAM_REF=refs/heads/dev_local
OCA_LOCAL_UPSTREAM_BOOTSTRAP_STAGING_SUFFIX=.bootstrap-staging
OCA_LOCAL_UPSTREAM_BOOTSTRAP_MARKER=.oca-bootstrap-owner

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
  local -a remotes=() urls=()
  mapfile -t remotes < <(git -C "$root" remote)
  if [ "${#remotes[@]}" -ne 1 ] || [ "${remotes[0]:-}" != origin ]; then
    oca_fail "The parent repository must keep exactly its normal origin remote."
  fi
  mapfile -t urls < <(git -C "$root" config --get-all remote.origin.url 2>/dev/null || true)
  if [ "${#urls[@]}" -ne 1 ] || [ "${urls[0]:-}" != "$OCA_PARENT_ORIGIN_URL" ]; then
    oca_fail "The parent origin must remain $OCA_PARENT_ORIGIN_URL."
  fi
  fetch="$(git -C "$root" config --get-all remote.origin.fetch 2>/dev/null || true)"
  [ "$fetch" = '+refs/heads/*:refs/remotes/origin/*' ] \
    || oca_fail "remote.origin.fetch must be the single standard heads refspec."
  if git -C "$root" config --get-all remote.origin.pushurl >/dev/null 2>&1; then
    oca_fail "An explicit remote.origin.pushurl is not allowed for the ordinary agent workflow."
  fi
  oca_assert_no_upstream "$root" dev_local
}

oca_canonical_worktree_parent() {
  local worktree_parent="$1"
  [ -d "$worktree_parent" ] || oca_fail "Worktree parent does not exist: $worktree_parent"
  (cd -- "$worktree_parent" && pwd -P) \
    || oca_fail "Unable to canonicalize the worktree parent: $worktree_parent"
}

oca_local_upstream_authority_path() {
  local worktree_parent
  worktree_parent="$(oca_canonical_worktree_parent "$1")"
  printf '%s/%s\n' "$worktree_parent" "$OCA_LOCAL_UPSTREAM_REPOSITORY"
}

oca_assert_effective_local_destination() {
  local root="$1" route_kind="$2" route="$3" operation="$4" expected="$5"
  local output
  local -a destinations=()
  case "$operation" in fetch|push) ;; *) oca_fail "Unsupported local transport operation: $operation" ;; esac
  case "$route_kind:$operation" in
    remote:fetch)
      output="$(git -C "$root" remote get-url "$route" 2>/dev/null)" \
        || oca_fail "Unable to resolve the effective fetch destination for remote $route."
      ;;
    remote:push)
      output="$(git -C "$root" remote get-url --push "$route" 2>/dev/null)" \
        || oca_fail "Unable to resolve the effective push destination for remote $route."
      ;;
    url:fetch)
      output="$(git -C "$root" ls-remote --get-url "$route" 2>/dev/null)" \
        || oca_fail "Unable to resolve the effective fetch destination for the local authority path."
      ;;
    *) oca_fail "Unsupported local transport route kind: $route_kind" ;;
  esac
  mapfile -t destinations <<< "$output"
  if [ "${#destinations[@]}" -ne 1 ] || [ "${destinations[0]:-}" != "$expected" ]; then
    oca_fail "Effective $operation destination is not the exact canonical local path $expected."
  fi
}

oca_worktree_parent_from_task_root() {
  local task_root="$1" name parent
  name="${task_root##*/}"
  case "$name" in
    OpenCodeAvalonia-?*) ;;
    *) oca_fail "Task worktree is not an immediate OpenCodeAvalonia task allocation: $task_root" ;;
  esac
  parent="${task_root%/*}"
  oca_canonical_worktree_parent "$parent"
}

oca_assert_upstream_origin_remote() {
  local submodule_root="$1" fetch
  local -a urls=()
  mapfile -t urls < <(git -C "$submodule_root" config --get-all remote.origin.url 2>/dev/null || true)
  if [ "${#urls[@]}" -ne 1 ] || [ "${urls[0]:-}" != "$OCA_UPSTREAM_ORIGIN_URL" ]; then
    oca_fail "upstream/opencode origin must remain $OCA_UPSTREAM_ORIGIN_URL."
  fi
  fetch="$(git -C "$submodule_root" config --get-all remote.origin.fetch 2>/dev/null || true)"
  [ "$fetch" = '+refs/heads/*:refs/remotes/origin/*' ] \
    || oca_fail "upstream/opencode origin must use the single standard heads refspec."
  if git -C "$submodule_root" config --get-all remote.origin.pushurl >/dev/null 2>&1; then
    oca_fail "An explicit upstream/opencode origin pushurl is not allowed."
  fi
}

oca_install_local_upstream_remote() {
  local submodule_root="$1" authority="$2" fetch
  local -a remotes=() local_urls=()
  oca_assert_upstream_origin_remote "$submodule_root"
  mapfile -t remotes < <(git -C "$submodule_root" remote)
  case " ${remotes[*]} " in
    *' local '*)
      if [ "${#remotes[@]}" -ne 2 ] \
        || [ "${remotes[0]:-}" != local ] \
        || [ "${remotes[1]:-}" != origin ]; then
        oca_fail "Existing upstream/opencode remotes are malformed; refusing to repair them implicitly."
      fi
      mapfile -t local_urls < <(git -C "$submodule_root" config --get-all remote.local.url 2>/dev/null || true)
      if [ "${#local_urls[@]}" -ne 1 ] || [ "${local_urls[0]:-}" != "$authority" ]; then
        oca_fail "Existing upstream/opencode local remote does not name the canonical authority."
      fi
      ;;
    *)
      if [ "${#remotes[@]}" -ne 1 ] || [ "${remotes[0]:-}" != origin ]; then
        oca_fail "Only an exact origin remote may exist before local authority activation."
      fi
      git -C "$submodule_root" remote add local "$authority" \
        || oca_fail "Unable to install the canonical upstream/opencode local remote."
      ;;
  esac
  mapfile -t remotes < <(git -C "$submodule_root" remote)
  if [ "${#remotes[@]}" -ne 2 ] \
    || [ "${remotes[0]:-}" != local ] \
    || [ "${remotes[1]:-}" != origin ]; then
    oca_fail "Initialized upstream/opencode must have exactly local and origin remotes."
  fi
  fetch="$(git -C "$submodule_root" config --get-all remote.local.fetch 2>/dev/null || true)"
  [ "$fetch" = '+refs/heads/*:refs/remotes/local/*' ] \
    || oca_fail "upstream/opencode local must use the single standard heads refspec."
  if git -C "$submodule_root" config --get-all remote.local.pushurl >/dev/null 2>&1; then
    oca_fail "The canonical upstream/opencode local remote must not override its filesystem push destination."
  fi
  if git -C "$submodule_root" config --get-all remote.local.push >/dev/null 2>&1 \
    || [ "$(git -C "$submodule_root" config --bool remote.local.mirror 2>/dev/null || true)" = true ]; then
    oca_fail "The canonical upstream/opencode local remote must not configure implicit or mirror pushes."
  fi
}

oca_assert_upstream_remote_shape() {
  local submodule_root="$1" authority="$2"
  local -a remotes=() urls=()
  oca_assert_upstream_origin_remote "$submodule_root"
  mapfile -t remotes < <(git -C "$submodule_root" remote)
  if [ "${#remotes[@]}" -ne 2 ] \
    || [ "${remotes[0]:-}" != local ] \
    || [ "${remotes[1]:-}" != origin ]; then
    oca_fail "Initialized upstream/opencode must have exactly local and origin remotes."
  fi
  mapfile -t urls < <(git -C "$submodule_root" config --get-all remote.local.url 2>/dev/null || true)
  if [ "${#urls[@]}" -ne 1 ] || [ "${urls[0]:-}" != "$authority" ]; then
    oca_fail "upstream/opencode local does not name the canonical filesystem authority."
  fi
  [ "$(git -C "$submodule_root" config --get-all remote.local.fetch 2>/dev/null || true)" = '+refs/heads/*:refs/remotes/local/*' ] \
    || oca_fail "upstream/opencode local must use the single standard heads refspec."
  if git -C "$submodule_root" config --get-all remote.local.pushurl >/dev/null 2>&1; then
    oca_fail "The canonical upstream/opencode local remote must not override its filesystem push destination."
  fi
  if git -C "$submodule_root" config --get-all remote.local.push >/dev/null 2>&1 \
    || [ "$(git -C "$submodule_root" config --bool remote.local.mirror 2>/dev/null || true)" = true ]; then
    oca_fail "The canonical upstream/opencode local remote must not configure implicit or mirror pushes."
  fi
}

oca_assert_local_upstream_authority() {
  local authority="$1" required_commit="${2:-}" actual tip
  local -a remotes=() refs=() worktree_paths=()
  if [ ! -d "$authority" ] || [ -L "$authority" ]; then
    oca_fail "Canonical local upstream authority is missing, not a directory, or a symbolic link: $authority"
  fi
  [ "$(git -C "$authority" rev-parse --is-bare-repository 2>/dev/null || true)" = true ] \
    || oca_fail "Canonical local upstream authority is not a bare Git repository: $authority"
  actual="$(git -C "$authority" rev-parse --path-format=absolute --absolute-git-dir 2>/dev/null)" \
    || oca_fail "Unable to resolve the canonical local upstream authority."
  [ "$actual" = "$authority" ] \
    || oca_fail "Local upstream authority resolves to the wrong path: $actual"
  mapfile -t remotes < <(git -C "$authority" remote)
  [ "${#remotes[@]}" -eq 0 ] \
    || oca_fail "The permanent bare upstream authority must not configure any remote."
  while IFS= read -r line; do
    case "$line" in worktree\ *) worktree_paths+=("${line#worktree }") ;; esac
  done < <(git -C "$authority" worktree list --porcelain)
  if [ "${#worktree_paths[@]}" -ne 1 ] || [ "${worktree_paths[0]:-}" != "$authority" ]; then
    oca_fail "The permanent bare upstream authority must not own task or linked worktrees."
  fi
  [ "$(git -C "$authority" config --bool receive.denyDeletes 2>/dev/null || true)" = true ] \
    || oca_fail "The permanent bare upstream authority must reject ref deletion."
  [ "$(git -C "$authority" config --bool receive.denyNonFastForwards 2>/dev/null || true)" = true ] \
    || oca_fail "The permanent bare upstream authority must reject non-fast-forward updates."
  [ "$(git -C "$authority" symbolic-ref -q HEAD 2>/dev/null || true)" = "$OCA_LOCAL_UPSTREAM_REF" ] \
    || oca_fail "The permanent bare upstream authority HEAD must select $OCA_LOCAL_UPSTREAM_REF."
  oca_assert_no_upstream "$authority" "$OCA_LOCAL_UPSTREAM_BRANCH"
  mapfile -t refs < <(git -C "$authority" for-each-ref --format='%(refname)')
  if [ "${#refs[@]}" -ne 1 ] || [ "${refs[0]:-}" != "$OCA_LOCAL_UPSTREAM_REF" ]; then
    oca_fail "The permanent bare upstream authority must contain only $OCA_LOCAL_UPSTREAM_REF."
  fi
  tip="$(git -C "$authority" rev-parse "$OCA_LOCAL_UPSTREAM_REF^{commit}" 2>/dev/null)" \
    || oca_fail "The permanent bare upstream authority has no valid dev_local commit."
  if [ -n "$required_commit" ]; then
    oca_assert_exact_commit_identity "$authority" "$required_commit" "Required upstream commit"
    git -C "$authority" merge-base --is-ancestor "$required_commit" "$tip" \
      || oca_fail "Permanent upstream dev_local does not contain required commit $required_commit."
  fi
}

oca_assert_local_upstream_contains() {
  local authority="$1" commit="$2" tip
  tip="$(git -C "$authority" rev-parse "$OCA_LOCAL_UPSTREAM_REF^{commit}" 2>/dev/null)" \
    || oca_fail "Unable to read permanent upstream dev_local."
  oca_assert_exact_commit_identity "$authority" "$commit" "Required upstream commit"
  git -C "$authority" merge-base --is-ancestor "$commit" "$tip" \
    || oca_fail "Permanent upstream dev_local does not contain required commit $commit."
}

oca_bootstrap_marker_matches() {
  local marker="$1" authority="$2"
  [ -f "$marker" ] \
    && [ ! -L "$marker" ] \
    && cmp -s -- "$marker" <(printf '%s\n' "$authority")
}

oca_remove_owned_bootstrap_staging() {
  local staging="$1" authority="$2" marker
  marker="$staging/$OCA_LOCAL_UPSTREAM_BOOTSTRAP_MARKER"
  if [ ! -d "$staging" ] || [ -L "$staging" ]; then
    oca_fail "Owned bootstrap staging path changed shape; retain it for operator inspection: $staging"
  fi
  if ! oca_bootstrap_marker_matches "$marker" "$authority"; then
    oca_fail "Bootstrap staging ownership cannot be proven; retain it for operator inspection: $staging"
  fi
  rm -rf --one-file-system -- "$staging"
  if [ -e "$staging" ] || [ -L "$staging" ]; then
    oca_fail "Owned bootstrap staging path remains after exact-path cleanup: $staging"
  fi
}

oca_remove_placed_bootstrap_marker() {
  local authority="$1" marker
  marker="$authority/$OCA_LOCAL_UPSTREAM_BOOTSTRAP_MARKER"
  [ -e "$marker" ] || [ -L "$marker" ] || return 0
  if ! oca_bootstrap_marker_matches "$marker" "$authority"; then
    oca_fail "Permanent upstream authority contains an ambiguous bootstrap marker."
  fi
  rm -f -- "$marker" \
    || oca_fail "Unable to remove the completed bootstrap ownership marker."
}

oca_bootstrap_local_upstream_authority() {
  local submodule_root="$1" authority="$2" selected="$3" local_tip marker staging
  oca_assert_upstream_origin_remote "$submodule_root"
  oca_assert_exact_commit_identity "$submodule_root" "$selected" "Protected-root selected upstream commit"
  if [ ! -e "$authority" ] && [ ! -L "$authority" ]; then
    staging="$authority$OCA_LOCAL_UPSTREAM_BOOTSTRAP_STAGING_SUFFIX"
    marker="$staging/$OCA_LOCAL_UPSTREAM_BOOTSTRAP_MARKER"
    if [ -e "$staging" ] || [ -L "$staging" ]; then
      oca_remove_owned_bootstrap_staging "$staging" "$authority"
    fi
    mkdir "$staging" \
      || oca_fail "Unable to create the exact bootstrap staging sibling."
    if ! printf '%s\n' "$authority" > "$marker"; then
      rmdir "$staging" 2>/dev/null \
        || oca_fail "Bootstrap marker creation failed and the exact staging directory could not be removed."
      oca_fail "Unable to record ownership of the bootstrap staging sibling."
    fi
    if ! (
      git init --bare --initial-branch="$OCA_LOCAL_UPSTREAM_BRANCH" "$staging" \
        && git -C "$staging" config receive.denyDeletes true \
        && git -C "$staging" config receive.denyNonFastForwards true \
        && git -C "$staging" symbolic-ref HEAD "$OCA_LOCAL_UPSTREAM_REF" \
        && oca_assert_effective_local_destination "$staging" url "$submodule_root" fetch "$submodule_root" \
        && git -C "$staging" -c protocol.file.allow=always \
          fetch --no-tags "$submodule_root" "$selected:$OCA_LOCAL_UPSTREAM_REF" \
        && oca_assert_local_upstream_authority "$staging" "$selected"
    ); then
      oca_remove_owned_bootstrap_staging "$staging" "$authority"
      oca_fail "Unable to construct and seed the permanent upstream authority in owned staging."
    fi
    if ! mv -T -- "$staging" "$authority"; then
      oca_remove_owned_bootstrap_staging "$staging" "$authority"
      oca_fail "Unable to atomically place the completed permanent upstream authority."
    fi
    oca_remove_placed_bootstrap_marker "$authority"
    oca_assert_local_upstream_authority "$authority" "$selected"
    oca_install_local_upstream_remote "$submodule_root" "$authority"
    return 0
  fi
  oca_assert_local_upstream_authority "$authority"
  oca_remove_placed_bootstrap_marker "$authority"
  oca_install_local_upstream_remote "$submodule_root" "$authority"
  local_tip="$(git -C "$authority" rev-parse "$OCA_LOCAL_UPSTREAM_REF^{commit}")"
  if git -C "$submodule_root" merge-base --is-ancestor "$local_tip" "$selected"; then
    oca_assert_effective_local_destination "$submodule_root" remote local push "$authority"
    git -C "$submodule_root" -c push.followTags=false -c remote.local.mirror=false \
      push local "$selected:$OCA_LOCAL_UPSTREAM_REF" \
      || oca_fail "Unable to fast-forward permanent upstream dev_local through exact filesystem remote local."
  elif ! git -C "$submodule_root" merge-base --is-ancestor "$selected" "$local_tip"; then
    oca_fail "Protected-root selected upstream history diverges from permanent upstream dev_local."
  fi
  oca_assert_local_upstream_authority "$authority" "$selected"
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

oca_bounded_phase_status() {
  local phase="$1" deadline="$2" status="$3"
  printf '[agent-workflow:bounded-phase] phase=%s deadline=%ss status=%s\n' \
    "$phase" "$deadline" "$status" >&2 || true
}

oca_run_bounded_phase() {
  local phase="$1" deadline timeout_path version status
  shift
  case "$phase" in
    cleanup-preflight) deadline=600 ;;
    cleanup-artifacts) deadline=900 ;;
    *) oca_fail "Unsupported bounded workflow phase: $phase" ;;
  esac
  oca_bounded_phase_status "$phase" "$deadline" started
  timeout_path="$(type -P timeout 2>/dev/null || true)"
  if [ -z "$timeout_path" ] || [ ! -x "$timeout_path" ]; then
    oca_bounded_phase_status "$phase" "$deadline" failed
    oca_fail "GNU timeout is required for bounded workflow phase $phase."
  fi
  version="$("$timeout_path" --version 2>/dev/null || true)"
  case "$version" in
    *'GNU coreutils'*) ;;
    *)
      oca_bounded_phase_status "$phase" "$deadline" failed
      oca_fail "GNU timeout is required for bounded workflow phase $phase."
      ;;
  esac
  if "$timeout_path" --signal=TERM --kill-after=15s "${deadline}s" "$@"; then
    oca_bounded_phase_status "$phase" "$deadline" passed
    return 0
  else
    status=$?
  fi
  if [ "$status" -eq 124 ] || [ "$status" -eq 137 ]; then
    oca_bounded_phase_status "$phase" "$deadline" timed-out
    oca_fail "Bounded workflow phase $phase timed out after ${deadline}s; no retry is permitted."
  fi
  oca_bounded_phase_status "$phase" "$deadline" failed
  oca_fail "Bounded workflow phase $phase failed with status $status; no retry is permitted."
}

oca_assert_clean() {
  local root="$1" worktree_status conflicts
  if worktree_status="$(git -C "$root" status --short)"; then
    :
  else
    oca_fail "Unable to inspect full worktree status: $root"
  fi
  [ -z "$worktree_status" ] \
    || oca_fail "Worktree is not clean: $root"
  if conflicts="$(git -C "$root" diff --name-only --diff-filter=U)"; then
    :
  else
    oca_fail "Unable to inspect unresolved conflicts: $root"
  fi
  [ -z "$conflicts" ] \
    || oca_fail "Worktree has unresolved conflicts: $root"
  oca_assert_no_git_operation_in_progress "$root"
}

oca_assert_tracked_clean() {
  local root="$1" tracked_status conflicts
  if tracked_status="$(git -C "$root" status --short --untracked-files=no --ignore-submodules=untracked)"; then
    :
  else
    oca_fail "Unable to inspect tracked worktree status: $root"
  fi
  [ -z "$tracked_status" ] \
    || oca_fail "Worktree has tracked changes: $root"
  if conflicts="$(git -C "$root" diff --name-only --diff-filter=U)"; then
    :
  else
    oca_fail "Unable to inspect unresolved conflicts: $root"
  fi
  [ -z "$conflicts" ] \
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
  local root="$1" branch="$2" task_tip="$3" dev_tip="$4" verified
  verified="$(oca_read_required_dev_local_provenance "$root" "$branch" verified)"
  oca_commit_dev_local_provenance_transaction \
    "$root" "$branch" "$verified" '' '' "$verified" "$task_tip" "$dev_tip" \
    "record pending dev_local merge provenance"
}

oca_replace_pending_dev_local_merge() {
  local root="$1" branch="$2" old_task="$3" old_dev="$4" new_task="$5" new_dev="$6" verified
  verified="$(oca_read_required_dev_local_provenance "$root" "$branch" verified)"
  oca_commit_dev_local_provenance_transaction \
    "$root" "$branch" "$verified" "$old_task" "$old_dev" \
    "$verified" "$new_task" "$new_dev" \
    "replace authenticated pending dev_local merge provenance"
}

oca_complete_dev_local_merge() {
  local root="$1" branch="$2" old_verified="$3" pending_task="$4" pending_dev="$5" new_verified="$6"
  oca_commit_dev_local_provenance_transaction \
    "$root" "$branch" "$old_verified" "$pending_task" "$pending_dev" \
    "$new_verified" '' '' "complete dev_local merge provenance"
}

oca_commit_dev_local_provenance_transaction() {
  local root="$1" branch="$2"
  local expected_verified="$3" expected_task="$4" expected_dev="$5"
  local next_verified="$6" next_task="$7" next_dev="$8" label="$9"
  local config lock key status value
  local -a values=()

  config="$(git -C "$root" rev-parse --path-format=absolute --git-path config 2>/dev/null)" \
    || oca_fail "Unable to resolve local Git config while attempting to $label."
  case "$config" in /*) ;; *) oca_fail "Git returned a non-absolute local config path while attempting to $label." ;; esac
  if [ ! -f "$config" ] || [ -L "$config" ]; then
    oca_fail "Local Git config is missing, not regular, or linked while attempting to $label."
  fi
  lock="$config.lock"
  if ! (set -o noclobber; : > "$lock") 2>/dev/null; then
    oca_fail "Local Git config is locked; unable to $label without a provenance transaction."
  fi
  if ! chmod --reference="$config" "$lock" || ! cat -- "$config" > "$lock"; then
    rm -f -- "$lock"
    oca_fail "Unable to stage local Git config while attempting to $label."
  fi

  for value in \
    "verified:$expected_verified" \
    "pending-task:$expected_task" \
    "pending-dev:$expected_dev"; do
    key="$(oca_dev_local_provenance_key "$branch" "${value%%:*}")"
    mapfile -t values < <(git config --file "$lock" --get-all "$key" 2>/dev/null || true)
    if [ -z "${value#*:}" ]; then
      if [ "${#values[@]}" -ne 0 ]; then
        rm -f -- "$lock"
        oca_fail "Persistent dev_local provenance changed before attempting to $label."
      fi
    elif [ "${#values[@]}" -ne 1 ] || [ "${values[0]}" != "${value#*:}" ]; then
      rm -f -- "$lock"
      oca_fail "Persistent dev_local provenance changed before attempting to $label."
    fi
  done

  for value in \
    "verified:$next_verified" \
    "pending-task:$next_task" \
    "pending-dev:$next_dev"; do
    key="$(oca_dev_local_provenance_key "$branch" "${value%%:*}")"
    if [ -n "${value#*:}" ]; then
      if ! git config --file "$lock" --replace-all "$key" "${value#*:}"; then
        rm -f -- "$lock"
        oca_fail "Unable to $label; the prior complete provenance remains authoritative."
      fi
    else
      status=0
      git config --file "$lock" --unset-all "$key" || status=$?
      if [ "$status" -ne 0 ] && [ "$status" -ne 5 ]; then
        rm -f -- "$lock"
        oca_fail "Unable to $label; the prior complete provenance remains authoritative."
      fi
    fi
  done

  for value in \
    "verified:$next_verified" \
    "pending-task:$next_task" \
    "pending-dev:$next_dev"; do
    key="$(oca_dev_local_provenance_key "$branch" "${value%%:*}")"
    mapfile -t values < <(git config --file "$lock" --get-all "$key" 2>/dev/null || true)
    if [ -z "${value#*:}" ]; then
      if [ "${#values[@]}" -ne 0 ]; then
        rm -f -- "$lock"
        oca_fail "Staged dev_local provenance is incomplete while attempting to $label."
      fi
    elif [ "${#values[@]}" -ne 1 ] || [ "${values[0]}" != "${value#*:}" ]; then
      rm -f -- "$lock"
      oca_fail "Staged dev_local provenance is incomplete while attempting to $label."
    fi
  done
  if ! mv -f -- "$lock" "$config"; then
    rm -f -- "$lock"
    oca_fail "Unable to atomically install local Git config while attempting to $label; the prior complete provenance remains authoritative."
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

oca_gitlink_at() {
  local root="$1" commit="$2"
  git -C "$root" ls-tree "$commit" -- upstream/opencode 2>/dev/null \
    | while IFS=$' \t' read -r mode type object path; do
        [ "$mode" = 160000 ] && [ "$type" = commit ] && [ "$path" = upstream/opencode ] \
          && printf '%s\n' "$object"
      done
}

oca_collect_changed_outgoing_gitlinks() {
  local root="$1" base="$2" tip="$3" output_name="$4" baseline commit selected commits
  local -n output="$output_name"
  local -A seen=()
  output=()
  baseline="$(oca_gitlink_at "$root" "$base")"
  [ -n "$baseline" ] || oca_fail "Outgoing-history base does not select upstream/opencode."
  commits="$(git -C "$root" rev-list --reverse "$base..$tip")" \
    || oca_fail "Unable to enumerate complete outgoing parent history; partial output was rejected."
  while IFS= read -r commit; do
    [ -n "$commit" ] || continue
    selected="$(oca_gitlink_at "$root" "$commit")"
    [ -n "$selected" ] \
      || oca_fail "Outgoing parent commit $commit removes or malforms upstream/opencode."
    if [ "$selected" != "$baseline" ] && [ -z "${seen[$selected]+present}" ]; then
      seen[$selected]=yes
      output+=("$selected")
    fi
  done <<< "$commits"
}

oca_preceding_gitlink_for_final_transition() {
  local root="$1" base="$2" tip="$3" final="$4" commit selected
  while IFS= read -r commit; do
    [ -n "$commit" ] || continue
    selected="$(oca_gitlink_at "$root" "$commit")"
    [ -n "$selected" ] \
      || oca_fail "First-parent task commit $commit removes or malforms upstream/opencode."
    if [ "$selected" != "$final" ]; then
      printf '%s\n' "$selected"
      return 0
    fi
  done < <(git -C "$root" rev-list --first-parent "$base..$tip")
  selected="$(oca_gitlink_at "$root" "$base")"
  [ -n "$selected" ] \
    || oca_fail "Outgoing-history base does not select upstream/opencode."
  if [ "$selected" != "$final" ]; then
    printf '%s\n' "$selected"
    return 0
  fi
  return 1
}

oca_assert_exact_final_upstream_divergence_merge() {
  local submodule_root="$1" final="$2" preceding="$3" authority_tip="$4"
  local -a parents=()
  if git -C "$submodule_root" merge-base --is-ancestor "$preceding" "$authority_tip" \
    || git -C "$submodule_root" merge-base --is-ancestor "$authority_tip" "$preceding"; then
    return 0
  fi
  read -r -a parents <<< "$(git -C "$submodule_root" rev-list --parents -n 1 "$final")"
  if [ "${#parents[@]}" -ne 3 ] \
    || [ "${parents[1]:-}" != "$preceding" ] \
    || [ "${parents[2]:-}" != "$authority_tip" ]; then
    oca_fail "Final upstream gitlink must be the exact two-parent divergence merge with the immediately preceding task gitlink first and frozen permanent upstream dev_local second."
  fi
}

oca_initialize_task_upstream_submodule() {
  local task_root="$1" authority="$2" selected="$3"
  local submodule_root="$task_root/upstream/opencode"
  oca_assert_local_upstream_authority "$authority" "$selected"
  oca_assert_effective_local_destination "$task_root" url "$authority" fetch "$authority"
  git -C "$task_root" \
    -c protocol.file.allow=always \
    -c "submodule.upstream/opencode.url=$authority" \
    submodule update --init --no-fetch -- upstream/opencode \
    || oca_fail "Task worktree exists, but upstream/opencode could not initialize from the local authority."
  [ -e "$submodule_root/.git" ] \
    || oca_fail "Task upstream/opencode did not initialize as a Git worktree."
  git -C "$submodule_root" remote set-url origin "$OCA_UPSTREAM_ORIGIN_URL" \
    || oca_fail "Unable to restore the portable upstream/opencode origin after local initialization."
  git -C "$submodule_root" config --replace-all remote.origin.fetch '+refs/heads/*:refs/remotes/origin/*'
  git -C "$submodule_root" config --unset-all remote.origin.pushurl >/dev/null 2>&1 || true
  oca_install_local_upstream_remote "$submodule_root" "$authority"
  [ "$(git -C "$submodule_root" rev-parse HEAD)" = "$selected" ] \
    || oca_fail "Task upstream/opencode did not select the exact parent gitlink."
  if git -C "$submodule_root" symbolic-ref -q HEAD >/dev/null 2>&1; then
    oca_fail "Task upstream/opencode must remain detached at the parent gitlink."
  fi
  oca_assert_clean "$submodule_root"
  oca_assert_clean "$task_root"
}

oca_classify_task_allocation_registration() {
  local coordinator="$1" task_root="$2" task_branch="$3" worktree="" line
  local target_records=0 branch_records=0 exact_records=0
  while IFS= read -r line; do
    case "$line" in
      worktree\ *)
        worktree="${line#worktree }"
        [ "$worktree" != "$task_root" ] || target_records=$((target_records + 1))
        ;;
      "branch refs/heads/$task_branch")
        branch_records=$((branch_records + 1))
        [ "$worktree" != "$task_root" ] || exact_records=$((exact_records + 1))
        ;;
    esac
  done < <(git -C "$coordinator" worktree list --porcelain)
  if [ "$target_records" -eq 0 ] && [ "$branch_records" -eq 0 ]; then
    printf 'none\n'
    return 0
  fi
  if [ "$target_records" -eq 1 ] \
    && [ "$branch_records" -eq 1 ] \
    && [ "$exact_records" -eq 1 ]; then
    printf 'exact\n'
    return 0
  fi
  oca_fail "Failed allocation has ambiguous worktree registration or its branch is registered elsewhere; retain all state."
}

oca_rollback_partial_task_allocation() {
  local coordinator="$1" task_root="$2" task_branch="$3" base="$4"
  local parent expected actual_root common_coordinator common_task registration nested_git_match
  parent="${task_root%/*}"
  expected="$parent/OpenCodeAvalonia-${task_branch#ai/}"
  [ "$task_root" = "$expected" ] \
    || oca_fail "Failed allocation target is not the exact helper-owned task path; retain it."
  [ "$(oca_canonical_worktree_parent "$parent")" = "$parent" ] \
    || oca_fail "Failed allocation target parent is not canonical; retain it."
  registration="$(oca_classify_task_allocation_registration "$coordinator" "$task_root" "$task_branch")"
  [ "$registration" = none ] \
    || oca_fail "Pre-registration rollback cannot remove a registered worktree."
  oca_assert_dev_local_provenance_absent "$coordinator" "$task_branch"
  oca_assert_no_git_operation_in_progress "$coordinator"
  if git -C "$coordinator" show-ref --verify --quiet "refs/heads/$task_branch"; then
    [ "$(git -C "$coordinator" rev-parse "refs/heads/$task_branch^{commit}" 2>/dev/null)" = "$base" ] \
      || oca_fail "Failed allocation branch moved; retain all transaction state for operator inspection."
  fi

  if [ -e "$task_root" ] || [ -L "$task_root" ]; then
    if [ ! -d "$task_root" ] || [ -L "$task_root" ]; then
      oca_fail "Failed allocation target changed shape; retain it for operator inspection: $task_root"
    fi
    if [ -e "$task_root/.git" ] || [ -L "$task_root/.git" ]; then
      if [ ! -f "$task_root/.git" ] || [ -L "$task_root/.git" ]; then
        oca_fail "Failed allocation contains an unattributed nested Git identity; retain it: $task_root"
      fi
      actual_root="$(git -C "$task_root" rev-parse --path-format=absolute --show-toplevel 2>/dev/null)" \
        || oca_fail "Failed allocation Git identity cannot be attributed; retain it: $task_root"
      [ "$actual_root" = "$task_root" ] \
        || oca_fail "Failed allocation Git identity resolves outside its exact target; retain it."
      common_coordinator="$(oca_common_git_dir "$coordinator")"
      common_task="$(oca_common_git_dir "$task_root")"
      [ "$common_task" = "$common_coordinator" ] \
        || oca_fail "Failed allocation Git identity does not belong to the coordinator; retain it."
      [ "$(git -C "$task_root" branch --show-current 2>/dev/null)" = "$task_branch" ] \
        || oca_fail "Failed allocation Git identity does not select the exact task branch; retain it."
      [ "$(git -C "$task_root" rev-parse HEAD 2>/dev/null)" = "$base" ] \
        || oca_fail "Failed allocation worktree HEAD moved; retain it for operator inspection."
      oca_assert_no_git_operation_in_progress "$task_root"
      git -C "$coordinator" worktree remove --force "$task_root" \
        || oca_fail "Git could not remove the attributed partial worktree; retain its target and branch."
    else
      if nested_git_match="$(find -P "$task_root" -mindepth 1 -name .git -print -quit)"; then
        :
      else
        oca_fail "Unable to inspect nested Git metadata in failed allocation target; retain it: $task_root"
      fi
      [ -z "$nested_git_match" ] \
        || oca_fail "Failed allocation contains an unattributed nested Git identity; retain it: $task_root"
      rm -rf --one-file-system -- "$task_root"
    fi
  fi
  if [ -e "$task_root" ] || [ -L "$task_root" ]; then
    oca_fail "Failed allocation target remains after exact transaction rollback: $task_root"
  fi
  registration="$(oca_classify_task_allocation_registration "$coordinator" "$task_root" "$task_branch")"
  [ "$registration" = none ] \
    || oca_fail "Failed allocation registration appeared during rollback; retain its branch."
  if git -C "$coordinator" show-ref --verify --quiet "refs/heads/$task_branch"; then
    [ "$(git -C "$coordinator" rev-parse "refs/heads/$task_branch^{commit}" 2>/dev/null)" = "$base" ] \
      || oca_fail "Failed allocation branch moved; retain it for operator inspection."
    git -C "$coordinator" branch -D "$task_branch" \
      || oca_fail "Unable to delete the exact branch created by the failed allocation."
  fi
  if git -C "$coordinator" show-ref --verify --quiet "refs/heads/$task_branch"; then
    oca_fail "Failed allocation branch remains after exact transaction rollback."
  fi
  oca_assert_dev_local_provenance_absent "$coordinator" "$task_branch"
}

oca_task_hook_scope() {
  local task="$1" admin common
  admin="$(git -C "$task" rev-parse --absolute-git-dir)" || return 1
  common="$(oca_common_git_dir "$task")" || return 1
  # Git retains the admin ID on worktree moves. The exact include belongs
  # to that ID even if its target file is missing.
  [ "$admin" = "$common/worktrees/${admin##*/}" ] || return 1
  [[ "${admin##*/}" =~ ^OpenCodeAvalonia-[a-z0-9-]+$ ]] || return 0
  if git -C "$task" config --local --fixed-value --get \
      "includeIf.gitdir:./worktrees/${admin##*/}.path" "worktrees/${admin##*/}/oca-privacy/config" >/dev/null; then
    printf '%s\n' "$admin"
  else
    [ "$?" -eq 1 ]
  fi
}

oca_release_task_hooks() {
  local root="$1" admin="$2" id="${2##*/}"
  [ -n "$admin" ] || return 0
  [ ! -e "$admin" ] && [ ! -L "$admin" ] || oca_fail "Task Git metadata remains; retain the hook include."
  git -C "$root" config --local --fixed-value --unset-all \
    "includeIf.gitdir:./worktrees/$id.path" "worktrees/$id/oca-privacy/config" \
    || oca_fail "Unable to clear the removed task's privacy hook include."
}

oca_rollback_created_task_allocation() {
  local coordinator="$1" task_root="$2" task_branch="$3" base="$4" submodule_root hook_scope
  oca_assert_registered_worktree_branch "$coordinator" "$task_root" "$task_branch"
  hook_scope="$(oca_task_hook_scope "$task_root")" || oca_fail "Unable to verify task hook scope before rollback."
  [ "$(git -C "$task_root" rev-parse "refs/heads/$task_branch^{commit}" 2>/dev/null)" = "$base" ] \
    || oca_fail "Created task branch moved during failed allocation; retain it for operator inspection."
  [ "$(git -C "$task_root" rev-parse HEAD 2>/dev/null)" = "$base" ] \
    || oca_fail "Created task worktree HEAD moved during failed allocation; retain it for operator inspection."
  submodule_root="$task_root/upstream/opencode"
  if [ -L "$submodule_root/.git" ]; then
    oca_fail "Failed allocation contains a linked upstream/opencode Git identity; retain the allocation."
  fi
  if [ -e "$submodule_root/.git" ] && [ ! -f "$submodule_root/.git" ]; then
    oca_fail "Failed allocation contains an unexpected upstream/opencode Git identity shape; retain the allocation."
  fi
  oca_assert_no_git_operation_in_progress "$task_root"
  if [ -e "$submodule_root/.git" ]; then
    oca_assert_no_git_operation_in_progress "$submodule_root"
    git -C "$task_root" submodule deinit -f -- upstream/opencode \
      || oca_fail "Failed allocation owns the initialized submodule, but exact deinitialization failed; retain the allocation."
  fi
  git -C "$coordinator" worktree remove --force "$task_root" \
    || oca_fail "Unable to remove the exact worktree created by the failed allocation; retain its branch and provenance."
  if [ -e "$task_root" ] || [ -L "$task_root" ]; then
    oca_fail "Failed allocation worktree path remains after exact Git-managed rollback."
  fi
  if git -C "$coordinator" worktree list --porcelain | grep -Fqx "worktree $task_root"; then
    oca_fail "Failed allocation worktree registration remains after exact Git-managed rollback."
  fi
  oca_release_task_hooks "$coordinator" "$hook_scope"
  oca_clear_dev_local_provenance "$coordinator" "$task_branch"
  oca_assert_dev_local_provenance_absent "$coordinator" "$task_branch"
  [ "$(git -C "$coordinator" rev-parse "refs/heads/$task_branch^{commit}" 2>/dev/null)" = "$base" ] \
    || oca_fail "Failed allocation branch identity changed before branch rollback."
  git -C "$coordinator" branch -D "$task_branch" \
    || oca_fail "Unable to delete the exact branch created by the failed allocation."
  if git -C "$coordinator" show-ref --verify --quiet "refs/heads/$task_branch"; then
    oca_fail "Failed allocation branch remains after exact rollback."
  fi
}

oca_assert_upstream_task_branch() {
  local submodule_root="$1" branch
  branch="$(git -C "$submodule_root" symbolic-ref --quiet --short HEAD 2>/dev/null)" \
    || oca_fail "Changed upstream source requires a checked-out upstream task branch."
  [ "$branch" != "$OCA_LOCAL_UPSTREAM_BRANCH" ] \
    || oca_fail "Changed upstream source must not be committed directly on upstream dev_local."
  [[ "$branch" =~ ^[a-z0-9]+(-[a-z0-9]+){0,2}$ ]] \
    || oca_fail "Upstream task branch must use at most three lowercase words separated by hyphens and no slash."
  [ "$(git -C "$submodule_root" rev-parse "refs/heads/$branch")" = "$(git -C "$submodule_root" rev-parse HEAD)" ] \
    || oca_fail "Upstream task branch tip does not equal upstream/opencode HEAD."
  oca_assert_no_upstream "$submodule_root" "$branch"
  printf '%s\n' "$branch"
}

oca_refresh_local_upstream_ref() {
  local submodule_root="$1" authority="$2" expected
  oca_assert_upstream_remote_shape "$submodule_root" "$authority"
  expected="$(git -C "$authority" rev-parse "$OCA_LOCAL_UPSTREAM_REF^{commit}")"
  oca_assert_effective_local_destination "$submodule_root" remote local fetch "$authority"
  git -C "$submodule_root" fetch --no-tags local \
    "$OCA_LOCAL_UPSTREAM_REF:refs/remotes/local/$OCA_LOCAL_UPSTREAM_BRANCH" \
    || oca_fail "Unable to refresh upstream dev_local from exact filesystem remote local."
  [ "$(git -C "$submodule_root" rev-parse "refs/remotes/local/$OCA_LOCAL_UPSTREAM_BRANCH^{commit}")" = "$expected" ] \
    || oca_fail "Fetched local upstream dev_local does not match the permanent authority."
  printf '%s\n' "$expected"
}

oca_assert_task_upstream_matches_gitlink() {
  local task_root="$1" expected="$2" submodule_root
  submodule_root="$task_root/upstream/opencode"
  [ -e "$submodule_root/.git" ] \
    || oca_fail "Task upstream/opencode must be initialized before local closeout."
  [ "$(git -C "$submodule_root" rev-parse HEAD 2>/dev/null)" = "$expected" ] \
    || oca_fail "Task upstream/opencode HEAD does not equal the final parent gitlink."
  oca_assert_tracked_clean "$submodule_root"
}

oca_prepare_root_upstream_gitlink() {
  local dev_root="$1" authority="$2" target="$3" submodule_root fetched
  submodule_root="$dev_root/upstream/opencode"
  [ -e "$submodule_root/.git" ] \
    || oca_fail "Protected-root upstream/opencode is not activated; run the permanent-authority bootstrap first."
  oca_assert_clean "$submodule_root"
  oca_assert_upstream_remote_shape "$submodule_root" "$authority"
  oca_assert_local_upstream_contains "$authority" "$target"
  fetched="$(oca_refresh_local_upstream_ref "$submodule_root" "$authority")"
  [ "$fetched" = "$(git -C "$authority" rev-parse "$OCA_LOCAL_UPSTREAM_REF^{commit}")" ] \
    || oca_fail "Protected-root local upstream refresh returned an unexpected commit."
  oca_assert_exact_commit_identity "$submodule_root" "$target" "Protected-root target upstream commit"
}

oca_align_root_upstream_gitlink() {
  local dev_root="$1" target="$2" submodule_root
  submodule_root="$dev_root/upstream/opencode"
  [ "$(oca_gitlink_at "$dev_root" HEAD)" = "$target" ] \
    || oca_fail "Protected-root parent does not select the prepared upstream gitlink."
  git -C "$submodule_root" checkout --detach "$target" \
    || oca_fail "Unable to align protected-root upstream/opencode without an Internet fetch."
  [ "$(git -C "$submodule_root" rev-parse HEAD)" = "$target" ] \
    || oca_fail "Protected-root upstream/opencode did not align to the parent gitlink."
  oca_assert_clean "$submodule_root"
  oca_assert_clean "$dev_root"
}

oca_assert_root_upstream_ready() {
  local dev_root="$1" authority="$2" target="$3" submodule_root
  [ "$(git -C "$dev_root" branch --show-current)" = dev_local ] \
    || oca_fail "Protected-root upstream readiness requires parent dev_local."
  [ "$(oca_gitlink_at "$dev_root" HEAD)" = "$target" ] \
    || oca_fail "Protected-root parent does not select the expected upstream gitlink."
  submodule_root="$dev_root/upstream/opencode"
  [ -e "$submodule_root/.git" ] \
    || oca_fail "Protected-root upstream/opencode is not activated."
  oca_assert_upstream_remote_shape "$submodule_root" "$authority"
  oca_assert_local_upstream_contains "$authority" "$target"
  oca_assert_exact_commit_identity "$submodule_root" "$target" \
    "Protected-root selected upstream commit"
  [ "$(git -C "$submodule_root" rev-parse HEAD 2>/dev/null)" = "$target" ] \
    || oca_fail "Protected-root upstream/opencode is not aligned to its parent gitlink."
  if git -C "$submodule_root" symbolic-ref -q HEAD >/dev/null 2>&1; then
    oca_fail "Protected-root upstream/opencode must be detached at its parent gitlink."
  fi
  oca_assert_clean "$submodule_root"
  oca_assert_clean "$dev_root"
}

oca_restore_root_upstream_after_cleanup() {
  local dev_root="$1" authority="$2" target="$3"
  git -C "$dev_root" submodule init -- upstream/opencode \
    || oca_fail "Unable to restore protected-root upstream/opencode registration after task cleanup."
  oca_initialize_task_upstream_submodule "$dev_root" "$authority" "$target"
  oca_assert_root_upstream_ready "$dev_root" "$authority" "$target"
}

oca_recover_post_ff_root_alignment() {
  local dev_root="$1" authority="$2" task_tip="$3" target="$4" submodule_root current staged_changes conflicts
  local producer_pid producer_fd producer_status entry
  local -a entries=()
  [ "$(git -C "$dev_root" branch --show-current)" = dev_local ] \
    || oca_fail "Post-fast-forward alignment recovery requires protected root dev_local."
  git -C "$dev_root" merge-base --is-ancestor "$task_tip" HEAD \
    || oca_fail "Protected root does not contain the task tip required for post-fast-forward alignment recovery."
  [ "$(oca_gitlink_at "$dev_root" HEAD)" = "$target" ] \
    || oca_fail "Protected-root parent gitlink does not equal the task target during post-fast-forward recovery."
  if staged_changes="$(git -C "$dev_root" diff --cached --name-only)"; then
    :
  else
    oca_fail "Unable to inspect staged protected-root changes during post-fast-forward alignment recovery."
  fi
  [ -z "$staged_changes" ] \
    || oca_fail "Staged protected-root changes block post-fast-forward alignment recovery."
  if conflicts="$(git -C "$dev_root" diff --name-only --diff-filter=U)"; then
    :
  else
    oca_fail "Unable to inspect protected-root conflicts during post-fast-forward alignment recovery."
  fi
  [ -z "$conflicts" ] \
    || oca_fail "Protected-root conflicts block post-fast-forward alignment recovery."
  oca_assert_no_git_operation_in_progress "$dev_root"
  coproc OCA_ROOT_RECOVERY_STATUS_PRODUCER {
    git -C "$dev_root" status --porcelain=v1 -z --untracked-files=all --ignore-submodules=none
  }
  producer_pid="$OCA_ROOT_RECOVERY_STATUS_PRODUCER_PID"
  exec {producer_fd}<&"${OCA_ROOT_RECOVERY_STATUS_PRODUCER[0]}"
  while IFS= read -r -d '' entry <&"$producer_fd"; do
    entries+=("$entry")
  done
  exec {producer_fd}<&-
  if wait "$producer_pid"; then
    producer_status=0
  else
    producer_status=$?
  fi
  unset OCA_ROOT_RECOVERY_STATUS_PRODUCER OCA_ROOT_RECOVERY_STATUS_PRODUCER_PID
  [ "$producer_status" -eq 0 ] \
    || oca_fail "Unable to inspect complete protected-root status during post-fast-forward alignment recovery; partial output was rejected."
  if [ "${#entries[@]}" -ne 1 ] || [ "${entries[0]:-}" != ' M upstream/opencode' ]; then
    oca_fail "Protected-root mismatch is not limited to the post-fast-forward upstream/opencode HEAD alignment."
  fi
  submodule_root="$dev_root/upstream/opencode"
  [ -e "$submodule_root/.git" ] \
    || oca_fail "Protected-root upstream/opencode is unavailable for post-fast-forward alignment recovery."
  oca_assert_clean "$submodule_root"
  current="$(git -C "$submodule_root" rev-parse HEAD 2>/dev/null)" \
    || oca_fail "Unable to read protected-root upstream/opencode during post-fast-forward recovery."
  [ "$current" != "$target" ] \
    || oca_fail "Protected-root status reports a submodule mismatch not explained by its HEAD."
  oca_prepare_root_upstream_gitlink "$dev_root" "$authority" "$target"
  oca_align_root_upstream_gitlink "$dev_root" "$target"
}

oca_assert_all_local_upstream_branches_contained() {
  local submodule_root="$1" authority="$2" branch tip branches
  branches="$(git -C "$submodule_root" for-each-ref --format='%(refname:short)%09%(objectname)' refs/heads)" \
    || oca_fail "Unable to enumerate all local upstream branches; partial output was rejected."
  while IFS=$'\t' read -r branch tip; do
    [ -n "$branch" ] || continue
    oca_assert_local_upstream_contains "$authority" "$tip"
  done <<< "$branches"
}

oca_is_known_disposable_artifact() {
  local path="${1%/}" status_code="${2:-}"
  case "$path" in
    tests/OpenCodeAvalonia.Runtime.Tests/TestResults|tests/OpenCodeAvalonia.Runtime.Tests/TestResults/*)
      [ "$status_code" = '!!' ]; return ;;
    tests/OpenCodeAvalonia.Controls.Tests/TestResults|tests/OpenCodeAvalonia.Controls.Tests/TestResults/*)
      [ "$status_code" = '!!' ]; return ;;
    # Disjoint parent-root owners do not need the upstream-only boundary cases.
    artifacts|artifacts/*|TestResults|TestResults/*|.vs|.vs/*|.idea|.idea/*|coverage|coverage/*)
      return 0 ;;
    .ui-snapshots|.ui-snapshots/*)
      [ "$status_code" = '!!' ]
      return
      ;;
    upstream/opencode/.husky/_/*)
      # Only pinned Husky generator leaves, never a recursive directory owner.
      # Reject other contents here before the generic bin/node_modules cases.
      case "${path#upstream/opencode/.husky/_/}" in
        .gitignore|h|husky.sh|pre-commit|pre-merge-commit|prepare-commit-msg|commit-msg|post-commit|applypatch-msg|pre-applypatch|post-applypatch|pre-rebase|post-rewrite|post-checkout|post-merge|pre-push|pre-auto-gc)
          [ "$status_code" = '!!' ]; return ;;
      esac
      return 1
      ;;
    upstream/opencode/artifacts|upstream/opencode/artifacts/*)
      [ "$status_code" = '!!' ]; return ;;
    upstream/opencode/packages/posts/.astro/*|upstream/opencode/services/www/.astro/*)
      case "${path#*/.astro/}" in
        content-assets.mjs|content-modules.mjs|content.d.ts|types.d.ts|integrations/_astrojs_cloudflare/cloudflare.d.ts)
          [ "$status_code" = '!!' ]; return ;;
      esac
      case "$path" in
        upstream/opencode/packages/posts/.astro/collections/posts.schema.json|upstream/opencode/services/www/.astro/collections/docs.schema.json)
          [ "$status_code" = '!!' ]; return ;;
      esac
      return 1 ;;
    upstream/opencode/services/www/public/cli.json|upstream/opencode/services/www/public/openapi.json|upstream/opencode/services/www/.wrangler/deploy/config.json)
      [ "$status_code" = '!!' ]; return ;;
    upstream/opencode/services/www/.wrangler/state/v3/cache/miniflare-CacheObject|upstream/opencode/services/www/.wrangler/state/v3/cache/miniflare-CacheObject/*|upstream/opencode/services/www/.wrangler/state/v3/kv/miniflare-KVNamespaceObject|upstream/opencode/services/www/.wrangler/state/v3/kv/miniflare-KVNamespaceObject/*|upstream/opencode/services/www/.wrangler/state/v3/observability/miniflare-wobs-trace-store|upstream/opencode/services/www/.wrangler/state/v3/observability/miniflare-wobs-trace-store/*)
      # Conditional directory owners: the SQLite guard validates every entry,
      # not just the inventory leaf that first collapses to this owner.
      [ "$status_code" = '!!' ]; return ;;
    upstream/opencode/packages/posts/.astro|upstream/opencode/services/www/.astro|upstream/opencode/services/www/.wrangler|upstream/opencode/services/www/.wrangler/*)
      return 1 ;;
    upstream/opencode/.opencode/node_modules|upstream/opencode/.opencode/node_modules/*|upstream/opencode/.opencode/package.json|upstream/opencode/.opencode/package-lock.json|upstream/opencode/.opencode/bun.lock)
      [ "$status_code" = '!!' ]
      return
      ;;
    upstream/opencode/packages/app/e2e/playwright-report|upstream/opencode/packages/app/e2e/playwright-report/*|upstream/opencode/packages/app/e2e/test-results|upstream/opencode/packages/app/e2e/test-results/*|upstream/opencode/packages/sdk/js/tsconfig.tsbuildinfo)
      [ "$status_code" = '!!' ]
      return
      ;;
    upstream/opencode/.opencode|upstream/opencode/.opencode/*)
      return 1
      ;;
    upstream/opencode/node_modules|upstream/opencode/node_modules/*|upstream/opencode/.bun|upstream/opencode/.bun/*|upstream/opencode/.turbo|upstream/opencode/.turbo/*|upstream/opencode/.cache|upstream/opencode/.cache/*|upstream/opencode/dist|upstream/opencode/dist/*|upstream/opencode/*/node_modules|upstream/opencode/*/node_modules/*|upstream/opencode/*/.bun|upstream/opencode/*/.bun/*|upstream/opencode/*/.turbo|upstream/opencode/*/.turbo/*|upstream/opencode/*/.cache|upstream/opencode/*/.cache/*|upstream/opencode/*/dist|upstream/opencode/*/dist/*)
      return 0
      ;;
    bin|bin/*|obj|obj/*|*/bin|*/bin/*|*/obj|*/obj/*)
      return 0
      ;;
  esac
  return 1
}

oca_is_known_disposable_symlink_leaf() {
  local path="${1%/}"
  case "$path" in
    artifacts/*|TestResults/*|.vs/*|.idea/*|coverage/*|bin/*|obj/*|*/bin/*|*/obj/*|upstream/opencode/node_modules/*|upstream/opencode/.bun/*|upstream/opencode/.turbo/*|upstream/opencode/.cache/*|upstream/opencode/dist/*|upstream/opencode/*/node_modules/*|upstream/opencode/*/.bun/*|upstream/opencode/*/.turbo/*|upstream/opencode/*/.cache/*|upstream/opencode/*/dist/*|upstream/opencode/packages/app/e2e/playwright-report/*|upstream/opencode/packages/app/e2e/test-results/*)
      return 0
      ;;
  esac
  return 1
}

# owner_output is a nameref to the collector's owner, not an unused local.
# shellcheck disable=SC2034
oca_cleanup_artifact_owner_relative() {
  local display="${1%/}" relative="${2%/}" component accumulated="" upstream_generated=no rest
  local -n owner_output="$3"
  case "$display" in
    tests/OpenCodeAvalonia.Runtime.Tests/TestResults|tests/OpenCodeAvalonia.Runtime.Tests/TestResults/*)
      owner_output=tests/OpenCodeAvalonia.Runtime.Tests/TestResults; return 0 ;;
    tests/OpenCodeAvalonia.Controls.Tests/TestResults|tests/OpenCodeAvalonia.Controls.Tests/TestResults/*)
      owner_output=tests/OpenCodeAvalonia.Controls.Tests/TestResults; return 0 ;;
    artifacts|artifacts/*) owner_output=artifacts; return 0 ;;
    TestResults|TestResults/*) owner_output=TestResults; return 0 ;;
    .vs|.vs/*) owner_output=.vs; return 0 ;;
    .idea|.idea/*) owner_output=.idea; return 0 ;;
    coverage|coverage/*) owner_output=coverage; return 0 ;;
    .ui-snapshots|.ui-snapshots/*) owner_output=.ui-snapshots; return 0 ;;
    upstream/opencode/.husky/_/*) owner_output="$relative"; return 0 ;;
    upstream/opencode/artifacts|upstream/opencode/artifacts/*) owner_output=artifacts; return 0 ;;
    upstream/opencode/packages/posts/.astro/*|upstream/opencode/services/www/.astro/*|upstream/opencode/services/www/public/cli.json|upstream/opencode/services/www/public/openapi.json|upstream/opencode/services/www/.wrangler/deploy/config.json)
      owner_output="$relative"; return 0 ;;
    upstream/opencode/services/www/.wrangler/state/v3/*)
      rest="${relative#services/www/.wrangler/state/v3/}"
      component="${rest%%/*}"
      rest="${rest#*/}"
      owner_output="services/www/.wrangler/state/v3/$component/${rest%%/*}"
      return 0 ;;
    upstream/opencode/node_modules|upstream/opencode/node_modules/*) owner_output=node_modules; return 0 ;;
    upstream/opencode/.bun|upstream/opencode/.bun/*) owner_output=.bun; return 0 ;;
    upstream/opencode/.turbo|upstream/opencode/.turbo/*) owner_output=.turbo; return 0 ;;
    upstream/opencode/.cache|upstream/opencode/.cache/*) owner_output=.cache; return 0 ;;
    upstream/opencode/dist|upstream/opencode/dist/*) owner_output=dist; return 0 ;;
    upstream/opencode/.opencode/node_modules|upstream/opencode/.opencode/node_modules/*)
      owner_output=.opencode/node_modules
      return 0
      ;;
    upstream/opencode/.opencode/package.json) owner_output=.opencode/package.json; return 0 ;;
    upstream/opencode/.opencode/package-lock.json) owner_output=.opencode/package-lock.json; return 0 ;;
    upstream/opencode/.opencode/bun.lock) owner_output=.opencode/bun.lock; return 0 ;;
    upstream/opencode/packages/app/e2e/playwright-report|upstream/opencode/packages/app/e2e/playwright-report/*)
      owner_output=packages/app/e2e/playwright-report
      return 0
      ;;
    upstream/opencode/packages/app/e2e/test-results|upstream/opencode/packages/app/e2e/test-results/*)
      owner_output=packages/app/e2e/test-results
      return 0
      ;;
    upstream/opencode/packages/sdk/js/tsconfig.tsbuildinfo)
      owner_output=packages/sdk/js/tsconfig.tsbuildinfo
      return 0
      ;;
  esac
  case "$display" in upstream/opencode/*) upstream_generated=yes ;; esac
  # Slash decomposition preserves embedded and trailing newlines, unlike read -a.
  rest="$relative"
  while :; do
    component="${rest%%/*}"
    if [ -z "$accumulated" ]; then
      accumulated="$component"
    else
      accumulated+="/$component"
    fi
    case "$component" in
      bin|obj) owner_output="$accumulated"; return 0 ;;
      node_modules|.bun|.turbo|.cache|dist)
        if [ "$upstream_generated" = yes ]; then
          owner_output="$accumulated"
          return 0
        fi
        ;;
    esac
    [[ "$rest" == */* ]] || break
    rest="${rest#*/}"
  done
  oca_fail "Known cleanup artifact has no generated owner: $display"
}

oca_record_known_cleanup_artifact() {
  local root="$1" relative="$2" display="$3" status_code="$4" key
  key="$root"$'\034'"$relative"
  if [ -n "${OCA_KNOWN_ARTIFACT_KEYS[$key]+present}" ]; then
    return 0
  fi
  OCA_KNOWN_ARTIFACT_KEYS[$key]=yes
  OCA_KNOWN_ARTIFACTS+=("$display")
  OCA_KNOWN_ARTIFACT_ROOTS+=("$root")
  OCA_KNOWN_ARTIFACT_PATHS+=("$relative")
  OCA_KNOWN_ARTIFACT_CODES+=("$status_code")
}

oca_record_unknown_cleanup_artifact() {
  local scope="$1" status_code="$2" relative="$3"
  OCA_UNKNOWN_ARTIFACT_SCOPES+=("$scope")
  OCA_UNKNOWN_ARTIFACT_CODES+=("$status_code")
  OCA_UNKNOWN_ARTIFACT_PATHS+=("$relative")
}

oca_collect_cleanup_artifacts() {
  local root="$1" scope="$2" prefix="$3" ignore_submodules="$4"
  local entry code path relative full owner previous_owner='' inventory producer_fd inventory_fd producer_status inventory_complete=no
  local -a args=(status --porcelain=v1 -z --ignored --untracked-files=all)
  [ "$ignore_submodules" = yes ] && args+=(--ignore-submodules=all)

  printf '[agent-workflow:progress] stage=artifact-inventory scope=%s status=started\n' "$scope" >&2
  # Bash's NUL-delimited pipe reader performs byte-sized reads. Spool the full
  # checked producer to an already-unlinked regular file, then read buffered.
  # Separate descriptors keep the reader at offset zero; no named artifact can
  # enter the inventory, and exit/timeout closes the only remaining references.
  inventory="$(mktemp)" || oca_fail "Unable to allocate cleanup inventory for $scope."
  if ! { exec {producer_fd}>"$inventory" && exec {inventory_fd}<"$inventory"; }; then
    rm -f -- "$inventory"
    oca_fail "Unable to open cleanup inventory for $scope."
  fi
  rm -- "$inventory" || oca_fail "Unable to unlink temporary cleanup inventory for $scope."
  if git -C "$root" "${args[@]}" >&"$producer_fd"; then
    producer_status=0
  else
    producer_status=$?
  fi
  if [ "$producer_status" -ne 0 ]; then
    exec {producer_fd}>&-
    exec {inventory_fd}<&-
    oca_fail "Cleanup inventory producer failed for $scope with status $producer_status; partial output was rejected."
  fi
  # Git cannot emit an empty porcelain record or pathname. Require this checked
  # terminal record so a spool read error cannot masquerade as successful EOF.
  printf '\0' >&"$producer_fd" || oca_fail "Unable to finish cleanup inventory for $scope."
  exec {producer_fd}>&-
  printf '[agent-workflow:progress] stage=artifact-classification scope=%s status=started\n' "$scope" >&2
  while IFS= read -r -d '' entry; do
    if [ -z "$entry" ]; then
      inventory_complete=yes
      break
    fi
    code="${entry:0:2}"
    case "$code" in '??'|'!!') ;; *) continue ;; esac
    path="${entry:3}"
    relative="${path%/}"
    full="$prefix$relative"
    if oca_is_known_disposable_artifact "$full" "$code"; then
      oca_cleanup_artifact_owner_relative "$full" "$relative" owner
      # Classification still runs for every leaf. Only repeated literal owner
      # recording is skipped; non-adjacent owners retain associative dedup.
      if [ "$owner" != "$previous_owner" ]; then
        oca_record_known_cleanup_artifact "$root" "$owner" "$prefix$owner" "$code"
        previous_owner="$owner"
      fi
    else
      oca_record_unknown_cleanup_artifact "$scope" "$code" "$relative"
    fi
  done <&"$inventory_fd"
  exec {inventory_fd}<&-
  [ "$inventory_complete" = yes ] || oca_fail "Cleanup inventory for $scope has an incomplete NUL record or reader failure."
  printf '[agent-workflow:progress] stage=artifact-inventory scope=%s status=passed cumulative-owners=%d cumulative-unknown=%d\n' \
    "$scope" "${#OCA_KNOWN_ARTIFACTS[@]}" "${#OCA_UNKNOWN_ARTIFACT_PATHS[@]}" >&2
}

oca_assert_live_smoke_cleanup_safe() {
  local task_root="$1"
  local artifacts="$task_root/artifacts" evidence="$task_root/artifacts/live-smoke"
  local tracked_files symlink_match nested_git_match
  [ -e "$evidence" ] || [ -L "$evidence" ] || return 0
  [ ! -L "$artifacts" ] || oca_fail "artifacts is a symbolic link; refusing Live Smoke cleanup."
  [ ! -L "$evidence" ] || oca_fail "artifacts/live-smoke is a symbolic link; refusing Live Smoke cleanup."
  git -C "$task_root" check-ignore --quiet -- artifacts/live-smoke \
    || oca_fail "artifacts/live-smoke is not ignored; refusing automatic deletion."
  if tracked_files="$(git -C "$task_root" ls-files -- artifacts/live-smoke)"; then
    :
  else
    oca_fail "Unable to inspect tracked files under artifacts/live-smoke."
  fi
  [ -z "$tracked_files" ] \
    || oca_fail "Tracked files exist under artifacts/live-smoke."
  if [ -d "$evidence" ] && [ ! -L "$evidence" ]; then
    if symlink_match="$(find -P "$evidence" -mindepth 1 -type l -print -quit)"; then
      :
    else
      oca_fail "Unable to inspect symbolic links below artifacts/live-smoke."
    fi
    [ -z "$symlink_match" ] \
      || oca_fail "A symbolic link below artifacts/live-smoke blocks Live Smoke cleanup."
    if nested_git_match="$(find -P "$evidence" -name .git -print -quit)"; then
      :
    else
      oca_fail "Unable to inspect nested Git metadata below artifacts/live-smoke."
    fi
    [ -z "$nested_git_match" ] \
      || oca_fail "Nested Git metadata blocks Live Smoke cleanup."
  fi
}

oca_delete_live_smoke_evidence() {
  local task_root="$1" evidence="$1/artifacts/live-smoke"
  oca_assert_live_smoke_cleanup_safe "$task_root"
  [ -e "$evidence" ] || [ -L "$evidence" ] || return 0
  rm -rf --one-file-system -- "$evidence"
  if [ -e "$evidence" ] || [ -L "$evidence" ]; then
    oca_fail "artifacts/live-smoke remains after exact-path cleanup."
  fi
}

oca_emit_unknown_cleanup_summary() {
  local owner_count="${#OCA_KNOWN_ARTIFACTS[@]}"
  local unknown_count="${#OCA_UNKNOWN_ARTIFACT_PATHS[@]}"
  local index scope code relative directory escaped_directory key
  local group_count displayed_count omitted_count group_index leaf_count omitted_examples example_index
  local sorted_keys_text sorted_examples_text
  local -a sorted_keys=() examples=() sorted_examples=()
  local -A group_counts=() group_scopes=() group_codes=() group_directories=()

  for ((index = 0; index < unknown_count; index++)); do
    scope="${OCA_UNKNOWN_ARTIFACT_SCOPES[index]}"
    code="${OCA_UNKNOWN_ARTIFACT_CODES[index]}"
    relative="${OCA_UNKNOWN_ARTIFACT_PATHS[index]}"
    case "$relative" in
      */*) directory="${relative%/*}" ;;
      *) directory="$relative" ;;
    esac
    printf -v escaped_directory '%q' "$directory"
    key="$scope|$code|$escaped_directory"
    group_counts["$key"]=$(( ${group_counts["$key"]:-0} + 1 ))
    group_scopes["$key"]="$scope"
    group_codes["$key"]="$code"
    group_directories["$key"]="$directory"
  done
  group_count="${#group_counts[@]}"
  displayed_count="$group_count"
  [ "$displayed_count" -le 32 ] || displayed_count=32
  omitted_count=$((group_count - displayed_count))
  printf '[agent-workflow:blocked] cleanup-readiness owners=%d unknown-leaves=%d groups=%d displayed-groups=%d omitted-groups=%d\n' \
    "$owner_count" "$unknown_count" "$group_count" "$displayed_count" "$omitted_count" >&2

  sorted_keys_text="$(printf '%s\n' "${!group_counts[@]}" | LC_ALL=C sort)" \
    || oca_fail "Unable to sort bounded cleanup diagnostic groups."
  mapfile -t sorted_keys <<< "$sorted_keys_text"
  for ((group_index = 0; group_index < displayed_count; group_index++)); do
    key="${sorted_keys[group_index]}"
    scope="${group_scopes["$key"]}"
    code="${group_codes["$key"]}"
    directory="${group_directories["$key"]}"
    leaf_count="${group_counts["$key"]}"
    examples=()
    for ((index = 0; index < unknown_count; index++)); do
      [ "${OCA_UNKNOWN_ARTIFACT_SCOPES[index]}" = "$scope" ] || continue
      [ "${OCA_UNKNOWN_ARTIFACT_CODES[index]}" = "$code" ] || continue
      relative="${OCA_UNKNOWN_ARTIFACT_PATHS[index]}"
      case "$relative" in
        */*) escaped_directory="${relative%/*}" ;;
        *) escaped_directory="$relative" ;;
      esac
      [ "$escaped_directory" = "$directory" ] || continue
      printf -v relative '%q' "$relative"
      examples+=("$relative")
    done
    sorted_examples_text="$(printf '%s\n' "${examples[@]}" | LC_ALL=C sort)" \
      || oca_fail "Unable to sort bounded cleanup diagnostic examples."
    mapfile -t sorted_examples <<< "$sorted_examples_text"
    omitted_examples=$((leaf_count - 3))
    [ "$omitted_examples" -ge 0 ] || omitted_examples=0
    printf '[agent-workflow:blocked] cleanup-unknown-group scope=%s status=%s parent=%q leaves=%d omitted-examples=%d examples=' \
      "$scope" "$code" "$directory" "$leaf_count" "$omitted_examples" >&2
    for ((example_index = 0; example_index < leaf_count && example_index < 3; example_index++)); do
      [ "$example_index" -eq 0 ] || printf ',' >&2
      printf '%s' "${sorted_examples[example_index]}" >&2
    done
    printf '\n' >&2
  done
}

oca_reset_cleanup_artifact_state() {
  OCA_KNOWN_ARTIFACTS=()
  OCA_KNOWN_ARTIFACT_ROOTS=()
  OCA_KNOWN_ARTIFACT_PATHS=()
  OCA_KNOWN_ARTIFACT_CODES=()
  unset OCA_KNOWN_ARTIFACT_KEYS
  declare -gA OCA_KNOWN_ARTIFACT_KEYS=()
  OCA_UNKNOWN_ARTIFACT_SCOPES=()
  OCA_UNKNOWN_ARTIFACT_CODES=()
  OCA_UNKNOWN_ARTIFACT_PATHS=()
}

oca_assert_known_cleanup_artifact_safe() {
  local root="$1" relative="$2" display="$3" status_code="$4" canonical_root current target parent_physical
  local rest component tracked_files nested_git_match
  oca_is_known_disposable_artifact "$display" "$status_code" \
    || oca_fail "Cleanup classification changed for $display."
  case "$relative" in
    ''|/*|.|./*|*/.|*/./*|..|../*|*/..|*/../*)
      oca_fail "Unsafe cleanup path was classified: $display"
      ;;
  esac
  canonical_root="$(cd -- "$root" && pwd -P)" \
    || oca_fail "Cleanup root is no longer accessible: $root"
  rest="$relative"
  current="$canonical_root"
  while [[ "$rest" == */* ]]; do
    component="${rest%%/*}"
    rest="${rest#*/}"
    current="$current/$component"
    [ ! -L "$current" ] \
      || oca_fail "Symbolic-link traversal blocks cleanup of $display."
    [ -d "$current" ] \
      || oca_fail "Cleanup parent is not a directory for $display."
  done
  target="$canonical_root/$relative"
  [ -e "$target" ] || [ -L "$target" ] \
    || oca_fail "Classified cleanup path disappeared before deletion: $display"
  if [ -L "$target" ]; then
    oca_is_known_disposable_symlink_leaf "$display" \
      || oca_fail "Symbolic-link cleanup owner blocks deletion of $display."
  fi
  case "$display" in
    upstream/opencode/.husky/_/*)
      [[ -f "$target" && ! -L "$target" ]] \
        || oca_fail "Generated Husky cleanup owner is not a regular file: $display."
      ;;
    upstream/opencode/packages/posts/.astro/*|upstream/opencode/services/www/.astro/*|upstream/opencode/services/www/public/cli.json|upstream/opencode/services/www/public/openapi.json|upstream/opencode/services/www/.wrangler/deploy/config.json)
      [[ -f "$target" && ! -L "$target" ]] \
        || oca_fail "Generated web cleanup owner is not a regular file: $display."
      ;;
    tests/OpenCodeAvalonia.Runtime.Tests/TestResults|tests/OpenCodeAvalonia.Controls.Tests/TestResults|upstream/opencode/artifacts|upstream/opencode/services/www/.wrangler/state/v3/*)
      [[ -d "$target" && ! -L "$target" ]] \
        || oca_fail "Generated cleanup owner is not a directory: $display."
      ;;
  esac
  parent_physical="$(cd -- "${target%/*}" && pwd -P)" \
    || oca_fail "Unable to resolve cleanup parent for $display."
  case "$parent_physical" in
    "$canonical_root"|"$canonical_root"/*) ;;
    *) oca_fail "Cleanup path escapes its worktree: $display" ;;
  esac
  if tracked_files="$(git -C "$canonical_root" --literal-pathspecs ls-files -- "$relative")"; then
    :
  else
    oca_fail "Unable to inspect tracked files for cleanup of $display."
  fi
  [ -z "$tracked_files" ] \
    || oca_fail "Tracked files block cleanup of $display."
  if [ "$status_code" = '!!' ]; then
    git -C "$canonical_root" check-ignore --quiet -- "$relative" \
      || oca_fail "Ignored cleanup classification changed for $display."
  fi
  if [ "$display" = artifacts ] \
    && { [ -e "$canonical_root/artifacts/live-smoke" ] || [ -L "$canonical_root/artifacts/live-smoke" ]; }; then
    oca_assert_live_smoke_cleanup_safe "$canonical_root"
  fi
  case "$display" in
    artifacts/live-smoke|artifacts/live-smoke/*)
      oca_fail "Live Smoke evidence may only use its dedicated cleanup step."
      ;;
  esac
  if [ -d "$target" ] && [ ! -L "$target" ]; then
    if nested_git_match="$(find -P "$target" -name .git -print -quit)"; then
      :
    else
      oca_fail "Unable to inspect nested Git metadata for cleanup of $display."
    fi
    [ -z "$nested_git_match" ] \
      || oca_fail "Nested Git metadata blocks cleanup of $display."
  fi
  case "$display" in
    upstream/opencode/services/www/.wrangler/state/v3/*)
      command -v python3 >/dev/null 2>&1 \
        || oca_fail 'Python3 SQLite inspection is required for conditional Wrangler cleanup.'
      python3 "${BASH_SOURCE[0]%/*}/agent-cleanup-wrangler.py" "$target" \
        || oca_fail "Conditional Wrangler SQLite cleanup guard failed: $display."
      ;;
  esac
}

oca_assert_known_cleanup_artifacts_safe() {
  local index
  if [ "${#OCA_KNOWN_ARTIFACTS[@]}" -ne "${#OCA_KNOWN_ARTIFACT_ROOTS[@]}" ] \
    || [ "${#OCA_KNOWN_ARTIFACTS[@]}" -ne "${#OCA_KNOWN_ARTIFACT_PATHS[@]}" ] \
    || [ "${#OCA_KNOWN_ARTIFACTS[@]}" -ne "${#OCA_KNOWN_ARTIFACT_CODES[@]}" ]; then
    oca_fail "Cleanup artifact classification state is inconsistent."
  fi
  for ((index = 0; index < ${#OCA_KNOWN_ARTIFACTS[@]}; index++)); do
    oca_assert_known_cleanup_artifact_safe \
      "${OCA_KNOWN_ARTIFACT_ROOTS[index]}" \
      "${OCA_KNOWN_ARTIFACT_PATHS[index]}" \
      "${OCA_KNOWN_ARTIFACTS[index]}" \
      "${OCA_KNOWN_ARTIFACT_CODES[index]}"
  done
}

oca_remove_known_cleanup_artifacts() {
  local index root relative display target
  oca_assert_known_cleanup_artifacts_safe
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

oca_assert_artifact_operation_readiness() {
  local task_root="$1" submodule_root="$2"
  local owner_count unknown_count
  oca_assert_cleanup_operation_state "$task_root"
  oca_reset_cleanup_artifact_state
  oca_collect_cleanup_artifacts "$task_root" parent "" yes
  if [ -n "$submodule_root" ]; then
    oca_collect_cleanup_artifacts "$submodule_root" upstream upstream/opencode/ no
  fi
  if [ "${#OCA_UNKNOWN_ARTIFACT_SCOPES[@]}" -ne "${#OCA_UNKNOWN_ARTIFACT_CODES[@]}" ] \
    || [ "${#OCA_UNKNOWN_ARTIFACT_SCOPES[@]}" -ne "${#OCA_UNKNOWN_ARTIFACT_PATHS[@]}" ]; then
    oca_fail "Unknown cleanup artifact classification state is inconsistent."
  fi
  oca_assert_live_smoke_cleanup_safe "$task_root"
  oca_assert_known_cleanup_artifacts_safe
  owner_count="${#OCA_KNOWN_ARTIFACTS[@]}"
  unknown_count="${#OCA_UNKNOWN_ARTIFACT_PATHS[@]}"
  if [ "$unknown_count" -ne 0 ]; then
    oca_emit_unknown_cleanup_summary
    return 1
  fi
  printf '[agent-workflow:readiness] owners=%d unknown-leaves=0 groups=0 displayed-groups=0 omitted-groups=0\n' \
    "$owner_count" >&2
}

oca_cleanup_artifact_worker() {
  local task_root="$1" submodule_root="$2" artifact_owner_count
  oca_assert_artifact_operation_readiness "$task_root" "$submodule_root"
  artifact_owner_count="${#OCA_KNOWN_ARTIFACTS[@]}"
  printf '[agent-workflow:artifact-worker] status=ready owners=%d unknown=0\n' \
    "$artifact_owner_count" >&2
  oca_delete_live_smoke_evidence "$task_root"
  oca_remove_known_cleanup_artifacts
  oca_assert_artifact_operation_readiness "$task_root" "$submodule_root"
  [ "${#OCA_KNOWN_ARTIFACTS[@]}" -eq 0 ] \
    || oca_fail "Known cleanup artifacts remain after exact-path deletion and checked rescan."
  printf '[agent-workflow:artifact-worker] status=passed deleted-owners=%d remaining-owners=0 unknown=0\n' \
    "$artifact_owner_count" >&2
}

oca_run_cleanup_preflight() {
  local task_root="$1" submodule_root="$2" library worker
  library="${BASH_SOURCE[0]}"
  worker="set -euo pipefail; source \"\$1\"; oca_assert_artifact_operation_readiness \"\$2\" \"\$3\""
  oca_run_bounded_phase cleanup-preflight \
    bash -c "$worker" \
    oca-cleanup-preflight "$library" "$task_root" "$submodule_root"
}

oca_run_cleanup_artifact_phase() {
  local task_root="$1" submodule_root="$2" library worker
  library="${BASH_SOURCE[0]}"
  worker="set -euo pipefail; source \"\$1\"; oca_cleanup_artifact_worker \"\$2\" \"\$3\""
  oca_run_bounded_phase cleanup-artifacts \
    bash -c "$worker" \
    oca-cleanup-artifacts "$library" "$task_root" "$submodule_root"
}
