#!/usr/bin/env bash
set -euo pipefail

repo_root="$(cd -- "${BASH_SOURCE[0]%/*}/.." && pwd)"
if [ "$#" -gt 1 ] || { [ "$#" -eq 1 ] \
  && [ "$1" != --early-falsifier-only ] \
  && [ "$1" != --repair-focused-only ] \
  && [ "$1" != --parent-retry-focused-only ] \
  && [ "$1" != --cleanup-observability-focused-only ] \
  && [ "$1" != --worker-cleanup-focused-only ] \
  && [ "$1" != --cleanup-classification-focused-only ]; }; then
  printf 'Usage: bash tests/AgentLocalWorkflow.Tests.sh [--early-falsifier-only|--repair-focused-only|--parent-retry-focused-only|--cleanup-observability-focused-only|--cleanup-classification-focused-only|--worker-cleanup-focused-only]\n' >&2
  exit 2
fi

test_root="$(mktemp -d)"
trap 'rm -rf -- "$test_root"' EXIT
tests_run=0

fail() {
  printf 'Agent-local workflow test failed: %s\n' "$1" >&2
  exit 1
}

configure_identity() {
  git -C "$1" config user.name 'Local Workflow Tests'
  git -C "$1" config user.email 'workflow-tests@example.invalid'
}

copy_workflow_scripts() {
  local destination="$1" script
  mkdir -p -- "$destination/scripts"
  for script in \
    agent-workflow-local.sh \
    privacy-guard.py \
    agent-cleanup-wrangler.py \
    agent-bootstrap-local-upstream.sh \
    agent-start-task-worktree.sh \
    agent-closeout-dev-local.sh \
    agent-cleanup-task-worktree.sh; do
    cp -- "$repo_root/scripts/$script" "$destination/scripts/$script"
  done
}

install_network_guard() {
  local bin="$1"
  mkdir -p -- "$bin"
  cat > "$bin/git" <<'EOF'
#!/usr/bin/env bash
set -euo pipefail
command_name=''
skip_next=no
for argument in "$@"; do
  if [ "$skip_next" = yes ]; then
    skip_next=no
    continue
  fi
  case "$argument" in
    -C|-c|--git-dir|--work-tree) skip_next=yes ;;
    -*) ;;
    *) command_name="$argument"; break ;;
  esac
done
if [ "$command_name" = fetch ] || [ "$command_name" = push ] || [ "$command_name" = ls-remote ]; then
  for argument in "$@"; do
    case "$argument" in
      origin|http://*|https://*|ssh://*|git://*|git@*)
        printf 'Network route rejected by fixture: %s\n' "$argument" >&2
        exit 97
        ;;
    esac
  done
fi
exec "$OCA_REAL_GIT" "$@"
EOF
  chmod +x "$bin/git"
}

create_lifecycle_fixture() {
  lifecycle_root="$test_root/lifecycle-root"
  lifecycle_worktrees="$test_root/lifecycle-worktrees"
  lifecycle_seed="$test_root/lifecycle-upstream-seed"
  lifecycle_source="$test_root/lifecycle-upstream-source.git"
  mkdir -p -- "$lifecycle_root" "$lifecycle_worktrees" "$lifecycle_seed"

  git init --quiet --initial-branch=main "$lifecycle_seed"
  configure_identity "$lifecycle_seed"
  mkdir -p -- "$lifecycle_seed/.opencode"
  printf 'B\n' > "$lifecycle_seed/upstream.txt"
  printf 'node_modules/\n.bun/\n.turbo/\n.cache/\ndist/\nplaywright-report/\ntest-results/\n*.tsbuildinfo\n' > "$lifecycle_seed/.gitignore"
  printf 'node_modules\nplans\npackage.json\nbun.lock\n.gitignore\npackage-lock.json\nreferences/\n' > "$lifecycle_seed/.opencode/.gitignore"
  git -C "$lifecycle_seed" add upstream.txt .gitignore
  git -C "$lifecycle_seed" add -f .opencode/.gitignore
  git -C "$lifecycle_seed" commit --quiet -m B
  git clone --quiet --bare "$lifecycle_seed" "$lifecycle_source"

  git init --quiet --initial-branch=dev_local "$lifecycle_root"
  configure_identity "$lifecycle_root"
  git -C "$lifecycle_root" remote add origin https://github.com/Simoyd/OpenCodeAvalonia.git
  git -C "$lifecycle_root" config remote.origin.fetch '+refs/heads/*:refs/remotes/origin/*'
  copy_workflow_scripts "$lifecycle_root"
  printf 'artifacts/\nTestResults/\n.vs/\n.idea/\ncoverage/\n**/bin/\n**/obj/\nupstream/opencode/node_modules/\nupstream/opencode/.bun/\nupstream/opencode/.turbo/\nupstream/opencode/.cache/\nupstream/opencode/dist/\n' > "$lifecycle_root/.gitignore"
  git -C "$lifecycle_root" -c protocol.file.allow=always submodule add --quiet "$lifecycle_source" upstream/opencode
  git -C "$lifecycle_root/upstream/opencode" remote set-url origin https://github.com/Simoyd/opencode.git
  git -C "$lifecycle_root/upstream/opencode" config --replace-all remote.origin.fetch '+refs/heads/*:refs/remotes/origin/*'
  git -C "$lifecycle_root" add .
  git -C "$lifecycle_root" commit --quiet -m base
}

run_earliest_offline_lifecycle() {
  local guard_bin="$test_root/network-guard" first fresh first_root fresh_root upstream_root base upstream_u parent_u authority
  create_lifecycle_fixture
  install_network_guard "$guard_bin"
  authority="$lifecycle_worktrees/OpenCodeAvalonia-upstream-opencode.git"

  (cd "$lifecycle_root" && env PATH="$guard_bin:$PATH" OCA_REAL_GIT="$(command -v git)" \
    bash scripts/agent-bootstrap-local-upstream.sh "$lifecycle_worktrees") >/dev/null
  test -d "$authority" || fail 'bootstrap did not create the isolated permanent authority'

  first=offline-first
  (cd "$lifecycle_root" && env PATH="$guard_bin:$PATH" OCA_REAL_GIT="$(command -v git)" \
    bash scripts/agent-start-task-worktree.sh "$first" "$lifecycle_worktrees") >/dev/null
  first_root="$lifecycle_worktrees/OpenCodeAvalonia-$first"
  configure_identity "$first_root"
  upstream_root="$first_root/upstream/opencode"
  configure_identity "$upstream_root"
  base="$(git -C "$upstream_root" rev-parse HEAD)"
  git -C "$upstream_root" switch --quiet -c offline-upstream
  printf 'U\n' >> "$upstream_root/upstream.txt"
  git -C "$upstream_root" add upstream.txt
  git -C "$upstream_root" commit --quiet -m U
  upstream_u="$(git -C "$upstream_root" rev-parse HEAD)"
  test "$upstream_u" != "$base" || fail 'upstream fixture did not advance'
  git -C "$first_root" add upstream/opencode
  git -C "$first_root" commit --quiet -m 'select U'
  parent_u="$(git -C "$first_root" rev-parse HEAD)"

  (cd "$first_root" && env PATH="$guard_bin:$PATH" OCA_REAL_GIT="$(command -v git)" \
    bash scripts/agent-closeout-dev-local.sh --validation-evidence earliest-offline-fixture) >/dev/null
  test "$(git -C "$lifecycle_root" rev-parse dev_local)" = "$parent_u" || fail 'parent dev_local did not advance after upstream durability'
  test "$(git -C "$authority" rev-parse refs/heads/dev_local)" = "$upstream_u" || fail 'upstream dev_local did not select U'

  (cd "$lifecycle_root" && env PATH="$guard_bin:$PATH" OCA_REAL_GIT="$(command -v git)" \
    bash scripts/agent-cleanup-task-worktree.sh "$first_root" "ai/$first") >/dev/null
  test ! -e "$first_root" || fail 'original task remained as a hidden object source'
  if git -C "$lifecycle_root" config --local --get "includeIf.gitdir:./worktrees/OpenCodeAvalonia-$first.path" >/dev/null; then
    fail 'removed task retained a conditional hook include'
  fi

  fresh=offline-fresh
  (cd "$lifecycle_root" && env PATH="$guard_bin:$PATH" OCA_REAL_GIT="$(command -v git)" \
    bash scripts/agent-start-task-worktree.sh "$fresh" "$lifecycle_worktrees") >/dev/null
  fresh_root="$lifecycle_worktrees/OpenCodeAvalonia-$fresh"
  test -x "$(git -C "$fresh_root" rev-parse --path-format=absolute --git-path hooks)/pre-commit" \
    || fail 'fresh worktree lacks the automatic privacy guard'
  if git -C "$lifecycle_root" config --get core.hooksPath >/dev/null; then
    fail 'task hook activation also redirected the protected root'
  fi
  test "$(git -C "$fresh_root" rev-parse HEAD:upstream/opencode)" = "$upstream_u" || fail 'fresh parent gitlink did not select U'
  test "$(git -C "$fresh_root/upstream/opencode" rev-parse HEAD)" = "$upstream_u" || fail 'fresh detached submodule did not materialize U'
  test "$(git -C "$authority" rev-parse refs/heads/dev_local)" = "$upstream_u" || fail 'authority moved away from U'
  git -C "$authority" merge-base --is-ancestor "$upstream_u" refs/heads/dev_local || fail 'authority no longer contains U'
  if git -C "$fresh_root/upstream/opencode" symbolic-ref -q HEAD >/dev/null 2>&1; then
    fail 'fresh submodule is not detached'
  fi
  tests_run=$((tests_run + 1))
}

if [ "${1:-}" != --repair-focused-only ] \
  && [ "${1:-}" != --parent-retry-focused-only ] \
  && [ "${1:-}" != --cleanup-observability-focused-only ] \
  && [ "${1:-}" != --worker-cleanup-focused-only ] \
  && [ "${1:-}" != --cleanup-classification-focused-only ]; then
  run_earliest_offline_lifecycle
  printf 'Earliest offline lifecycle falsifier passed (%d case).\n' "$tests_run"
fi

if [ "${1:-}" = --early-falsifier-only ]; then
  exit 0
fi

expect_failure() {
  local label="$1" expected="$2" output
  shift 2
  if output="$("$@" 2>&1)"; then
    fail "$label unexpectedly succeeded"
  fi
  case "$output" in
    *"$expected"*) ;;
    *) fail "$label did not report '$expected': $output" ;;
  esac
}

assert_output_in_order() {
  local label="$1" output="$2" expected
  shift 2
  for expected in "$@"; do
    case "$output" in
      *"$expected"*) output="${output#*"$expected"}" ;;
      *) fail "$label did not emit '$expected' in order" ;;
    esac
  done
}

hash_path_or_missing() {
  local path="$1"
  if [ -L "$path" ]; then
    printf 'symlink:%s\n' "$(readlink -- "$path")"
  elif [ -f "$path" ]; then
    git hash-object --no-filters -- "$path"
  elif [ -e "$path" ]; then
    printf 'other\n'
  else
    printf 'missing\n'
  fi
}

capture_closeout_immutable_state() {
  local task="$1" branch="$2" fetch_head remote_ref field
  fetch_head="$(git -C "$task/upstream/opencode" rev-parse --path-format=absolute --git-path FETCH_HEAD)"
  remote_ref="$(git -C "$task/upstream/opencode" rev-parse --path-format=absolute --git-path refs/remotes/local/dev_local)"
  printf 'authority=%s\n' "$(git -C "$fixture_authority" rev-parse refs/heads/dev_local)"
  printf 'parent=%s\n' "$(git -C "$fixture_root" rev-parse dev_local)"
  printf 'root-upstream=%s\n' "$(git -C "$fixture_root/upstream/opencode" rev-parse HEAD)"
  printf 'root-status=%s\n' "$(git -C "$fixture_root" status --porcelain=v1 -z --ignored --untracked-files=all --ignore-submodules=none | git hash-object --stdin)"
  printf 'task=%s\n' "$(git -C "$task" rev-parse HEAD)"
  printf 'task-upstream=%s\n' "$(git -C "$task/upstream/opencode" rev-parse HEAD)"
  printf 'task-status=%s\n' "$(git -C "$task" status --porcelain=v1 -z --ignored --untracked-files=all --ignore-submodules=none | git hash-object --stdin)"
  printf 'upstream-status=%s\n' "$(git -C "$task/upstream/opencode" status --porcelain=v1 -z --ignored --untracked-files=all | git hash-object --stdin)"
  printf 'fetch-head=%s\n' "$(hash_path_or_missing "$fetch_head")"
  printf 'remote-ref=%s\n' "$(hash_path_or_missing "$remote_ref")"
  printf 'registration=%s\n' "$(git -C "$fixture_root" worktree list --porcelain | git hash-object --stdin)"
  for field in base verified pending-task pending-dev; do
    printf 'provenance-%s=%s\n' "$field" \
      "$(git -C "$task" config --get-all "branch.$branch.oca-dev-local-$field" 2>/dev/null | git hash-object --stdin)"
  done
}

normalized_cleanup_summary() {
  local output="$1" line
  while IFS= read -r line; do
    case "$line" in
      *'[agent-workflow:blocked] cleanup-readiness '*|*'[agent-workflow:blocked] cleanup-unknown-group '*)
        printf '%s\n' "$line"
        ;;
    esac
  done <<< "$output"
}

new_fixture() {
  local name="$1"
  fixture_root="$test_root/$name-root"
  fixture_worktrees="$test_root/$name-worktrees"
  fixture_seed="$test_root/$name-upstream-seed"
  fixture_source="$test_root/$name-upstream-source.git"
  fixture_guard="$test_root/$name-network-guard"
  mkdir -p -- "$fixture_root" "$fixture_worktrees" "$fixture_seed"
  git init --quiet --initial-branch=main "$fixture_seed"
  configure_identity "$fixture_seed"
  mkdir -p -- "$fixture_seed/.opencode"
  printf 'B\n' > "$fixture_seed/upstream.txt"
  printf 'node_modules/\n.bun/\n.turbo/\n.cache/\ndist/\nplaywright-report/\ntest-results/\n*.tsbuildinfo\n' > "$fixture_seed/.gitignore"
  printf 'node_modules\nplans\npackage.json\nbun.lock\n.gitignore\npackage-lock.json\nreferences/\n' > "$fixture_seed/.opencode/.gitignore"
  git -C "$fixture_seed" add upstream.txt .gitignore
  git -C "$fixture_seed" add -f .opencode/.gitignore
  git -C "$fixture_seed" commit --quiet -m B
  git clone --quiet --bare "$fixture_seed" "$fixture_source"
  fixture_b="$(git -C "$fixture_seed" rev-parse HEAD)"

  git init --quiet --initial-branch=dev_local "$fixture_root"
  configure_identity "$fixture_root"
  git -C "$fixture_root" remote add origin https://github.com/Simoyd/OpenCodeAvalonia.git
  git -C "$fixture_root" config remote.origin.fetch '+refs/heads/*:refs/remotes/origin/*'
  copy_workflow_scripts "$fixture_root"
  printf 'artifacts/\nTestResults/\n.vs/\n.idea/\ncoverage/\n**/bin/\n**/obj/\nupstream/opencode/node_modules/\nupstream/opencode/.bun/\nupstream/opencode/.turbo/\nupstream/opencode/.cache/\nupstream/opencode/dist/\n' > "$fixture_root/.gitignore"
  git -C "$fixture_root" -c protocol.file.allow=always submodule add --quiet "$fixture_source" upstream/opencode
  git -C "$fixture_root/upstream/opencode" remote set-url origin https://github.com/Simoyd/opencode.git
  git -C "$fixture_root/upstream/opencode" config --replace-all remote.origin.fetch '+refs/heads/*:refs/remotes/origin/*'
  git -C "$fixture_root" add .
  git -C "$fixture_root" commit --quiet -m base
  install_network_guard "$fixture_guard"
  (cd "$fixture_root" && env PATH="$fixture_guard:$PATH" OCA_REAL_GIT="$(command -v git)" \
    bash scripts/agent-bootstrap-local-upstream.sh "$fixture_worktrees") >/dev/null
  fixture_authority="$fixture_worktrees/OpenCodeAvalonia-upstream-opencode.git"
}

run_in_fixture() {
  local cwd="$1"
  shift
  (cd "$cwd" && env PATH="$fixture_guard:$PATH" OCA_REAL_GIT="$(command -v git)" "$@")
}

start_fixture_task() {
  local slug="$1"
  run_in_fixture "$fixture_root" bash scripts/agent-start-task-worktree.sh "$slug" "$fixture_worktrees" >/dev/null
  task_root="$fixture_worktrees/OpenCodeAvalonia-$slug"
  configure_identity "$task_root"
  configure_identity "$task_root/upstream/opencode"
}

close_fixture_task() {
  run_in_fixture "$1" bash scripts/agent-closeout-dev-local.sh --validation-evidence broad-fixture >/dev/null
}

test_bootstrap_idempotence_and_marker_matrix() {
  local marker_root="$test_root/marker-matrix" shape staging marker external output
  new_fixture bootstrap
  authority_tip="$(git -C "$fixture_authority" rev-parse refs/heads/dev_local)"
  run_in_fixture "$fixture_root" bash scripts/agent-bootstrap-local-upstream.sh "$fixture_worktrees" >/dev/null
  test "$(git -C "$fixture_authority" rev-parse refs/heads/dev_local)" = "$authority_tip" || fail 'idempotent bootstrap moved dev_local'
  test "$(git -C "$fixture_authority" symbolic-ref HEAD)" = refs/heads/dev_local || fail 'bootstrap HEAD is not symbolic dev_local'
  test -z "$(git -C "$fixture_authority" remote)" || fail 'permanent authority gained a remote'
  test "$(git -C "$fixture_authority" config --bool receive.denyDeletes)" = true || fail 'authority does not reject deletes'
  test "$(git -C "$fixture_authority" config --bool receive.denyNonFastForwards)" = true || fail 'authority does not reject non-fast-forward updates'

  mkdir -p -- "$marker_root"
  staging="$marker_root/exact"
  mkdir "$staging"
  printf '%s\n' "$fixture_authority" > "$staging/.oca-bootstrap-owner"
  bash -c 'source "$1"; oca_remove_owned_bootstrap_staging "$2" "$3"' _ \
    "$repo_root/scripts/agent-workflow-local.sh" "$staging" "$fixture_authority"
  test ! -e "$staging" || fail 'exact authority-plus-LF marker was not reclaimed'

  for shape in missing no-lf extra-lf extra-bytes symlink directory fifo; do
    staging="$marker_root/$shape"
    mkdir "$staging"
    marker="$staging/.oca-bootstrap-owner"
    case "$shape" in
      missing) ;;
      no-lf) printf %s "$fixture_authority" > "$marker" ;;
      extra-lf) printf '%s\n\n' "$fixture_authority" > "$marker" ;;
      extra-bytes) printf '%s\nextra' "$fixture_authority" > "$marker" ;;
      symlink)
        external="$marker_root/external-sentinel"
        printf 'keep\n' > "$external"
        ln -s "$external" "$marker"
        ;;
      directory) mkdir "$marker" ;;
      fifo) mkfifo "$marker" ;;
    esac
    output=''
    if output="$(bash -c 'source "$1"; oca_remove_owned_bootstrap_staging "$2" "$3"' _ \
        "$repo_root/scripts/agent-workflow-local.sh" "$staging" "$fixture_authority" 2>&1)"; then
      fail "ambiguous $shape bootstrap marker was reclaimed"
    fi
    case "$output" in *'ownership cannot be proven'*) ;; *) fail "marker $shape reported the wrong blocker: $output" ;; esac
    test -d "$staging" || fail "marker $shape evidence directory was removed"
    if [ "$shape" = symlink ]; then
      test -L "$marker" || fail 'marker symlink was replaced'
      test "$(cat "$external")" = keep || fail 'marker symlink target was touched'
    fi
  done
  tests_run=$((tests_run + 8))
}

test_transport_and_authority_exclusion() {
  local source_text before output
  new_fixture transport
  source_text="$(for script in agent-workflow-local.sh agent-bootstrap-local-upstream.sh agent-start-task-worktree.sh agent-closeout-dev-local.sh agent-cleanup-task-worktree.sh; do printf '\n%s\n' "$script"; cat "$repo_root/scripts/$script"; done)"
  case "$source_text" in
    *'push origin'*|*'push https://github.com/'*) fail 'ordinary shell source contains an Internet/origin push route' ;;
  esac
  case "$source_text" in *'push local '*) ;; *) fail 'ordinary shell source lacks the exact local push route' ;; esac
  before="$(git -C "$fixture_root/upstream/opencode" config --get remote.origin.url)"
  test "$before" = https://github.com/Simoyd/opencode.git || fail 'bootstrap changed the upstream origin URL'
  git -C "$fixture_root/upstream/opencode" config "url.https://example.invalid/rewrite.insteadOf" "$fixture_authority"
  output=''
  if output="$(bash -c 'source "$1"; oca_assert_effective_local_destination "$2" remote local push "$3"' _ \
      "$repo_root/scripts/agent-workflow-local.sh" "$fixture_root/upstream/opencode" "$fixture_authority" 2>&1)"; then
    fail 'effective URL rewrite was accepted for local push'
  fi
  case "$output" in *'not the exact canonical local path'*) ;; *) fail "rewrite blocker was not causal: $output" ;; esac
  git -C "$fixture_root/upstream/opencode" config --unset-all "url.https://example.invalid/rewrite.insteadOf"
  start_fixture_task upstream-opencode
  test "$task_root" != "$fixture_authority" || fail 'task allocation selected the permanent authority path'
  expect_failure 'authority cleanup exclusion' 'Task path is not a Git worktree' \
    run_in_fixture "$fixture_root" bash scripts/agent-cleanup-task-worktree.sh "$fixture_authority" ai/permanent-authority
  test -d "$fixture_authority" || fail 'allocation collision removed the permanent authority'
  tests_run=$((tests_run + 3))
}

test_registered_rollback_shape_matrix() {
  local slug shape submodule_git saved external output base partial_root
  new_fixture rollback

  partial_root="$fixture_worktrees/OpenCodeAvalonia-partial-none"
  mkdir "$partial_root"
  printf 'partial\n' > "$partial_root/sentinel"
  bash -c 'source "$1"; oca_rollback_partial_task_allocation "$2" "$3" "$4" "$5"' _ \
    "$repo_root/scripts/agent-workflow-local.sh" "$fixture_root" "$partial_root" ai/partial-none \
    "$(git -C "$fixture_root" rev-parse dev_local)"
  test ! -e "$partial_root" || fail 'partial pre-registration rollback retained its exact target'

  for shape in absent regular symlink directory fifo; do
    slug="rollback-$shape"
    start_fixture_task "$slug"
    base="$(git -C "$task_root" rev-parse HEAD)"
    submodule_git="$task_root/upstream/opencode/.git"
    case "$shape" in
      absent) rm -f -- "$submodule_git" ;;
      regular) ;;
      symlink)
        saved="$test_root/$slug-gitfile"
        mv -- "$submodule_git" "$saved"
        external="$test_root/$slug-external-sentinel"
        printf 'keep\n' > "$external"
        ln -s "$external" "$submodule_git"
        ;;
      directory) rm -f -- "$submodule_git"; mkdir "$submodule_git"; printf 'keep\n' > "$submodule_git/sentinel" ;;
      fifo) rm -f -- "$submodule_git"; mkfifo "$submodule_git" ;;
    esac
    output=''
    if [ "$shape" = absent ] || [ "$shape" = regular ]; then
      bash -c 'source "$1"; oca_rollback_created_task_allocation "$2" "$3" "$4" "$5"' _ \
        "$repo_root/scripts/agent-workflow-local.sh" "$fixture_root" "$task_root" "ai/$slug" "$base"
      test ! -e "$task_root" || fail "rollback $shape retained the allocation"
      git -C "$fixture_root" show-ref --verify --quiet "refs/heads/ai/$slug" && fail "rollback $shape retained the branch"
      continue
    fi
    if output="$(bash -c 'source "$1"; oca_rollback_created_task_allocation "$2" "$3" "$4" "$5"' _ \
        "$repo_root/scripts/agent-workflow-local.sh" "$fixture_root" "$task_root" "ai/$slug" "$base" 2>&1)"; then
      fail "rollback accepted $shape submodule .git"
    fi
    case "$output" in
      *'linked upstream/opencode Git identity'*|*'unexpected upstream/opencode Git identity shape'*) ;;
      *) fail "rollback $shape reported the wrong blocker: $output" ;;
    esac
    test -e "$task_root" || fail "rollback $shape removed the allocation"
    git -C "$fixture_root" worktree list --porcelain | grep -Fqx "worktree $task_root" || fail "rollback $shape removed registration"
    git -C "$fixture_root" show-ref --verify --quiet "refs/heads/ai/$slug" || fail "rollback $shape removed branch"
    test -n "$(git -C "$fixture_root" config --get "branch.ai/$slug.oca-dev-local-base")" || fail "rollback $shape removed provenance"
    case "$shape" in
      symlink) test -L "$submodule_git"; test "$(cat "$external")" = keep || fail 'rollback symlink touched external sentinel' ;;
      directory) test -f "$submodule_git/sentinel" || fail 'rollback directory sentinel was touched' ;;
      fifo) test -p "$submodule_git" || fail 'rollback FIFO was touched' ;;
    esac
  done
  tests_run=$((tests_run + 6))
}

install_allocation_failure_git_wrapper() {
  local bin="$1"
  mkdir -p -- "$bin"
  cat > "$bin/git" <<'EOF'
#!/usr/bin/env bash
set -euo pipefail
command_name=''
skip_next=no
for argument in "$@"; do
  if [ "$skip_next" = yes ]; then
    skip_next=no
    continue
  fi
  case "$argument" in
    -C|-c|--git-dir|--work-tree) skip_next=yes ;;
    -*) ;;
    *) command_name="$argument"; break ;;
  esac
done
if [ "$command_name" = worktree ] && [[ " $* " == *' worktree add '* ]] \
  && [ "${OCA_ALLOCATION_FAILURE_MODE:-}" != linked ]; then
  case "${OCA_ALLOCATION_FAILURE_MODE:-}" in
    pre)
      "$OCA_REAL_GIT" -C "$OCA_FAILURE_COORDINATOR" branch "$OCA_FAILURE_BRANCH" "$OCA_FAILURE_BASE"
      mkdir "$OCA_FAILURE_TARGET"
      printf 'owned partial allocation\n' > "$OCA_FAILURE_TARGET/owned-sentinel"
      exit 88
      ;;
    post)
      "$OCA_REAL_GIT" "$@"
      exit 89
      ;;
    ambiguous)
      "$OCA_REAL_GIT" -C "$OCA_FAILURE_COORDINATOR" worktree add -b "$OCA_FAILURE_BRANCH" \
        "$OCA_FAILURE_OTHER_TARGET" "$OCA_FAILURE_BASE"
      mkdir "$OCA_FAILURE_TARGET"
      printf 'ambiguous target\n' > "$OCA_FAILURE_TARGET/ambiguous-sentinel"
      exit 90
      ;;
  esac
fi
if [ "$command_name" = submodule ] && [[ " $* " == *' submodule update '* ]] \
  && [ "${OCA_ALLOCATION_FAILURE_MODE:-}" = linked ]; then
  "$OCA_REAL_GIT" "$@"
  mv -- "$OCA_FAILURE_TARGET/upstream/opencode/.git" "$OCA_FAILURE_SAVED_GITFILE"
  printf 'external identity\n' > "$OCA_FAILURE_EXTERNAL_IDENTITY"
  ln -s "$OCA_FAILURE_EXTERNAL_IDENTITY" "$OCA_FAILURE_TARGET/upstream/opencode/.git"
  exit 91
fi
exec "$OCA_REAL_GIT" "$@"
EOF
  chmod +x "$bin/git"
}

test_production_entry_allocation_rollbacks() {
  local mode slug branch target base wrapper root_before authority_before unrelated unrelated_path
  local other_target output external_identity saved_gitfile
  new_fixture entry-rollback
  wrapper="$test_root/allocation-failure-git"
  install_allocation_failure_git_wrapper "$wrapper"
  base="$(git -C "$fixture_root" rev-parse dev_local)"
  root_before="$base"
  authority_before="$(git -C "$fixture_authority" rev-parse refs/heads/dev_local)"
  unrelated=rollback-unrelated
  unrelated_path="$fixture_worktrees/OpenCodeAvalonia-$unrelated"
  git -C "$fixture_root" worktree add --quiet -b "ai/$unrelated" "$unrelated_path" dev_local

  for mode in pre post; do
    slug="entry-$mode"
    branch="ai/$slug"
    target="$fixture_worktrees/OpenCodeAvalonia-$slug"
    output=''
    if output="$(cd "$fixture_root" && env \
        PATH="$wrapper:$PATH" OCA_REAL_GIT="$(command -v git)" \
        OCA_ALLOCATION_FAILURE_MODE="$mode" OCA_FAILURE_COORDINATOR="$fixture_root" \
        OCA_FAILURE_BRANCH="$branch" OCA_FAILURE_BASE="$base" OCA_FAILURE_TARGET="$target" \
        bash scripts/agent-start-task-worktree.sh "$slug" "$fixture_worktrees" 2>&1)"; then
      fail "production entry $mode-registration failure unexpectedly succeeded"
    fi
    case "$output" in *'exact partial allocation rollback succeeded'*|*'exact registered allocation rollback succeeded'*) ;;
      *) fail "production entry $mode-registration rollback reported the wrong result: $output" ;;
    esac
    test ! -e "$target" || fail "production entry $mode-registration rollback retained target"
    git -C "$fixture_root" worktree list --porcelain | grep -Fqx "worktree $target" \
      && fail "production entry $mode-registration rollback retained registration"
    git -C "$fixture_root" show-ref --verify --quiet "refs/heads/$branch" \
      && fail "production entry $mode-registration rollback retained branch"
    for field in base verified pending-task pending-dev; do
      git -C "$fixture_root" config --get-all "branch.$branch.oca-dev-local-$field" >/dev/null 2>&1 \
        && fail "production entry $mode-registration rollback retained $field provenance"
    done
    test "$(git -C "$fixture_root" rev-parse dev_local)" = "$root_before" || fail 'allocation rollback advanced dev_local'
    test "$(git -C "$fixture_authority" rev-parse refs/heads/dev_local)" = "$authority_before" || fail 'allocation rollback advanced upstream authority'
    git -C "$fixture_root" worktree list --porcelain | grep -Fqx "worktree $unrelated_path" \
      || fail 'allocation rollback removed unrelated registration'
  done

  slug=entry-ambiguous
  branch="ai/$slug"
  target="$fixture_worktrees/OpenCodeAvalonia-$slug"
  other_target="$fixture_worktrees/OpenCodeAvalonia-entry-ambiguous-linked"
  expect_failure 'production entry ambiguous registration' 'ambiguous worktree registration' \
    env PATH="$wrapper:$PATH" OCA_REAL_GIT="$(command -v git)" \
      OCA_ALLOCATION_FAILURE_MODE=ambiguous OCA_FAILURE_COORDINATOR="$fixture_root" \
      OCA_FAILURE_BRANCH="$branch" OCA_FAILURE_BASE="$base" OCA_FAILURE_TARGET="$target" \
      OCA_FAILURE_OTHER_TARGET="$other_target" \
      bash -c "cd \"\$1\" && bash scripts/agent-start-task-worktree.sh \"\$2\" \"\$3\"" _ \
      "$fixture_root" "$slug" "$fixture_worktrees"
  test -f "$target/ambiguous-sentinel" || fail 'ambiguous production-entry target was not retained'
  test -d "$other_target" || fail 'ambiguous linked registration path was not retained'
  git -C "$fixture_root" worktree list --porcelain | grep -Fqx "worktree $other_target" \
    || fail 'ambiguous production-entry registration was removed'
  git -C "$fixture_root" show-ref --verify --quiet "refs/heads/$branch" \
    || fail 'ambiguous production-entry branch was removed'
  git -C "$fixture_root" config --get-all "branch.$branch.oca-dev-local-base" >/dev/null 2>&1 \
    && fail 'ambiguous production-entry failure created provenance'

  slug=entry-linked
  branch="ai/$slug"
  target="$fixture_worktrees/OpenCodeAvalonia-$slug"
  external_identity="$test_root/entry-linked-external-identity"
  saved_gitfile="$test_root/entry-linked-saved-gitfile"
  expect_failure 'production entry linked submodule identity' 'linked upstream/opencode Git identity' \
    env PATH="$wrapper:$PATH" OCA_REAL_GIT="$(command -v git)" \
      OCA_ALLOCATION_FAILURE_MODE=linked OCA_FAILURE_COORDINATOR="$fixture_root" \
      OCA_FAILURE_BRANCH="$branch" OCA_FAILURE_BASE="$base" OCA_FAILURE_TARGET="$target" \
      OCA_FAILURE_EXTERNAL_IDENTITY="$external_identity" OCA_FAILURE_SAVED_GITFILE="$saved_gitfile" \
      bash -c "cd \"\$1\" && bash scripts/agent-start-task-worktree.sh \"\$2\" \"\$3\"" _ \
      "$fixture_root" "$slug" "$fixture_worktrees"
  test -L "$target/upstream/opencode/.git" || fail 'linked production-entry identity was not retained'
  test "$(cat "$external_identity")" = 'external identity' || fail 'linked production-entry external identity was touched'
  git -C "$fixture_root" worktree list --porcelain | grep -Fqx "worktree $target" \
    || fail 'linked production-entry registration was removed'
  git -C "$fixture_root" show-ref --verify --quiet "refs/heads/$branch" \
    || fail 'linked production-entry branch was removed'
  git -C "$fixture_root" config --get-all "branch.$branch.oca-dev-local-base" >/dev/null 2>&1 \
    && fail 'linked production-entry failure created provenance'
  test "$(git -C "$fixture_root" rev-parse dev_local)" = "$root_before" || fail 'fail-closed allocation advanced dev_local'
  test "$(git -C "$fixture_authority" rev-parse refs/heads/dev_local)" = "$authority_before" || fail 'fail-closed allocation advanced upstream authority'
  git -C "$fixture_root" worktree list --porcelain | grep -Fqx "worktree $unrelated_path" \
    || fail 'fail-closed allocation removed unrelated registration'
  tests_run=$((tests_run + 4))
}

commit_parent_change() {
  local root="$1" name="$2"
  printf '%s\n' "$name" > "$root/$name.txt"
  git -C "$root" add "$name.txt"
  git -C "$root" commit --quiet -m "$name"
}

install_closeout_failure_git_wrapper() {
  local bin="$1"
  mkdir -p -- "$bin"
  cat > "$bin/git" <<'EOF'
#!/usr/bin/env bash
set -euo pipefail
repo=''
command_name=''
skip_next=no
for argument in "$@"; do
  if [ "$skip_next" = yes ]; then
    [ -n "$repo" ] || repo="$argument"
    skip_next=no
    continue
  fi
  case "$argument" in
    -C) skip_next=yes ;;
    -c|--git-dir|--work-tree) skip_next=yes ;;
    -*) ;;
    *) command_name="$argument"; break ;;
  esac
done
if [ "$command_name" = fetch ] || [ "$command_name" = push ] || [ "$command_name" = ls-remote ]; then
  for argument in "$@"; do
    case "$argument" in
      origin|http://*|https://*|ssh://*|git://*|git@*)
        printf 'Network route rejected by fixture: %s\n' "$argument" >&2
        exit 97
        ;;
    esac
  done
fi
case "${OCA_CLOSEOUT_FAILURE_MODE:-}" in
  fetch)
    if [ "$command_name" = fetch ] && [ "$repo" = "$OCA_CLOSEOUT_FAILURE_REPO" ]; then
      printf 'Injected closeout fetch failure.\n' >&2
      exit 92
    fi
    ;;
  parent-ff)
    if [ "$command_name" = merge ] && [ "$repo" = "$OCA_CLOSEOUT_FAILURE_REPO" ] \
      && [[ " $* " == *' --ff-only '* ]]; then
      printf 'Injected parent fast-forward failure.\n' >&2
      exit 93
    fi
    ;;
  root-align)
    if [ "$command_name" = checkout ] && [ "$repo" = "$OCA_CLOSEOUT_FAILURE_REPO" ] \
      && [[ " $* " == *' --detach '* ]]; then
      printf 'Injected root alignment failure.\n' >&2
      exit 94
    fi
    ;;
  pending-replacement)
    if [ "$command_name" = config ] && [[ " $* " == *' --file '* ]] \
      && [[ " $* " == *'.oca-dev-local-pending-dev'* ]] \
      && [[ " $* " == *' --replace-all '* ]]; then
      printf 'Injected pending-pair replacement failure.\n' >&2
      exit 95
    fi
    ;;
esac
exec "$OCA_REAL_GIT" "$@"
EOF
  chmod +x "$bin/git"
}

run_closeout_with_failure() {
  local root="$1" mode="$2" failure_repo="$3"
  shift 3
  (cd "$root" && env \
    PATH="$closeout_failure_bin:$PATH" OCA_REAL_GIT="$(command -v git)" \
    OCA_CLOSEOUT_FAILURE_MODE="$mode" OCA_CLOSEOUT_FAILURE_REPO="$failure_repo" \
    bash scripts/agent-closeout-dev-local.sh "$@")
}

test_parent_privacy_gate() {
  local before hooks closeout_failure_bin="$test_root/privacy-fetch"
  new_fixture privacy
  git -C "$fixture_root/upstream/opencode" switch --quiet --detach
  start_fixture_task retained
  hooks="$(git -C "$task_root" config --get core.hooksPath)"
  # A conflicting default hook must reject a second allocation without
  # deinitializing anything registered for the protected or retained checkout.
  printf '#!/bin/sh\nexit 0\n' > "$fixture_root/.git/hooks/pre-commit"
  chmod +x "$fixture_root/.git/hooks/pre-commit"
  expect_failure 'installation conflict' 'existing hooks' \
    run_in_fixture "$fixture_root" bash scripts/agent-start-task-worktree.sh conflict "$fixture_worktrees"
  test ! -e "$fixture_worktrees/OpenCodeAvalonia-conflict" || fail 'failed hook install retained a worktree'
  assert_fixture_root_upstream_ready 'failed hook install'
  case "$(git -C "$task_root" submodule status upstream/opencode)" in ' '*) ;; *) fail 'retained registration lost' ;; esac
  test "$(git -C "$task_root" config --get core.hooksPath)" = "$hooks" || fail 'retained hook scope changed'

  # Import a pre-existing commit from the fixture root. A fast-forward isn't a
  # commit and therefore needs the separate outgoing check under the lock.
  git -C "$fixture_root" switch --quiet -c incoming
  printf '/home/%s\n' fixture-person > "$fixture_root/private.txt"
  git -C "$fixture_root" add private.txt
  git -C "$fixture_root" commit --quiet -m incoming
  git -C "$fixture_root" switch --quiet dev_local
  git -C "$task_root" merge --quiet --ff-only incoming
  install_closeout_failure_git_wrapper "$closeout_failure_bin"
  before="$(capture_closeout_immutable_state "$task_root" ai/retained)"
  expect_failure 'outgoing closeout guard' 'personal profile path' \
    run_closeout_with_failure "$task_root" fetch "$task_root/upstream/opencode" --validation-evidence fixture
  expect_failure 'outgoing preparation guard' 'personal profile path' \
    run_closeout_with_failure "$task_root" fetch "$task_root/upstream/opencode" --prepare-divergence
  test "$(capture_closeout_immutable_state "$task_root" ai/retained)" = "$before" \
    || fail 'rejected outgoing history changed state'
  tests_run=$((tests_run + 3))
}

prepare_parent_exact_merge() {
  local slug="$1"
  start_fixture_task "$slug"
  commit_parent_change "$task_root" "$slug-task"
  parent_pending_task="$(git -C "$task_root" rev-parse HEAD)"
  parent_verified_before="$(git -C "$task_root" config --get "branch.ai/$slug.oca-dev-local-verified")"
  commit_parent_change "$fixture_root" "$slug-dev"
  parent_pending_dev="$(git -C "$fixture_root" rev-parse HEAD)"
  run_in_fixture "$task_root" bash scripts/agent-closeout-dev-local.sh --prepare-divergence >/dev/null
  test "$(git -C "$task_root" config --get "branch.ai/$slug.oca-dev-local-pending-task")" = "$parent_pending_task" \
    || fail "$slug preparation did not record pending task parent"
  test "$(git -C "$task_root" config --get "branch.ai/$slug.oca-dev-local-pending-dev")" = "$parent_pending_dev" \
    || fail "$slug preparation did not record pending dev parent"
  git -C "$task_root" commit --quiet -m "$slug exact parent merge"
  parent_exact_merge="$(git -C "$task_root" rev-parse HEAD)"
}

assert_parent_pending_pair() {
  local root="$1" slug="$2" expected_verified="$3" expected_task="$4" expected_dev="$5" label="$6"
  test "$(git -C "$root" config --get "branch.ai/$slug.oca-dev-local-verified")" = "$expected_verified" \
    || fail "$label changed persistent verified provenance"
  test "$(git -C "$root" config --get "branch.ai/$slug.oca-dev-local-pending-task")" = "$expected_task" \
    || fail "$label changed pending-task provenance"
  test "$(git -C "$root" config --get "branch.ai/$slug.oca-dev-local-pending-dev")" = "$expected_dev" \
    || fail "$label changed pending-dev provenance"
}

assert_parent_pending_consumed() {
  local root="$1" slug="$2" expected_verified="$3" label="$4"
  test "$(git -C "$root" config --get "branch.ai/$slug.oca-dev-local-verified")" = "$expected_verified" \
    || fail "$label did not advance verified provenance at completion"
  git -C "$root" config --get-all "branch.ai/$slug.oca-dev-local-pending-task" >/dev/null 2>&1 \
    && fail "$label retained pending-task provenance"
  git -C "$root" config --get-all "branch.ai/$slug.oca-dev-local-pending-dev" >/dev/null 2>&1 \
    && fail "$label retained pending-dev provenance"
  return 0
}

advance_task_upstream() {
  local root="$1" branch="$2" name="$3"
  git -C "$root/upstream/opencode" switch --quiet -c "$branch"
  printf '%s\n' "$name" > "$root/upstream/opencode/$name.txt"
  git -C "$root/upstream/opencode" add "$name.txt"
  git -C "$root/upstream/opencode" commit --quiet -m "$name"
  git -C "$root" add upstream/opencode
  git -C "$root" commit --quiet -m "select $name upstream"
}

test_parent_pending_completion_lifetime() {
  local slug root_before authority_before replacement replacement_tree output final_upstream
  local newer_dev replacement_task replacement_dev second_merge wrong_order root_status
  closeout_failure_bin="$test_root/closeout-failure-git"
  install_closeout_failure_git_wrapper "$closeout_failure_bin"

  new_fixture parent-auth-failure
  slug=parent-auth-failure
  prepare_parent_exact_merge "$slug"
  root_before="$(git -C "$fixture_root" rev-parse dev_local)"
  authority_before="$(git -C "$fixture_authority" rev-parse refs/heads/dev_local)"
  expect_failure 'post-authentication pre-parent failure' 'Injected closeout fetch failure' \
    run_closeout_with_failure "$task_root" fetch "$task_root/upstream/opencode" \
      --validation-evidence parent-auth-failure
  assert_parent_pending_pair "$task_root" "$slug" "$parent_verified_before" "$parent_pending_task" "$parent_pending_dev" \
    'post-authentication pre-parent failure'
  replacement_tree="$(git -C "$task_root" rev-parse 'HEAD^{tree}')"
  replacement="$(printf 'linear substitution\n' | git -C "$task_root" commit-tree "$replacement_tree" -p "$parent_pending_dev")"
  git -C "$task_root" reset --hard --quiet "$replacement"
  expect_failure 'linear substitution retry' 'recorded exact two-parent dev_local merge is missing' \
    run_in_fixture "$task_root" bash scripts/agent-closeout-dev-local.sh --validation-evidence substitution
  test "$(git -C "$fixture_root" rev-parse dev_local)" = "$root_before" || fail 'linear substitution advanced parent authority'
  test "$(git -C "$fixture_authority" rev-parse refs/heads/dev_local)" = "$authority_before" || fail 'linear substitution advanced upstream authority'

  new_fixture parent-upstream-pre-ff
  slug=parent-upstream-pre-ff
  prepare_parent_exact_merge "$slug"
  advance_task_upstream "$task_root" parent-pre-ff parent-upstream-pre-ff
  final_upstream="$(git -C "$task_root/upstream/opencode" rev-parse HEAD)"
  root_before="$(git -C "$fixture_root" rev-parse dev_local)"
  expect_failure 'upstream advance before parent failure' 'Injected parent fast-forward failure' \
    run_closeout_with_failure "$task_root" parent-ff "$fixture_root" \
      --validation-evidence parent-pre-ff
  test "$(git -C "$fixture_authority" rev-parse refs/heads/dev_local)" = "$final_upstream" \
    || fail 'upstream authority did not advance before injected parent pre-FF failure'
  assert_parent_pending_pair "$task_root" "$slug" "$parent_verified_before" "$parent_pending_task" "$parent_pending_dev" \
    'upstream advance before parent failure'
  replacement_tree="$(git -C "$task_root" rev-parse 'HEAD^{tree}')"
  replacement="$(printf 'upstream-retaining substitution\n' | git -C "$task_root" commit-tree "$replacement_tree" -p "$parent_pending_dev")"
  git -C "$task_root" reset --hard --quiet "$replacement"
  expect_failure 'upstream-advanced substitution retry' 'recorded exact two-parent dev_local merge is missing' \
    run_in_fixture "$task_root" bash scripts/agent-closeout-dev-local.sh --validation-evidence substitution
  test "$(git -C "$fixture_root" rev-parse dev_local)" = "$root_before" || fail 'upstream-advanced substitution moved parent authority'
  test "$(git -C "$fixture_authority" rev-parse refs/heads/dev_local)" = "$final_upstream" \
    || fail 'upstream-advanced substitution moved upstream authority again'

  new_fixture parent-root-prepare
  slug=parent-root-prepare
  prepare_parent_exact_merge "$slug"
  root_before="$(git -C "$fixture_root" rev-parse dev_local)"
  expect_failure 'root preparation before parent FF' 'Injected closeout fetch failure' \
    run_closeout_with_failure "$task_root" fetch "$fixture_root/upstream/opencode" \
      --validation-evidence root-prepare
  assert_parent_pending_pair "$task_root" "$slug" "$parent_verified_before" "$parent_pending_task" "$parent_pending_dev" \
    'root preparation before parent FF'
  test "$(git -C "$fixture_root" rev-parse dev_local)" = "$root_before" || fail 'root preparation failure advanced parent authority'

  new_fixture parent-root-align
  slug=parent-root-align
  prepare_parent_exact_merge "$slug"
  advance_task_upstream "$task_root" root-align-u parent-root-align
  final_upstream="$(git -C "$task_root/upstream/opencode" rev-parse HEAD)"
  expect_failure 'post-FF root alignment' 'Injected root alignment failure' \
    run_closeout_with_failure "$task_root" root-align "$fixture_root/upstream/opencode" \
      --validation-evidence root-align
  test "$(git -C "$fixture_root" rev-parse dev_local)" = "$(git -C "$task_root" rev-parse HEAD)" \
    || fail 'post-FF root alignment fixture did not advance parent first'
  root_status="$(git -C "$fixture_root" status --short --ignore-submodules=none)"
  test "$root_status" = ' M upstream/opencode' || fail "post-FF root mismatch was not isolated: $root_status"
  assert_parent_pending_pair "$task_root" "$slug" "$parent_verified_before" "$parent_pending_task" "$parent_pending_dev" \
    'post-FF root alignment failure'
  close_fixture_task "$task_root"
  assert_parent_pending_consumed "$task_root" "$slug" "$(git -C "$task_root" rev-parse HEAD)" \
    'authenticated contained recovery'
  test "$(git -C "$fixture_root/upstream/opencode" rev-parse HEAD)" = "$final_upstream" \
    || fail 'contained recovery did not align root upstream HEAD'

  new_fixture parent-normal-completion
  slug=parent-normal-completion
  prepare_parent_exact_merge "$slug"
  close_fixture_task "$task_root"
  assert_parent_pending_consumed "$task_root" "$slug" "$parent_exact_merge" 'normal parent FF completion'

  new_fixture parent-newer-dev
  slug=parent-newer-dev
  prepare_parent_exact_merge "$slug"
  commit_parent_change "$fixture_root" parent-newer-dev-second
  newer_dev="$(git -C "$fixture_root" rev-parse HEAD)"
  expect_failure 'pending-pair replacement transaction' 'prior complete provenance remains authoritative' \
    run_closeout_with_failure "$task_root" pending-replacement "$task_root" --prepare-divergence
  assert_parent_pending_pair "$task_root" "$slug" "$parent_verified_before" "$parent_pending_task" "$parent_pending_dev" \
    'failed pending-pair replacement transaction'
  run_in_fixture "$task_root" bash scripts/agent-closeout-dev-local.sh --prepare-divergence >/dev/null
  replacement_task="$(git -C "$task_root" config --get "branch.ai/$slug.oca-dev-local-pending-task")"
  replacement_dev="$(git -C "$task_root" config --get "branch.ai/$slug.oca-dev-local-pending-dev")"
  test "$replacement_task" = "$parent_exact_merge" || fail 'newer-dev replacement did not record current task tip'
  test "$replacement_dev" = "$newer_dev" || fail 'newer-dev replacement did not record current dev tip'
  git -C "$task_root" merge-base --is-ancestor "$parent_exact_merge" "$replacement_task" \
    || fail 'replacement task tip does not retain the old exact merge'
  test "$(git -C "$task_root" rev-parse MERGE_HEAD)" = "$newer_dev" || fail 'newer-dev preparation selected wrong second parent'
  git -C "$task_root" commit --quiet -m 'second exact parent merge'
  second_merge="$(git -C "$task_root" rev-parse HEAD)"
  read -r _ actual_first actual_second <<< "$(git -C "$task_root" rev-list --parents -n 1 HEAD)"
  if [ "$actual_first" != "$replacement_task" ] || [ "$actual_second" != "$newer_dev" ]; then
    fail 'second parent merge is not exact task-first/newer-dev-second'
  fi
  close_fixture_task "$task_root"
  assert_parent_pending_consumed "$task_root" "$slug" "$second_merge" 'second exact parent merge completion'

  new_fixture parent-newer-substitution
  slug=parent-newer-substitution
  prepare_parent_exact_merge "$slug"
  commit_parent_change "$fixture_root" parent-newer-substitution-second
  newer_dev="$(git -C "$fixture_root" rev-parse HEAD)"
  run_in_fixture "$task_root" bash scripts/agent-closeout-dev-local.sh --prepare-divergence >/dev/null
  replacement_task="$(git -C "$task_root" config --get "branch.ai/$slug.oca-dev-local-pending-task")"
  replacement_dev="$(git -C "$task_root" config --get "branch.ai/$slug.oca-dev-local-pending-dev")"
  git -C "$task_root" merge --abort
  replacement_tree="$(git -C "$task_root" rev-parse 'HEAD^{tree}')"
  wrong_order="$(printf 'wrong-order newer substitution\n' | git -C "$task_root" commit-tree "$replacement_tree" -p "$newer_dev" -p "$replacement_task")"
  git -C "$task_root" reset --hard --quiet "$wrong_order"
  root_before="$(git -C "$fixture_root" rev-parse dev_local)"
  authority_before="$(git -C "$fixture_authority" rev-parse refs/heads/dev_local)"
  expect_failure 'newer-dev substituted merge' 'recorded exact two-parent dev_local merge is missing' \
    run_in_fixture "$task_root" bash scripts/agent-closeout-dev-local.sh --validation-evidence newer-substitution
  assert_parent_pending_pair "$task_root" "$slug" "$parent_verified_before" "$replacement_task" "$replacement_dev" \
    'newer-dev substituted merge rejection'
  test "$(git -C "$fixture_root" rev-parse dev_local)" = "$root_before" || fail 'newer-dev substitution advanced parent authority'
  test "$(git -C "$fixture_authority" rev-parse refs/heads/dev_local)" = "$authority_before" || fail 'newer-dev substitution advanced upstream authority'

  tests_run=$((tests_run + 8))
}

test_closeout_paths_and_failures() {
  local authority_before root_before old first_parent second_parent upstream_tip parent_tip first_outgoing second_outgoing missing
  new_fixture closeout
  authority_before="$(git -C "$fixture_authority" rev-parse refs/heads/dev_local)"

  start_fixture_task unchanged
  commit_parent_change "$task_root" unchanged
  parent_tip="$(git -C "$task_root" rev-parse HEAD)"
  close_fixture_task "$task_root"
  test "$(git -C "$fixture_root" rev-parse dev_local)" = "$parent_tip" || fail 'unchanged closeout did not advance parent'
  test "$(git -C "$fixture_authority" rev-parse refs/heads/dev_local)" = "$authority_before" || fail 'unchanged closeout moved upstream authority'

  git -C "$fixture_root/upstream/opencode" switch --quiet -c authority-advance "$fixture_b"
  printf 'authority\n' > "$fixture_root/upstream/opencode/authority.txt"
  git -C "$fixture_root/upstream/opencode" add authority.txt
  git -C "$fixture_root/upstream/opencode" commit --quiet -m authority
  git -C "$fixture_root/upstream/opencode" push --quiet local "HEAD:refs/heads/dev_local"
  git -C "$fixture_root/upstream/opencode" checkout --quiet --detach "$fixture_b"

  start_fixture_task upstream-divergence
  old="$fixture_b"
  git -C "$task_root/upstream/opencode" switch --quiet -c divergent-upstream "$old"
  printf 'divergent\n' > "$task_root/upstream/opencode/divergent.txt"
  git -C "$task_root/upstream/opencode" add divergent.txt
  git -C "$task_root/upstream/opencode" commit --quiet -m divergent
  first_parent="$(git -C "$task_root/upstream/opencode" rev-parse HEAD)"
  git -C "$task_root" add upstream/opencode
  git -C "$task_root" commit --quiet -m 'select divergent upstream'
  run_in_fixture "$task_root" bash scripts/agent-closeout-dev-local.sh --prepare-divergence >/dev/null
  second_parent="$(git -C "$fixture_authority" rev-parse refs/heads/dev_local)"
  test "$(git -C "$task_root/upstream/opencode" rev-parse MERGE_HEAD)" = "$second_parent" || fail 'upstream divergence second parent is wrong'
  git -C "$task_root/upstream/opencode" commit --quiet -m 'merge upstream dev_local'
  upstream_tip="$(git -C "$task_root/upstream/opencode" rev-parse HEAD)"
  read -r _ actual_first actual_second <<< "$(git -C "$task_root/upstream/opencode" rev-list --parents -n 1 HEAD)"
  if [ "$actual_first" != "$first_parent" ] || [ "$actual_second" != "$second_parent" ]; then
    fail 'upstream merge parents are not ordered task/local'
  fi
  git -C "$task_root" add upstream/opencode
  git -C "$task_root" commit --quiet -m 'select upstream merge'
  close_fixture_task "$task_root"
  test "$(git -C "$fixture_authority" rev-parse refs/heads/dev_local)" = "$upstream_tip" || fail 'upstream divergence did not advance authority first'

  start_fixture_task parent-divergence
  commit_parent_change "$task_root" parent-task
  first_parent="$(git -C "$task_root" rev-parse HEAD)"
  commit_parent_change "$fixture_root" parent-dev
  second_parent="$(git -C "$fixture_root" rev-parse HEAD)"
  run_in_fixture "$task_root" bash scripts/agent-closeout-dev-local.sh --prepare-divergence >/dev/null
  test "$(git -C "$task_root" rev-parse MERGE_HEAD)" = "$second_parent" || fail 'parent divergence second parent is wrong'
  git -C "$task_root" commit --quiet -m 'merge parent dev_local'
  read -r _ actual_first actual_second <<< "$(git -C "$task_root" rev-list --parents -n 1 HEAD)"
  if [ "$actual_first" != "$first_parent" ] || [ "$actual_second" != "$second_parent" ]; then
    fail 'parent merge parents are not ordered task/dev_local'
  fi
  close_fixture_task "$task_root"

  start_fixture_task all-outgoing
  git -C "$task_root/upstream/opencode" switch --quiet -c all-outgoing
  printf 'first\n' > "$task_root/upstream/opencode/first.txt"
  git -C "$task_root/upstream/opencode" add first.txt
  git -C "$task_root/upstream/opencode" commit --quiet -m first
  first_outgoing="$(git -C "$task_root/upstream/opencode" rev-parse HEAD)"
  git -C "$task_root" add upstream/opencode
  git -C "$task_root" commit --quiet -m 'select first outgoing'
  printf 'second\n' > "$task_root/upstream/opencode/second.txt"
  git -C "$task_root/upstream/opencode" add second.txt
  git -C "$task_root/upstream/opencode" commit --quiet -m second
  second_outgoing="$(git -C "$task_root/upstream/opencode" rev-parse HEAD)"
  git -C "$task_root" add upstream/opencode
  git -C "$task_root" commit --quiet -m 'select second outgoing'
  close_fixture_task "$task_root"
  git -C "$fixture_authority" merge-base --is-ancestor "$first_outgoing" refs/heads/dev_local || fail 'first outgoing gitlink was not retained'
  git -C "$fixture_authority" merge-base --is-ancestor "$second_outgoing" refs/heads/dev_local || fail 'second outgoing gitlink was not retained'

  start_fixture_task stale-upstream
  root_before="$(git -C "$fixture_root" rev-parse dev_local)"
  git -C "$task_root/upstream/opencode" switch --quiet -c stale-upstream "$fixture_b"
  git -C "$task_root" add upstream/opencode
  git -C "$task_root" commit --quiet -m 'select stale upstream'
  expect_failure 'stale upstream' 'stale behind permanent upstream dev_local' \
    run_in_fixture "$task_root" bash scripts/agent-closeout-dev-local.sh --validation-evidence broad-fixture
  test "$(git -C "$fixture_root" rev-parse dev_local)" = "$root_before" || fail 'stale upstream advanced parent'

  start_fixture_task missing-upstream
  root_before="$(git -C "$fixture_root" rev-parse dev_local)"
  missing=1111111111111111111111111111111111111111
  git -C "$task_root" update-index --cacheinfo "160000,$missing,upstream/opencode"
  git -C "$task_root" commit --quiet -m 'select missing upstream'
  expect_failure 'missing upstream gitlink' 'Worktree has tracked changes' \
    run_in_fixture "$task_root" bash scripts/agent-closeout-dev-local.sh --validation-evidence broad-fixture
  test "$(git -C "$fixture_root" rev-parse dev_local)" = "$root_before" || fail 'missing upstream gitlink advanced parent'

  start_fixture_task uncontained-outgoing
  root_before="$(git -C "$fixture_root" rev-parse dev_local)"
  git -C "$task_root/upstream/opencode" switch --quiet -c orphan-upstream "$fixture_b"
  printf 'orphan\n' > "$task_root/upstream/opencode/orphan.txt"
  git -C "$task_root/upstream/opencode" add orphan.txt
  git -C "$task_root/upstream/opencode" commit --quiet -m orphan
  git -C "$task_root" add upstream/opencode
  git -C "$task_root" commit --quiet -m 'select orphan'
  git -C "$task_root/upstream/opencode" switch --quiet -c final-upstream "$(git -C "$fixture_authority" rev-parse refs/heads/dev_local)"
  git -C "$task_root" add upstream/opencode
  git -C "$task_root" commit --quiet -m 'restore authority tip'
  expect_failure 'uncontained outgoing gitlink' 'exact two-parent divergence merge' \
    run_in_fixture "$task_root" bash scripts/agent-closeout-dev-local.sh --validation-evidence broad-fixture
  test "$(git -C "$fixture_root" rev-parse dev_local)" = "$root_before" || fail 'uncontained outgoing gitlink advanced parent'

  tests_run=$((tests_run + 7))
}

commit_upstream_shape() {
  local root="$1" tree="$2" message="$3"
  shift 3
  local -a parent_args=()
  while [ "$#" -gt 0 ]; do
    parent_args+=(-p "$1")
    shift
  done
  printf '%s\n' "$message" | git -C "$root" commit-tree "$tree" "${parent_args[@]}"
}

test_upstream_final_transition_authentication() {
  local shape upstream_branch authority_tip task_upstream final extra exact_merge root_before task_tip
  local provenance_base provenance_verified output
  local -a parents=()
  for shape in normal reversed wrong-first wrong-second octopus replacement hidden-post-merge; do
    new_fixture "transition-$shape"
    git -C "$fixture_root/upstream/opencode" switch --quiet -c authority-advance "$fixture_b"
    printf '%s\n' "$shape authority" > "$fixture_root/upstream/opencode/authority-$shape.txt"
    git -C "$fixture_root/upstream/opencode" add "authority-$shape.txt"
    git -C "$fixture_root/upstream/opencode" commit --quiet -m "$shape-authority"
    git -C "$fixture_root/upstream/opencode" push --quiet local 'HEAD:refs/heads/dev_local'
    authority_tip="$(git -C "$fixture_authority" rev-parse refs/heads/dev_local)"
    git -C "$fixture_root/upstream/opencode" checkout --quiet --detach "$fixture_b"

    start_fixture_task "transition-$shape"
    upstream_branch="transition-$shape"
    [ "$shape" != hidden-post-merge ] || upstream_branch=transition-hidden
    git -C "$task_root/upstream/opencode" switch --quiet -c "$upstream_branch" "$fixture_b"
    printf '%s\n' "$shape task" > "$task_root/upstream/opencode/task-$shape.txt"
    git -C "$task_root/upstream/opencode" add "task-$shape.txt"
    git -C "$task_root/upstream/opencode" commit --quiet -m "$shape-task"
    task_upstream="$(git -C "$task_root/upstream/opencode" rev-parse HEAD)"
    git -C "$task_root" add upstream/opencode
    git -C "$task_root" commit --quiet -m "select $shape task upstream"
    run_in_fixture "$task_root" bash scripts/agent-closeout-dev-local.sh --prepare-divergence >/dev/null
    test "$(git -C "$task_root/upstream/opencode" rev-parse MERGE_HEAD)" = "$authority_tip" \
      || fail "$shape preparation did not select frozen authority as MERGE_HEAD"

    if [ "$shape" = normal ]; then
      git -C "$task_root/upstream/opencode" commit --quiet -m 'exact prepared upstream merge'
      final="$(git -C "$task_root/upstream/opencode" rev-parse HEAD)"
    else
      git -C "$task_root/upstream/opencode" merge --abort
      case "$shape" in
        reversed)
          final="$(commit_upstream_shape "$task_root/upstream/opencode" "$task_upstream^{tree}" reversed "$authority_tip" "$task_upstream")"
          ;;
        wrong-first)
          extra="$(commit_upstream_shape "$task_root/upstream/opencode" "$task_upstream^{tree}" wrong-first-parent "$task_upstream")"
          final="$(commit_upstream_shape "$task_root/upstream/opencode" "$extra^{tree}" wrong-first-final "$extra" "$authority_tip")"
          ;;
        wrong-second)
          extra="$(commit_upstream_shape "$task_root/upstream/opencode" "$authority_tip^{tree}" wrong-second-parent "$authority_tip")"
          final="$(commit_upstream_shape "$task_root/upstream/opencode" "$task_upstream^{tree}" wrong-second-final "$task_upstream" "$extra")"
          ;;
        octopus)
          extra="$(commit_upstream_shape "$task_root/upstream/opencode" "$fixture_b^{tree}" octopus-extra "$fixture_b")"
          final="$(commit_upstream_shape "$task_root/upstream/opencode" "$task_upstream^{tree}" octopus-final "$task_upstream" "$authority_tip" "$extra")"
          ;;
        replacement)
          final="$(commit_upstream_shape "$task_root/upstream/opencode" "$task_upstream^{tree}" replacement-final "$task_upstream")"
          ;;
        hidden-post-merge)
          exact_merge="$(commit_upstream_shape "$task_root/upstream/opencode" "$task_upstream^{tree}" hidden-exact-merge "$task_upstream" "$authority_tip")"
          final="$(commit_upstream_shape "$task_root/upstream/opencode" "$exact_merge^{tree}" hidden-post-merge "$exact_merge")"
          ;;
      esac
      git -C "$task_root/upstream/opencode" reset --hard --quiet "$final"
    fi
    git -C "$task_root" add upstream/opencode
    git -C "$task_root" commit --quiet -m "select $shape final upstream"
    task_tip="$(git -C "$task_root" rev-parse HEAD)"
    root_before="$(git -C "$fixture_root" rev-parse dev_local)"
    provenance_base="$(git -C "$task_root" config --get "branch.ai/transition-$shape.oca-dev-local-base")"
    provenance_verified="$(git -C "$task_root" config --get "branch.ai/transition-$shape.oca-dev-local-verified")"
    if [ "$shape" = normal ]; then
      close_fixture_task "$task_root"
      test "$(git -C "$fixture_authority" rev-parse refs/heads/dev_local)" = "$final" \
        || fail 'exact prepared upstream merge did not advance upstream authority'
      test "$(git -C "$fixture_root" rev-parse dev_local)" = "$task_tip" \
        || fail 'exact prepared upstream merge did not advance parent authority'
      read -r -a parents <<< "$(git -C "$task_root/upstream/opencode" rev-list --parents -n 1 "$final")"
      if [ "${#parents[@]}" -ne 3 ] || [ "${parents[1]}" != "$task_upstream" ] || [ "${parents[2]}" != "$authority_tip" ]; then
        fail 'accepted prepared upstream merge lacks exact task-first/authority-second parents'
      fi
    else
      output=''
      if output="$(run_in_fixture "$task_root" bash scripts/agent-closeout-dev-local.sh --validation-evidence adversarial-transition 2>&1)"; then
        fail "$shape substituted upstream final unexpectedly closed out"
      fi
      case "$output" in *'exact two-parent divergence merge with the immediately preceding task gitlink first and frozen permanent upstream dev_local second'*) ;;
        *) fail "$shape substituted upstream final reported the wrong blocker: $output" ;;
      esac
      test "$(git -C "$fixture_authority" rev-parse refs/heads/dev_local)" = "$authority_tip" \
        || fail "$shape substituted upstream final advanced upstream authority"
      test "$(git -C "$fixture_root" rev-parse dev_local)" = "$root_before" \
        || fail "$shape substituted upstream final advanced parent authority"
      test "$(git -C "$task_root" rev-parse HEAD)" = "$task_tip" \
        || fail "$shape rejection moved task parent tip"
      test "$(git -C "$task_root/upstream/opencode" rev-parse HEAD)" = "$final" \
        || fail "$shape rejection moved task upstream tip"
      git -C "$fixture_root" worktree list --porcelain | grep -Fqx "worktree $task_root" \
        || fail "$shape rejection removed task registration"
      test "$(git -C "$task_root" config --get "branch.ai/transition-$shape.oca-dev-local-base")" = "$provenance_base" \
        || fail "$shape rejection changed base provenance"
      test "$(git -C "$task_root" config --get "branch.ai/transition-$shape.oca-dev-local-verified")" = "$provenance_verified" \
        || fail "$shape rejection changed verified provenance"
    fi
  done
  tests_run=$((tests_run + 7))
}

test_root_recovery_and_cleanup() {
  local recovery_task target old unrelated unrelated_path stale_path cleanup_task cleanup_root local_tip output
  new_fixture cleanup
  start_fixture_task recovery
  recovery_task="$task_root"
  git -C "$recovery_task/upstream/opencode" switch --quiet -c recovery-upstream
  printf 'recovery\n' > "$recovery_task/upstream/opencode/recovery.txt"
  git -C "$recovery_task/upstream/opencode" add recovery.txt
  git -C "$recovery_task/upstream/opencode" commit --quiet -m recovery
  target="$(git -C "$recovery_task/upstream/opencode" rev-parse HEAD)"
  git -C "$recovery_task" add upstream/opencode
  git -C "$recovery_task" commit --quiet -m 'select recovery upstream'
  close_fixture_task "$recovery_task"
  old="$fixture_b"
  git -C "$fixture_root/upstream/opencode" checkout --quiet --detach "$old"
  test "$(git -C "$fixture_root" status --short --ignore-submodules=none)" = ' M upstream/opencode' || fail 'root recovery fixture has unexpected dirt'
  close_fixture_task "$recovery_task"
  test "$(git -C "$fixture_root/upstream/opencode" rev-parse HEAD)" = "$target" || fail 'post-FF root alignment recovery failed'
  test -z "$(git -C "$fixture_root" status --short --ignore-submodules=none)" || fail 'root recovery did not restore cleanliness'

  start_fixture_task cleanup-uncontained
  cleanup_root="$task_root"
  commit_parent_change "$cleanup_root" not-contained
  expect_failure 'cleanup parent containment' 'Task tip is not contained by local dev_local' \
    run_in_fixture "$fixture_root" bash scripts/agent-cleanup-task-worktree.sh "$cleanup_root" ai/cleanup-uncontained
  test -d "$cleanup_root" || fail 'failed cleanup removed uncontained task'

  start_fixture_task cleanup-local-branch
  cleanup_root="$task_root"
  git -C "$cleanup_root/upstream/opencode" switch --quiet -c local-only-branch
  printf 'local-only\n' > "$cleanup_root/upstream/opencode/local-only.txt"
  git -C "$cleanup_root/upstream/opencode" add local-only.txt
  git -C "$cleanup_root/upstream/opencode" commit --quiet -m local-only
  local_tip="$(git -C "$cleanup_root/upstream/opencode" rev-parse HEAD)"
  git -C "$cleanup_root/upstream/opencode" checkout --quiet --detach "$target"
  git -C "$fixture_authority" -c protocol.file.allow=always fetch --quiet "$cleanup_root/upstream/opencode" "$local_tip"
  close_fixture_task "$cleanup_root"
  expect_failure 'cleanup upstream branch containment' "does not contain required commit $local_tip" \
    run_in_fixture "$fixture_root" bash scripts/agent-cleanup-task-worktree.sh "$cleanup_root" ai/cleanup-local-branch
  test -d "$cleanup_root" || fail 'failed cleanup removed local-only branch task'

  start_fixture_task cleanup-success
  cleanup_task="$task_root"
  commit_parent_change "$cleanup_task" cleanup-success
  close_fixture_task "$cleanup_task"
  unrelated='unrelated-active'
  start_fixture_task "$unrelated"
  unrelated_path="$task_root"
  stale_path="$fixture_worktrees/OpenCodeAvalonia-unrelated-stale"
  git -C "$fixture_root" worktree add --quiet -b ai/unrelated-stale "$stale_path" dev_local
  rm -rf --one-file-system -- "$stale_path"
  git -C "$fixture_root" worktree list --porcelain | grep -Fqx "worktree $stale_path" || fail 'stale registration fixture was not retained before cleanup'
  run_in_fixture "$fixture_root" bash scripts/agent-cleanup-task-worktree.sh "$cleanup_task" ai/cleanup-success >/dev/null
  test ! -e "$cleanup_task" || fail 'successful cleanup retained target task'
  test -d "$unrelated_path" || fail 'cleanup removed unrelated task worktree'
  git -C "$fixture_root" worktree list --porcelain | grep -Fqx "worktree $unrelated_path" || fail 'cleanup removed unrelated registration'
  git -C "$fixture_root" worktree list --porcelain | grep -Fqx "worktree $stale_path" || fail 'cleanup pruned unrelated stale registration'
  test -d "$fixture_authority" || fail 'cleanup removed permanent authority'

  tests_run=$((tests_run + 4))
}

start_cleanup_preservation_case() {
  local name="$1"
  new_fixture "cleanup-gate-$name"
  cleanup_unrelated_slug="cleanup-$name-unrelated"
  start_fixture_task "$cleanup_unrelated_slug"
  cleanup_unrelated_root="$task_root"
  cleanup_slug="cleanup-$name-target"
  start_fixture_task "$cleanup_slug"
  cleanup_target_root="$task_root"
  mkdir -p -- "$cleanup_target_root/artifacts"
  printf 'retain %s\n' "$name" > "$cleanup_target_root/artifacts/retained-sentinel"
}

capture_cleanup_preservation_state() {
  cleanup_task_tip="$(git -C "$cleanup_target_root" rev-parse HEAD)"
  cleanup_branch_tip="$(git -C "$fixture_root" rev-parse "refs/heads/ai/$cleanup_slug")"
  cleanup_root_tip="$(git -C "$fixture_root" rev-parse dev_local)"
  cleanup_submodule_head="$(git -C "$cleanup_target_root/upstream/opencode" rev-parse HEAD)"
  cleanup_provenance_base="$(git -C "$cleanup_target_root" config --get "branch.ai/$cleanup_slug.oca-dev-local-base" 2>/dev/null || true)"
  cleanup_provenance_verified="$(git -C "$cleanup_target_root" config --get "branch.ai/$cleanup_slug.oca-dev-local-verified" 2>/dev/null || true)"
  cleanup_provenance_pending_task="$(git -C "$cleanup_target_root" config --get "branch.ai/$cleanup_slug.oca-dev-local-pending-task" 2>/dev/null || true)"
  cleanup_provenance_pending_dev="$(git -C "$cleanup_target_root" config --get "branch.ai/$cleanup_slug.oca-dev-local-pending-dev" 2>/dev/null || true)"
}

assert_cleanup_preservation_state() {
  local label="$1" authority_path="${2:-$fixture_authority}" expected_authority_tip="${3:-}"
  test -d "$cleanup_target_root" || fail "$label removed task path"
  test -f "$cleanup_target_root/artifacts/retained-sentinel" || fail "$label removed retained artifacts"
  git -C "$fixture_root" worktree list --porcelain | grep -Fqx "worktree $cleanup_target_root" \
    || fail "$label removed task registration"
  git -C "$fixture_root" show-ref --verify --quiet "refs/heads/ai/$cleanup_slug" \
    || fail "$label removed task branch"
  test "$(git -C "$fixture_root" rev-parse "refs/heads/ai/$cleanup_slug")" = "$cleanup_branch_tip" \
    || fail "$label moved task branch"
  test "$(git -C "$cleanup_target_root" rev-parse HEAD)" = "$cleanup_task_tip" \
    || fail "$label moved task HEAD"
  test "$(git -C "$cleanup_target_root/upstream/opencode" rev-parse HEAD)" = "$cleanup_submodule_head" \
    || fail "$label moved initialized upstream HEAD"
  test "$(git -C "$fixture_root" rev-parse dev_local)" = "$cleanup_root_tip" \
    || fail "$label moved parent authority"
  test "$(git -C "$cleanup_target_root" config --get "branch.ai/$cleanup_slug.oca-dev-local-base" 2>/dev/null || true)" = "$cleanup_provenance_base" \
    || fail "$label changed base provenance"
  test "$(git -C "$cleanup_target_root" config --get "branch.ai/$cleanup_slug.oca-dev-local-verified" 2>/dev/null || true)" = "$cleanup_provenance_verified" \
    || fail "$label changed verified provenance"
  test "$(git -C "$cleanup_target_root" config --get "branch.ai/$cleanup_slug.oca-dev-local-pending-task" 2>/dev/null || true)" = "$cleanup_provenance_pending_task" \
    || fail "$label changed pending-task provenance"
  test "$(git -C "$cleanup_target_root" config --get "branch.ai/$cleanup_slug.oca-dev-local-pending-dev" 2>/dev/null || true)" = "$cleanup_provenance_pending_dev" \
    || fail "$label changed pending-dev provenance"
  test -d "$cleanup_unrelated_root" || fail "$label removed unrelated worktree path"
  git -C "$fixture_root" worktree list --porcelain | grep -Fqx "worktree $cleanup_unrelated_root" \
    || fail "$label removed unrelated registration"
  test -d "$authority_path" || fail "$label removed retained permanent authority"
  if [ -n "$expected_authority_tip" ]; then
    test "$(git -C "$authority_path" rev-parse refs/heads/dev_local)" = "$expected_authority_tip" \
      || fail "$label moved retained permanent authority"
  fi
}

test_cleanup_negative_gate_preservation() {
  local authority_tip backup malformed_remote orphan branch output

  start_cleanup_preservation_case root-readiness
  git -C "$cleanup_target_root/upstream/opencode" switch --quiet -c cleanup-root-upstream
  printf 'root readiness\n' > "$cleanup_target_root/upstream/opencode/root-readiness.txt"
  git -C "$cleanup_target_root/upstream/opencode" add root-readiness.txt
  git -C "$cleanup_target_root/upstream/opencode" commit --quiet -m root-readiness
  git -C "$cleanup_target_root" add upstream/opencode
  git -C "$cleanup_target_root" commit --quiet -m 'select root-readiness upstream'
  close_fixture_task "$cleanup_target_root"
  git -C "$fixture_root/upstream/opencode" checkout --quiet --detach "$fixture_b"
  authority_tip="$(git -C "$fixture_authority" rev-parse refs/heads/dev_local)"
  capture_cleanup_preservation_state
  expect_failure 'cleanup root readiness' 'Worktree is not clean' \
    run_in_fixture "$fixture_root" bash scripts/agent-cleanup-task-worktree.sh "$cleanup_target_root" "ai/$cleanup_slug"
  assert_cleanup_preservation_state 'cleanup root readiness' "$fixture_authority" "$authority_tip"

  start_cleanup_preservation_case missing-authority
  commit_parent_change "$cleanup_target_root" cleanup-missing-authority
  close_fixture_task "$cleanup_target_root"
  authority_tip="$(git -C "$fixture_authority" rev-parse refs/heads/dev_local)"
  backup="$fixture_authority.missing-retained"
  mv -- "$fixture_authority" "$backup"
  capture_cleanup_preservation_state
  expect_failure 'cleanup missing authority' 'Canonical local upstream authority is missing' \
    run_in_fixture "$fixture_root" bash scripts/agent-cleanup-task-worktree.sh "$cleanup_target_root" "ai/$cleanup_slug"
  assert_cleanup_preservation_state 'cleanup missing authority' "$backup" "$authority_tip"

  start_cleanup_preservation_case malformed-authority
  commit_parent_change "$cleanup_target_root" cleanup-malformed-authority
  close_fixture_task "$cleanup_target_root"
  authority_tip="$(git -C "$fixture_authority" rev-parse refs/heads/dev_local)"
  git -C "$fixture_authority" remote add unexpected https://example.invalid/never-used.git
  capture_cleanup_preservation_state
  expect_failure 'cleanup malformed authority' 'must not configure any remote' \
    run_in_fixture "$fixture_root" bash scripts/agent-cleanup-task-worktree.sh "$cleanup_target_root" "ai/$cleanup_slug"
  assert_cleanup_preservation_state 'cleanup malformed authority' "$fixture_authority" "$authority_tip"
  test "$(git -C "$fixture_authority" remote)" = unexpected || fail 'cleanup repaired malformed authority implicitly'

  start_cleanup_preservation_case final-uncontained
  git -C "$cleanup_target_root/upstream/opencode" switch --quiet -c cleanup-final-uncontained
  printf 'final uncontained\n' > "$cleanup_target_root/upstream/opencode/final-uncontained.txt"
  git -C "$cleanup_target_root/upstream/opencode" add final-uncontained.txt
  git -C "$cleanup_target_root/upstream/opencode" commit --quiet -m final-uncontained
  orphan="$(git -C "$cleanup_target_root/upstream/opencode" rev-parse HEAD)"
  git -C "$cleanup_target_root" add upstream/opencode
  git -C "$cleanup_target_root" commit --quiet -m 'select final uncontained'
  git -C "$fixture_root" merge --quiet --ff-only "ai/$cleanup_slug"
  git -C "$fixture_root" update-index --cacheinfo "160000,$fixture_b,upstream/opencode"
  git -C "$fixture_root" commit --quiet -m 'restore contained root gitlink'
  git -C "$fixture_root/upstream/opencode" checkout --quiet --detach "$fixture_b"
  git -C "$fixture_authority" -c protocol.file.allow=always fetch --quiet \
    "$cleanup_target_root/upstream/opencode" "$orphan"
  authority_tip="$(git -C "$fixture_authority" rev-parse refs/heads/dev_local)"
  capture_cleanup_preservation_state
  expect_failure 'cleanup final uncontained gitlink' "does not contain required commit $orphan" \
    run_in_fixture "$fixture_root" bash scripts/agent-cleanup-task-worktree.sh "$cleanup_target_root" "ai/$cleanup_slug"
  assert_cleanup_preservation_state 'cleanup final uncontained gitlink' "$fixture_authority" "$authority_tip"

  start_cleanup_preservation_case outgoing-uncontained
  git -C "$cleanup_target_root/upstream/opencode" switch --quiet -c cleanup-outgoing-uncontained
  printf 'outgoing uncontained\n' > "$cleanup_target_root/upstream/opencode/outgoing-uncontained.txt"
  git -C "$cleanup_target_root/upstream/opencode" add outgoing-uncontained.txt
  git -C "$cleanup_target_root/upstream/opencode" commit --quiet -m outgoing-uncontained
  orphan="$(git -C "$cleanup_target_root/upstream/opencode" rev-parse HEAD)"
  git -C "$cleanup_target_root" add upstream/opencode
  git -C "$cleanup_target_root" commit --quiet -m 'select outgoing uncontained'
  git -C "$cleanup_target_root/upstream/opencode" checkout --quiet --detach "$fixture_b"
  git -C "$cleanup_target_root" add upstream/opencode
  git -C "$cleanup_target_root" commit --quiet -m 'restore contained final gitlink'
  git -C "$fixture_root" merge --quiet --ff-only "ai/$cleanup_slug"
  git -C "$fixture_root/upstream/opencode" checkout --quiet --detach "$fixture_b"
  git -C "$fixture_authority" -c protocol.file.allow=always fetch --quiet \
    "$cleanup_target_root/upstream/opencode" "$orphan"
  authority_tip="$(git -C "$fixture_authority" rev-parse refs/heads/dev_local)"
  capture_cleanup_preservation_state
  expect_failure 'cleanup outgoing uncontained gitlink' "does not contain required commit $orphan" \
    run_in_fixture "$fixture_root" bash scripts/agent-cleanup-task-worktree.sh "$cleanup_target_root" "ai/$cleanup_slug"
  assert_cleanup_preservation_state 'cleanup outgoing uncontained gitlink' "$fixture_authority" "$authority_tip"

  start_cleanup_preservation_case head-uncontained
  commit_parent_change "$cleanup_target_root" cleanup-head-contained-parent
  close_fixture_task "$cleanup_target_root"
  git -C "$cleanup_target_root/upstream/opencode" switch --quiet -c cleanup-head-uncontained
  printf 'head uncontained\n' > "$cleanup_target_root/upstream/opencode/head-uncontained.txt"
  git -C "$cleanup_target_root/upstream/opencode" add head-uncontained.txt
  git -C "$cleanup_target_root/upstream/opencode" commit --quiet -m head-uncontained
  orphan="$(git -C "$cleanup_target_root/upstream/opencode" rev-parse HEAD)"
  git -C "$cleanup_target_root/upstream/opencode" checkout --quiet --detach "$orphan"
  git -C "$cleanup_target_root/upstream/opencode" branch -D cleanup-head-uncontained >/dev/null
  git -C "$fixture_authority" -c protocol.file.allow=always fetch --quiet \
    "$cleanup_target_root/upstream/opencode" "$orphan"
  authority_tip="$(git -C "$fixture_authority" rev-parse refs/heads/dev_local)"
  capture_cleanup_preservation_state
  expect_failure 'cleanup initialized HEAD uncontained' "does not contain required commit $orphan" \
    run_in_fixture "$fixture_root" bash scripts/agent-cleanup-task-worktree.sh "$cleanup_target_root" "ai/$cleanup_slug"
  assert_cleanup_preservation_state 'cleanup initialized HEAD uncontained' "$fixture_authority" "$authority_tip"

  start_cleanup_preservation_case malformed-local-remote
  commit_parent_change "$cleanup_target_root" cleanup-malformed-local-remote
  close_fixture_task "$cleanup_target_root"
  malformed_remote="$fixture_worktrees/not-the-authority.git"
  git -C "$cleanup_target_root/upstream/opencode" remote set-url local "$malformed_remote"
  authority_tip="$(git -C "$fixture_authority" rev-parse refs/heads/dev_local)"
  capture_cleanup_preservation_state
  expect_failure 'cleanup malformed task local remote' 'does not name the canonical filesystem authority' \
    run_in_fixture "$fixture_root" bash scripts/agent-cleanup-task-worktree.sh "$cleanup_target_root" "ai/$cleanup_slug"
  assert_cleanup_preservation_state 'cleanup malformed task local remote' "$fixture_authority" "$authority_tip"
  test "$(git -C "$cleanup_target_root/upstream/opencode" remote get-url local)" = "$malformed_remote" \
    || fail 'cleanup repaired malformed task local remote implicitly'

  tests_run=$((tests_run + 7))
}

test_cleanup_preflight_parity_and_admission() {
  local before after standalone_output automatic_output standalone_summary automatic_summary
  local authority_before parent_before upstream_tip branch

  new_fixture cleanup-preflight-parity
  start_fixture_task cleanup-preflight-parity
  branch=ai/cleanup-preflight-parity
  advance_task_upstream "$task_root" preflight-upstream preflight-upstream-change
  mkdir -p -- "$task_root/artifacts/cache" "$task_root/parent-unknown" \
    "$task_root/upstream/opencode/upstream-unknown"
  printf 'known\n' > "$task_root/artifacts/cache/known.bin"
  printf 'parent unknown\n' > "$task_root/parent-unknown/item.txt"
  printf 'upstream unknown\n' > "$task_root/upstream/opencode/upstream-unknown/item.txt"
  before="$(capture_closeout_immutable_state "$task_root" "$branch")"
  standalone_output=''
  if standalone_output="$(run_in_fixture "$task_root" \
      bash scripts/agent-closeout-dev-local.sh --cleanup-preflight 2>&1)"; then
    fail 'standalone cleanup preflight admitted parent/upstream unknowns'
  fi
  after="$(capture_closeout_immutable_state "$task_root" "$branch")"
  test "$after" = "$before" || fail 'standalone cleanup preflight mutated closeout state'
  automatic_output=''
  if automatic_output="$(run_in_fixture "$task_root" \
      bash scripts/agent-closeout-dev-local.sh --validation-evidence cleanup-preflight-parity 2>&1)"; then
    fail 'automatic cleanup preflight admitted parent/upstream unknowns'
  fi
  after="$(capture_closeout_immutable_state "$task_root" "$branch")"
  test "$after" = "$before" || fail 'automatic cleanup preflight mutated closeout state'
  standalone_summary="$(normalized_cleanup_summary "$standalone_output")"
  automatic_summary="$(normalized_cleanup_summary "$automatic_output")"
  test -n "$standalone_summary" || fail 'standalone cleanup preflight emitted no bounded unknown summary'
  test "$automatic_summary" = "$standalone_summary" \
    || fail 'standalone and automatic cleanup preflight summaries differ'
  case "$standalone_summary" in
    *'scope=parent status=?? parent=parent-unknown'*'scope=upstream status=?? parent=upstream-unknown'*) ;;
    *) fail "cleanup preflight summary lost scope/status/relative grouping: $standalone_summary" ;;
  esac
  test -f "$task_root/artifacts/cache/known.bin" || fail 'preflight deleted a classifier-admissible known owner'
  test -f "$task_root/parent-unknown/item.txt" || fail 'preflight deleted a parent unknown'
  test -f "$task_root/upstream/opencode/upstream-unknown/item.txt" || fail 'preflight deleted an upstream unknown'

  new_fixture cleanup-preflight-known-only
  # Make one recognized nested bin owner intentionally unignored in this fixture.
  printf 'artifacts/\nTestResults/\n.vs/\n.idea/\ncoverage/\n**/obj/\nupstream/opencode/node_modules/\nupstream/opencode/.bun/\nupstream/opencode/.turbo/\nupstream/opencode/.cache/\nupstream/opencode/dist/\n' > "$fixture_root/.gitignore"
  git -C "$fixture_root" add .gitignore
  git -C "$fixture_root" commit --quiet -m 'fixture: leave bin unignored'
  start_fixture_task cleanup-preflight-known-only
  branch=ai/cleanup-preflight-known-only
  commit_parent_change "$task_root" cleanup-preflight-known-only-change
  mkdir -p -- "$task_root/src/Generated/bin"
  printf 'generated\n' > "$task_root/src/Generated/bin/unignored.dll"
  test "$(git -C "$task_root" status --short --untracked-files=all -- src/Generated/bin/unignored.dll)" = '?? src/Generated/bin/unignored.dll' \
    || fail 'known-only fixture did not produce an unignored recognized owner'
  run_in_fixture "$task_root" bash scripts/agent-closeout-dev-local.sh --cleanup-preflight >/dev/null
  parent_before="$(git -C "$fixture_root" rev-parse dev_local)"
  run_in_fixture "$task_root" bash scripts/agent-closeout-dev-local.sh \
    --validation-evidence cleanup-preflight-known-only >/dev/null
  test "$(git -C "$fixture_root" rev-parse dev_local)" = "$(git -C "$task_root" rev-parse HEAD)" \
    || fail 'known-only automatic closeout did not advance parent authority'
  test "$(git -C "$fixture_root" rev-parse dev_local)" != "$parent_before" \
    || fail 'known-only automatic closeout made no parent progress'
  test -f "$task_root/src/Generated/bin/unignored.dll" \
    || fail 'non-deleting closeout preflight removed the admitted known owner'

  new_fixture cleanup-preflight-contained-recovery
  start_fixture_task cleanup-preflight-contained-recovery
  branch=ai/cleanup-preflight-contained-recovery
  advance_task_upstream "$task_root" contained-upstream contained-upstream-change
  upstream_tip="$(git -C "$task_root/upstream/opencode" rev-parse HEAD)"
  git -C "$task_root/upstream/opencode" push --quiet local "$upstream_tip:refs/heads/dev_local"
  git -C "$fixture_root" merge --quiet --ff-only "$(git -C "$task_root" rev-parse HEAD)"
  test "$(git -C "$fixture_root/upstream/opencode" rev-parse HEAD)" != "$upstream_tip" \
    || fail 'contained-recovery fixture unexpectedly aligned root upstream'
  mkdir -p -- "$task_root/contained-unknown"
  printf 'retain\n' > "$task_root/contained-unknown/item.txt"
  before="$(capture_closeout_immutable_state "$task_root" "$branch")"
  expect_failure 'contained root-recovery unknown preflight' 'cleanup-readiness' \
    run_in_fixture "$task_root" bash scripts/agent-closeout-dev-local.sh \
      --validation-evidence contained-recovery-unknown
  after="$(capture_closeout_immutable_state "$task_root" "$branch")"
  test "$after" = "$before" || fail 'contained/root-recovery unknown mutated state before blocking'

  new_fixture cleanup-preflight-prepare-divergence
  start_fixture_task cleanup-preflight-prepare-divergence
  branch=ai/cleanup-preflight-prepare-divergence
  commit_parent_change "$task_root" prepare-divergence-task
  commit_parent_change "$fixture_root" prepare-divergence-dev
  mkdir -p -- "$task_root/prepare-unknown"
  printf 'retain\n' > "$task_root/prepare-unknown/item.txt"
  authority_before="$(git -C "$fixture_authority" rev-parse refs/heads/dev_local)"
  parent_before="$(git -C "$fixture_root" rev-parse dev_local)"
  automatic_output="$(run_in_fixture "$task_root" \
    bash scripts/agent-closeout-dev-local.sh --prepare-divergence 2>&1)" \
    || fail 'prepare-divergence fixture did not prepare the intended merge'
  case "$automatic_output" in *'[agent-workflow:blocked] cleanup-readiness'*|*'phase=cleanup-preflight'*)
    fail 'prepare-divergence invoked the excluded automatic cleanup gate' ;;
  esac
  test "$(git -C "$fixture_authority" rev-parse refs/heads/dev_local)" = "$authority_before" \
    || fail 'prepare-divergence advanced permanent upstream authority'
  test "$(git -C "$fixture_root" rev-parse dev_local)" = "$parent_before" \
    || fail 'prepare-divergence advanced parent authority'
  test -f "$task_root/prepare-unknown/item.txt" || fail 'prepare-divergence deleted unknown content'
  test "$(git -C "$task_root" rev-parse MERGE_HEAD)" = "$parent_before" \
    || fail 'prepare-divergence did not retain the intended second parent'
  tests_run=$((tests_run + 4))
}

install_readiness_producer_failure_wrappers() {
  local bin="$1" real_find
  real_find="$(command -v find)"
  mkdir -p -- "$bin"
  cat > "$bin/git" <<'EOF'
#!/usr/bin/env bash
set -euo pipefail
repo=''
command_name=''
skip_next=no
for argument in "$@"; do
  if [ "$skip_next" = yes ]; then
    [ -n "$repo" ] || repo="$argument"
    skip_next=no
    continue
  fi
  case "$argument" in
    -C) skip_next=yes ;;
    -c|--git-dir|--work-tree) skip_next=yes ;;
    -*) ;;
    *) command_name="$argument"; break ;;
  esac
done
if [ "$command_name" = fetch ] && [ "${OCA_PRODUCER_FAILURE_MODE:-}" != root-recovery-status ]; then
  printf 'fetch\n' >> "${OCA_PRODUCER_FETCH_LOG:?}"
  exit 90
fi
case "${OCA_PRODUCER_FAILURE_MODE:-}" in
  parent-inventory|upstream-inventory)
    if [ "$command_name" = status ] && [ "$repo" = "${OCA_PRODUCER_FAILURE_REPO:?}" ] \
      && [[ " $* " == *' --porcelain=v1 '* ]] && [[ " $* " == *' -z '* ]]; then
      if [ "$OCA_PRODUCER_FAILURE_MODE" = parent-inventory ]; then
        printf '!! .ui-snapshots/run-local/frame.png\0'
      else
        printf '!! .husky/_/.gitignore\0'
      fi
      exit 81
    fi
    ;;
  tracked-status)
    if [ "$command_name" = status ] && [ "$repo" = "${OCA_PRODUCER_FAILURE_REPO:?}" ] \
      && [[ " $* " == *' --untracked-files=no '* ]]; then
      printf ' M partial-tracked.txt\n'
      exit 82
    fi
    ;;
  conflict)
    if [ "$command_name" = diff ] && [ "$repo" = "${OCA_PRODUCER_FAILURE_REPO:?}" ] \
      && [[ " $* " == *' --diff-filter=U '* ]]; then
      printf 'partial-conflict.txt\n'
      exit 83
    fi
    ;;
  root-full-status)
    if [ "$command_name" = status ] && [ "$repo" = "${OCA_PRODUCER_FAILURE_REPO:?}" ] \
      && [[ " $* " == *' --ignore-submodules=none '* ]]; then
      printf ' M partial-root-status.txt\n'
      exit 89
    fi
    ;;
  root-full-conflict)
    if [ "$command_name" = diff ] && [ "$repo" = "${OCA_PRODUCER_FAILURE_REPO:?}" ] \
      && [[ " $* " == *' --diff-filter=U '* ]]; then
      printf 'partial-root-conflict.txt\n'
      exit 80
    fi
    ;;
  root-recovery-status)
    if [ "$command_name" = status ] && [ "$repo" = "${OCA_PRODUCER_FAILURE_REPO:?}" ] \
      && [[ " $* " == *' --porcelain=v1 '* ]] && [[ " $* " == *' -z '* ]]; then
      printf ' M upstream/opencode\0'
      exit 79
    fi
    ;;
  live-ls-files)
    if [ "$command_name" = ls-files ] && [ "$repo" = "${OCA_PRODUCER_FAILURE_REPO:?}" ] \
      && [[ " $* " == *' artifacts/live-smoke'* ]]; then
      printf 'artifacts/live-smoke/partial.txt\n'
      exit 84
    fi
    ;;
  known-ls-files)
    if [ "$command_name" = ls-files ] && [ "$repo" = "${OCA_PRODUCER_FAILURE_REPO:?}" ] \
      && [[ " $* " != *' artifacts/live-smoke'* ]]; then
      printf 'partial-known.txt\n'
      exit 85
    fi
    ;;
esac
exec "$OCA_REAL_GIT" "$@"
EOF
  cat > "$bin/find" <<EOF
#!/usr/bin/env bash
set -euo pipefail
case "\${OCA_PRODUCER_FAILURE_MODE:-}" in
  live-symlink-find)
    if [[ " \$* " == *'/artifacts/live-smoke '* ]] && [[ " \$* " == *' -type l '* ]]; then
      printf 'partial-live-link\n'
      exit 86
    fi
    ;;
  live-nested-find)
    if [[ " \$* " == *'/artifacts/live-smoke '* ]] && [[ " \$* " == *' -name .git '* ]]; then
      printf 'partial-live-git\n'
      exit 87
    fi
    ;;
  known-nested-find)
    if [[ " \$* " == *'/coverage '* ]] && [[ " \$* " == *' -name .git '* ]]; then
      printf 'partial-known-git\n'
      exit 88
    fi
    ;;
  partial-allocation-find-empty)
    if [ "\${1:-}" = -P ] && [ "\${2:-}" = "\${OCA_PARTIAL_ALLOCATION_TARGET:?}" ]; then
      exit 89
    fi
    ;;
  partial-allocation-find-output)
    if [ "\${1:-}" = -P ] && [ "\${2:-}" = "\${OCA_PARTIAL_ALLOCATION_TARGET:?}" ]; then
      printf '%s/.git\n' "\$OCA_PARTIAL_ALLOCATION_TARGET/nested"
      exit 90
    fi
    ;;
esac
exec "$real_find" "\$@"
EOF
  chmod +x "$bin/git" "$bin/find"
}

run_injected_preflight_failure() {
  local mode="$1" failure_repo="$2" expected="$3" branch="ai/$cleanup_slug"
  local before after output
  : > "$producer_fetch_log"
  before="$(capture_closeout_immutable_state "$cleanup_target_root" "$branch")"
  output=''
  if output="$(cd "$cleanup_target_root" && env \
      PATH="$producer_wrapper:$PATH" OCA_REAL_GIT="$(command -v git)" \
      OCA_PRODUCER_FAILURE_MODE="$mode" OCA_PRODUCER_FAILURE_REPO="$failure_repo" \
      OCA_PRODUCER_FETCH_LOG="$producer_fetch_log" \
      bash scripts/agent-closeout-dev-local.sh --cleanup-preflight 2>&1)"; then
    fail "$mode producer failure unexpectedly succeeded"
  fi
  case "$output" in *"$expected"*) ;; *) fail "$mode reported the wrong producer blocker: $output" ;; esac
  after="$(capture_closeout_immutable_state "$cleanup_target_root" "$branch")"
  test "$after" = "$before" || fail "$mode producer failure mutated retained state"
  test ! -s "$producer_fetch_log" || fail "$mode producer failure reached the first fetch"
}

test_cleanup_readiness_producer_failures() {
  producer_wrapper="$test_root/readiness-producer-wrappers"
  producer_fetch_log="$test_root/readiness-producer.fetches"
  install_readiness_producer_failure_wrappers "$producer_wrapper"

  start_cleanup_preservation_case producer-failures
  task_root="$cleanup_target_root"
  create_generated_cleanup_outputs
  run_injected_preflight_failure parent-inventory "$cleanup_target_root" \
    'Cleanup inventory producer failed for parent with status 81'
  run_injected_preflight_failure upstream-inventory "$cleanup_target_root/upstream/opencode" \
    'Cleanup inventory producer failed for upstream with status 81'
  run_injected_preflight_failure tracked-status "$cleanup_target_root" \
    'Unable to inspect tracked worktree status'
  run_injected_preflight_failure conflict "$cleanup_target_root" \
    'Unable to inspect unresolved conflicts'
  run_injected_preflight_failure root-full-status "$fixture_root" \
    'Unable to inspect protected-root worktree status'
  run_injected_preflight_failure root-full-conflict "$fixture_root" \
    'Unable to inspect unresolved conflicts'

  new_fixture recovery-status-producer-failure
  start_fixture_task recovery-status-producer-failure
  cleanup_slug=recovery-status-producer-failure
  cleanup_target_root="$task_root"
  advance_task_upstream "$cleanup_target_root" recovery-status-upstream recovery-status-change
  recovery_upstream_tip="$(git -C "$cleanup_target_root/upstream/opencode" rev-parse HEAD)"
  git -C "$cleanup_target_root/upstream/opencode" push --quiet local \
    "$recovery_upstream_tip:refs/heads/dev_local"
  git -C "$fixture_root" merge --quiet --ff-only "$(git -C "$cleanup_target_root" rev-parse HEAD)"
  git -C "$cleanup_target_root/upstream/opencode" fetch --quiet --no-tags local \
    refs/heads/dev_local:refs/remotes/local/dev_local
  test "$(git -C "$fixture_root" status --short --ignore-submodules=none)" = ' M upstream/opencode' \
    || fail 'recovery-status producer fixture did not begin with the exact isolated root mismatch'
  recovery_before="$(capture_closeout_immutable_state "$cleanup_target_root" ai/$cleanup_slug)"
  recovery_output=''
  if recovery_output="$(cd "$cleanup_target_root" && env \
      PATH="$producer_wrapper:$PATH" OCA_REAL_GIT="$(command -v git)" \
      OCA_PRODUCER_FAILURE_MODE=root-recovery-status OCA_PRODUCER_FAILURE_REPO="$fixture_root" \
      OCA_PRODUCER_FETCH_LOG="$producer_fetch_log" \
      bash scripts/agent-closeout-dev-local.sh --validation-evidence recovery-status-producer-failure 2>&1)"; then
    fail 'recovery status partial-output producer failure unexpectedly succeeded'
  fi
  case "$recovery_output" in
    *'Unable to inspect complete protected-root status during post-fast-forward alignment recovery'*) ;;
    *) fail "recovery status partial-output failure reported the wrong blocker: $recovery_output" ;;
  esac
  recovery_after="$(capture_closeout_immutable_state "$cleanup_target_root" ai/$cleanup_slug)"
  test "$recovery_after" = "$recovery_before" \
    || fail 'recovery status partial-output failure changed refs, files, registration, alignment, or provenance'
  test "$(git -C "$fixture_root" status --short --ignore-submodules=none)" = ' M upstream/opencode' \
    || fail 'recovery status partial-output failure aligned or otherwise changed the protected root'

  mkdir -p -- "$cleanup_target_root/artifacts/live-smoke"
  printf 'retain live smoke\n' > "$cleanup_target_root/artifacts/live-smoke/evidence.txt"
  run_injected_preflight_failure live-ls-files "$cleanup_target_root" \
    'Unable to inspect tracked files under artifacts/live-smoke'
  run_injected_preflight_failure live-symlink-find "$cleanup_target_root" \
    'Unable to inspect symbolic links below artifacts/live-smoke'
  run_injected_preflight_failure live-nested-find "$cleanup_target_root" \
    'Unable to inspect nested Git metadata below artifacts/live-smoke'
  test -f "$cleanup_target_root/artifacts/live-smoke/evidence.txt" \
    || fail 'Live Smoke producer failure deleted retained evidence'
  rm -rf -- "$cleanup_target_root/artifacts/live-smoke"

  mkdir -p -- "$cleanup_target_root/coverage"
  printf 'retain known owner\n' > "$cleanup_target_root/coverage/generated.info"
  run_injected_preflight_failure known-ls-files "$cleanup_target_root" \
    'Unable to inspect tracked files for cleanup of'
  run_injected_preflight_failure known-nested-find "$cleanup_target_root" \
    'Unable to inspect nested Git metadata for cleanup of coverage'
  test -f "$cleanup_target_root/coverage/generated.info" \
    || fail 'known-owner producer failure deleted retained output'
  tests_run=$((tests_run + 12))
}

test_partial_allocation_nested_git_producer_failures() {
  local mode slug branch target base before_registration after_registration before_config after_config
  local before_root before_authority output

  for mode in partial-allocation-find-empty partial-allocation-find-output; do
    new_fixture "$mode"
    base="$(git -C "$fixture_root" rev-parse dev_local)"
    slug="$mode"
    branch="ai/$slug"
    target="$fixture_worktrees/OpenCodeAvalonia-$slug"
    git -C "$fixture_root" branch "$branch" "$base"
    mkdir -p -- "$target/nested/.git"
    printf 'retain partial allocation\n' > "$target/owned-sentinel"
    printf 'retain nested identity\n' > "$target/nested/.git/identity-evidence"
    before_registration="$(git -C "$fixture_root" worktree list --porcelain | git hash-object --stdin)"
    before_config="$(git -C "$fixture_root" config --local --list | git hash-object --stdin)"
    before_root="$(git -C "$fixture_root" rev-parse dev_local)"
    before_authority="$(git -C "$fixture_authority" rev-parse refs/heads/dev_local)"
    output=''
    # The child Bash process, not this harness frame, expands its positional parameters.
    # shellcheck disable=SC2016
    if output="$(env PATH="$producer_wrapper:$PATH" OCA_REAL_GIT="$(command -v git)" \
        OCA_PRODUCER_FAILURE_MODE="$mode" OCA_PARTIAL_ALLOCATION_TARGET="$target" \
        bash -c 'source "$1"; oca_rollback_partial_task_allocation "$2" "$3" "$4" "$5"' _ \
          "$repo_root/scripts/agent-workflow-local.sh" "$fixture_root" "$target" "$branch" "$base" 2>&1)"; then
      fail "$mode unexpectedly admitted recursive deletion"
    fi
    case "$output" in
      *'Unable to inspect nested Git metadata in failed allocation target'*) ;;
      *) fail "$mode reported the wrong nested-Git producer blocker: $output" ;;
    esac
    test -f "$target/owned-sentinel" || fail "$mode deleted the partial allocation sentinel"
    test -f "$target/nested/.git/identity-evidence" || fail "$mode deleted nested Git identity evidence"
    test "$(git -C "$fixture_root" rev-parse "refs/heads/$branch")" = "$base" \
      || fail "$mode changed the partial-allocation branch"
    after_registration="$(git -C "$fixture_root" worktree list --porcelain | git hash-object --stdin)"
    test "$after_registration" = "$before_registration" || fail "$mode changed worktree registration"
    after_config="$(git -C "$fixture_root" config --local --list | git hash-object --stdin)"
    test "$after_config" = "$before_config" || fail "$mode changed provenance or repository configuration"
    test "$(git -C "$fixture_root" rev-parse dev_local)" = "$before_root" \
      || fail "$mode changed protected-root authority"
    test "$(git -C "$fixture_authority" rev-parse refs/heads/dev_local)" = "$before_authority" \
      || fail "$mode changed permanent upstream authority"
  done
  tests_run=$((tests_run + 2))
}

assert_standalone_preflight_blocked_without_mutation() {
  local label="$1" expected="$2" branch="ai/$cleanup_slug" before after output
  before="$(capture_closeout_immutable_state "$cleanup_target_root" "$branch")"
  output=''
  if output="$(run_in_fixture "$cleanup_target_root" \
      bash scripts/agent-closeout-dev-local.sh --cleanup-preflight 2>&1)"; then
    fail "$label unexpectedly passed cleanup preflight"
  fi
  case "$output" in *"$expected"*) ;; *) fail "$label reported the wrong blocker: $output" ;; esac
  after="$(capture_closeout_immutable_state "$cleanup_target_root" "$branch")"
  test "$after" = "$before" || fail "$label mutated state before blocking"
}

test_cleanup_known_blockers_and_grouped_diagnostics() {
  local external output index leaf path source_output

  start_cleanup_preservation_case owner-symlink
  external="$test_root/owner-symlink-external"
  mkdir -p -- "$external"
  printf 'retain\n' > "$external/sentinel"
  ln -s "$external" "$cleanup_target_root/coverage"
  assert_standalone_preflight_blocked_without_mutation owner-symlink \
    'Symbolic-link cleanup owner blocks deletion of coverage'
  test -L "$cleanup_target_root/coverage" || fail 'owner-symlink preflight removed the owner'
  test -f "$external/sentinel" || fail 'owner-symlink preflight traversed the owner'

  start_cleanup_preservation_case nested-git
  mkdir -p -- "$cleanup_target_root/coverage/nested"
  printf 'generated\n' > "$cleanup_target_root/coverage/generated.info"
  git init --quiet --initial-branch=main "$cleanup_target_root/coverage/nested"
  assert_standalone_preflight_blocked_without_mutation nested-git \
    'Nested Git metadata blocks cleanup of coverage'
  test -d "$cleanup_target_root/coverage/nested/.git" || fail 'nested-Git preflight deleted metadata'

  start_cleanup_preservation_case tracked-owner
  mkdir -p -- "$cleanup_target_root/coverage"
  printf 'tracked\n' > "$cleanup_target_root/coverage/tracked.info"
  git -C "$cleanup_target_root" add -f coverage/tracked.info
  git -C "$cleanup_target_root" commit --quiet -m 'fixture: tracked cleanup owner sentinel'
  printf 'generated\n' > "$cleanup_target_root/coverage/generated.info"
  assert_standalone_preflight_blocked_without_mutation tracked-owner \
    'Tracked files block cleanup of coverage'
  test -f "$cleanup_target_root/coverage/tracked.info" || fail 'tracked-owner preflight deleted tracked content'
  test -f "$cleanup_target_root/coverage/generated.info" || fail 'tracked-owner preflight deleted generated sibling'

  start_cleanup_preservation_case live-smoke-symlink
  external="$test_root/live-smoke-symlink-external"
  mkdir -p -- "$external" "$cleanup_target_root/artifacts"
  printf 'retain\n' > "$external/sentinel"
  ln -s "$external" "$cleanup_target_root/artifacts/live-smoke"
  assert_standalone_preflight_blocked_without_mutation live-smoke-symlink \
    'artifacts/live-smoke is a symbolic link'
  test -L "$cleanup_target_root/artifacts/live-smoke" || fail 'Live Smoke preflight removed linked evidence'
  test -f "$external/sentinel" || fail 'Live Smoke preflight traversed linked evidence'

  new_fixture ancestor-symlink
  start_fixture_task ancestor-symlink
  external="$test_root/ancestor-symlink-external"
  mkdir -p -- "$external/bin"
  printf 'retain\n' > "$external/bin/generated.bin"
  ln -s "$external" "$task_root/buildlink"
  # The child Bash process expands its positional parameters.
  # shellcheck disable=SC2016
  expect_failure 'known owner ancestor symlink' 'Symbolic-link traversal blocks cleanup of buildlink/bin' \
    bash -c 'source "$1"; oca_assert_known_cleanup_artifact_safe "$2" buildlink/bin buildlink/bin "??"' _ \
      "$task_root/scripts/agent-workflow-local.sh" "$task_root"
  test -L "$task_root/buildlink" || fail 'ancestor-symlink safety check removed the ancestor'
  test -f "$external/bin/generated.bin" || fail 'ancestor-symlink safety check traversed the ancestor'

  new_fixture grouped-diagnostics
  start_fixture_task grouped-diagnostics
  for index in $(seq 1 34); do
    path="unknown-$(printf '%02d' "$index")"
    mkdir -p -- "$task_root/$path"
    printf 'DO-NOT-PRINT-CONTENT\n' > "$task_root/$path/leaf-1.txt"
  done
  for leaf in 2 3 4 5; do
    printf 'DO-NOT-PRINT-CONTENT\n' > "$task_root/unknown-01/leaf-$leaf.txt"
  done
  mkdir -p -- "$task_root/artifacts-lookalike"
  printf 'retain\n' > "$task_root/artifacts-lookalike/unknown.txt"
  output=''
  if output="$(run_in_fixture "$task_root" \
      bash scripts/agent-closeout-dev-local.sh --cleanup-preflight 2>&1)"; then
    fail 'grouped unknown diagnostics unexpectedly admitted unknown leaves'
  fi
  case "$output" in
    *'unknown-leaves=39 groups=35 displayed-groups=32 omitted-groups=3'*) ;;
    *) fail "grouped diagnostics reported the wrong bounded totals: $output" ;;
  esac
  case "$output" in
    *'scope=parent status=?? parent=unknown-01 leaves=5 omitted-examples=2 examples=unknown-01/leaf-1.txt,unknown-01/leaf-2.txt,unknown-01/leaf-3.txt'*) ;;
    *) fail "grouped diagnostics did not deterministically cap examples: $output" ;;
  esac
  test "$(printf '%s\n' "$output" | grep -c 'cleanup-unknown-group')" -eq 32 \
    || fail 'grouped diagnostics did not cap displayed groups at 32'
  case "$output" in
    *"$task_root"*) fail 'grouped diagnostics exposed an absolute task path' ;;
    *'DO-NOT-PRINT-CONTENT'*) fail 'grouped diagnostics exposed file content' ;;
  esac
  for index in $(seq 1 34); do
    path="unknown-$(printf '%02d' "$index")/leaf-1.txt"
    test -f "$task_root/$path" || fail "grouping authorized deletion of $path"
  done
  test -f "$task_root/artifacts-lookalike/unknown.txt" \
    || fail 'known-looking diagnostic group authorized deletion'

  source_output="$(bash -c 'source "$1"; oca_is_known_disposable_artifact artifacts-lookalike/unknown.txt "??" && printf admitted' _ \
    "$task_root/scripts/agent-workflow-local.sh" || true)"
  test -z "$source_output" || fail 'diagnostic grouping changed literal owner classification authority'
  tests_run=$((tests_run + 6))
}

test_operation_and_artifact_safety() {
  local operation_path output external
  new_fixture safety
  start_fixture_task safety
  close_fixture_task "$task_root"
  operation_path="$(git -C "$task_root/upstream/opencode" rev-parse --path-format=absolute --git-path MERGE_HEAD)"
  git -C "$task_root/upstream/opencode" rev-parse HEAD > "$operation_path"
  mkdir -p "$task_root/artifacts/live-smoke"
  printf 'private\n' > "$task_root/artifacts/live-smoke/evidence.txt"
  expect_failure 'submodule operation-state cleanup' "Repository has Git operation state 'MERGE_HEAD'" \
    run_in_fixture "$fixture_root" bash scripts/agent-cleanup-task-worktree.sh "$task_root" ai/safety
  test -f "$operation_path" || fail 'cleanup removed submodule operation state'
  test -f "$task_root/artifacts/live-smoke/evidence.txt" || fail 'operation blocker did not precede artifact deletion'
  rm -f -- "$operation_path"
  printf 'unknown\n' > "$task_root/unknown.txt"
  expect_failure 'unknown artifact cleanup' 'cleanup-readiness' \
    run_in_fixture "$fixture_root" bash scripts/agent-cleanup-task-worktree.sh "$task_root" ai/safety
  test -f "$task_root/unknown.txt" || fail 'cleanup removed unknown artifact'
  rm -f -- "$task_root/unknown.txt"
  rm -rf -- "$task_root/artifacts"
  external="$test_root/live-smoke-external"
  mkdir -p -- "$external" "$task_root/artifacts"
  printf 'keep\n' > "$external/sentinel"
  ln -s "$external" "$task_root/artifacts/live-smoke"
  expect_failure 'live-smoke symlink cleanup' 'artifacts/live-smoke is a symbolic link' \
    run_in_fixture "$fixture_root" bash scripts/agent-cleanup-task-worktree.sh "$task_root" ai/safety
  test -f "$external/sentinel" || fail 'cleanup traversed Live Smoke symlink'
  test -L "$task_root/artifacts/live-smoke" || fail 'cleanup removed Live Smoke symlink evidence'
  tests_run=$((tests_run + 3))
}

generated_husky_leaves=(
  .gitignore h husky.sh pre-commit pre-merge-commit prepare-commit-msg commit-msg
  post-commit applypatch-msg pre-applypatch post-applypatch pre-rebase post-rewrite
  post-checkout post-merge pre-push pre-auto-gc
)

create_generated_cleanup_outputs() {
  local leaf upstream="$task_root/upstream/opencode"
  printf '.ui-snapshots/\n' >> "$task_root/.gitignore"
  mkdir -p "$task_root/.ui-snapshots/run-local" "$upstream/.husky/_"
  printf 'snapshot\n' > "$task_root/.ui-snapshots/run-local/frame.png"
  printf 'manifest\n' > "$task_root/.ui-snapshots/run-local/manifest.json"
  printf '#!/bin/sh\nexit 0\n' > "$upstream/.husky/pre-push"
  git -C "$upstream" switch --quiet -c generated-hooks
  git -C "$upstream" add .husky/pre-push
  git -C "$upstream" commit --quiet -m 'track project hook'
  git -C "$task_root" add .gitignore upstream/opencode
  git -C "$task_root" commit --quiet -m 'select generated-output fixture'
  for leaf in "${generated_husky_leaves[@]}"; do
    printf 'generated\n' > "$upstream/.husky/_/$leaf"
  done
  printf '*\n' > "$upstream/.husky/_/.gitignore"
}

test_generated_cleanup_readiness() {
  local before after leaf owners
  new_fixture generated-readiness
  start_fixture_task generated-readiness
  create_generated_cleanup_outputs
  if git -C "$task_root/upstream/opencode" check-ignore --quiet .husky/_; then
    fail 'fixture incorrectly ignores the Husky directory itself'
  fi
  before="$(capture_closeout_immutable_state "$task_root" ai/generated-readiness)"
  run_in_fixture "$task_root" bash scripts/agent-closeout-dev-local.sh --cleanup-preflight
  after="$(capture_closeout_immutable_state "$task_root" ai/generated-readiness)"
  test "$before" = "$after" || fail 'generated readiness changed refs or artifacts'
  owners="$(run_in_fixture "$task_root" bash -c '
    set -euo pipefail
    source "$1"
    oca_assert_artifact_operation_readiness "$2" "$2/upstream/opencode"
    printf "%s\n" "${OCA_KNOWN_ARTIFACTS[@]}"
  ' _ "$task_root/scripts/agent-workflow-local.sh" "$task_root")"
  test "$(printf '%s\n' "$owners" | wc -l)" -eq 18 || fail 'expected one snapshot tree and seventeen Husky leaf owners'
  printf '%s\n' "$owners" | grep -Fxq .ui-snapshots || fail 'snapshot owner did not collapse'
  for leaf in "${generated_husky_leaves[@]}"; do
    printf '%s\n' "$owners" | grep -Fxq "upstream/opencode/.husky/_/$leaf" || fail "missing Husky leaf owner: $leaf"
    test -f "$task_root/upstream/opencode/.husky/_/$leaf" || fail 'preflight removed a hook leaf'
  done
  test -f "$task_root/.ui-snapshots/run-local/frame.png" || fail 'preflight removed snapshot output'
  tests_run=$((tests_run + 1))
}

run_direct_artifact_cleanup() {
  local root="$1"
  # The child Bash process, not this harness frame, expands the positional parameters and arrays.
  # shellcheck disable=SC2016
  run_in_fixture "$root" bash -c '
    set -euo pipefail
    source "$1"
    oca_assert_artifact_operation_readiness "$2" "$3"
    oca_remove_known_cleanup_artifacts
    oca_assert_artifact_operation_readiness "$2" "$3"
    [ "${#OCA_KNOWN_ARTIFACTS[@]}" -eq 0 ]
  ' _ "$root/scripts/agent-workflow-local.sh" "$root" "$root/upstream/opencode"
}

test_generated_cleanup_boundaries() {
  local path leaf before after output external saved relative display root expected
  new_fixture generated-boundaries
  start_fixture_task generated-boundaries
  create_generated_cleanup_outputs
  for path in .ui-snapshots .ui-snapshots/run-local/frame.png; do
    expect_failure "unignored snapshot $path" '' bash -c \
      'source "$1"; oca_is_known_disposable_artifact "$2" "??"' _ \
      "$task_root/scripts/agent-workflow-local.sh" "$path"
  done
  for leaf in "${generated_husky_leaves[@]}"; do
    expect_failure "unignored Husky $leaf" '' bash -c \
      'source "$1"; oca_is_known_disposable_artifact "$2" "??"' _ \
      "$task_root/scripts/agent-workflow-local.sh" "upstream/opencode/.husky/_/$leaf"
  done
  for path in \
      .ui-snapshots-other/frame.png custom-out/frame.png elsewhere/.ui-snapshots/frame.png \
      .husky/_/pre-push upstream/opencode/.husky/extra \
      upstream/opencode/.husky/_/extra upstream/opencode/.husky/_/bin/item \
      upstream/opencode/.husky/_/node_modules/pkg/item upstream/opencode/.husky/_/nested/obj/item; do
    mkdir -p "$task_root/${path%/*}"
    printf 'retain\n' > "$task_root/$path"
    before="$(capture_closeout_immutable_state "$task_root" ai/generated-boundaries)"
    expect_failure "standalone unknown $path" 'cleanup-readiness' \
      run_in_fixture "$task_root" bash scripts/agent-closeout-dev-local.sh --cleanup-preflight
    expect_failure "automatic unknown $path" 'cleanup-readiness' \
      run_in_fixture "$task_root" bash scripts/agent-closeout-dev-local.sh --validation-evidence negative-fixture
    expect_failure "worker unknown $path" 'cleanup-readiness' \
      run_in_fixture "$task_root" bash -c 'set -euo pipefail; source "$1"; oca_cleanup_artifact_worker "$2" "$2/upstream/opencode"' _ \
      "$task_root/scripts/agent-workflow-local.sh" "$task_root"
    after="$(capture_closeout_immutable_state "$task_root" ai/generated-boundaries)"
    test "$before" = "$after" || fail "unknown $path changed refs or artifacts"
    test "$(cat "$task_root/$path")" = retain || fail 'unknown leaf was removed'
    test -f "$task_root/upstream/opencode/.husky/_/.gitignore" || fail 'unknown blocked only after deletion'
    rm "$task_root/$path"
  done

  # Validate shape at the production seam even when Git omits an empty directory.
  relative=.husky/_/pre-push
  display="upstream/opencode/$relative"
  root="$task_root/upstream/opencode"
  saved="$test_root/saved-generated-pre-push"
  mv "$root/$relative" "$saved"
  mkdir "$root/$relative"
  expect_failure 'directory-shaped Husky leaf' 'not a regular file' \
    run_in_fixture "$task_root" bash -c 'source "$1"; oca_assert_known_cleanup_artifact_safe "$2" "$3" "$4" "!!"' _ \
    "$task_root/scripts/agent-workflow-local.sh" "$root" "$relative" "$display"
  mkdir "$root/$relative/obj"
  printf 'retain\n' > "$root/$relative/obj/item"
  expect_failure 'nonempty directory-shaped Husky leaf' 'cleanup-readiness' run_direct_artifact_cleanup "$task_root"
  rm "$root/$relative/obj/item"
  rmdir "$root/$relative/obj"
  rmdir "$root/$relative"
  mv "$saved" "$root/$relative"

  external="$test_root/generated-external"
  mkdir "$external"
  printf 'keep\n' > "$external/sentinel"
  for relative in .husky/_/pre-push .husky/_ .husky; do
    saved="$test_root/saved-link-owner"
    mv "$root/$relative" "$saved"
    ln -s "$external" "$root/$relative"
    case "$relative" in
      .husky/_/pre-push) expected='Symbolic-link cleanup owner' ;;
      *) expected='Symbolic-link traversal' ;;
    esac
    expect_failure "Husky link $relative" "$expected" \
      run_in_fixture "$task_root" bash -c 'source "$1"; oca_assert_known_cleanup_artifact_safe "$2" .husky/_/pre-push upstream/opencode/.husky/_/pre-push "!!"' _ \
      "$task_root/scripts/agent-workflow-local.sh" "$root"
    test -L "$root/$relative" || fail 'Husky link was deleted'
    test "$(cat "$external/sentinel")" = keep || fail 'Husky link target changed'
    rm "$root/$relative"
    mv "$saved" "$root/$relative"
  done
  mv "$task_root/.ui-snapshots" "$test_root/saved-snapshots"
  ln -s "$external" "$task_root/.ui-snapshots"
  expect_failure 'snapshot owner link' 'Symbolic-link cleanup owner' \
    run_in_fixture "$task_root" bash -c 'source "$1"; oca_assert_known_cleanup_artifact_safe "$2" .ui-snapshots .ui-snapshots "!!"' _ \
    "$task_root/scripts/agent-workflow-local.sh" "$task_root"
  rm "$task_root/.ui-snapshots"
  mv "$test_root/saved-snapshots" "$task_root/.ui-snapshots"
  mkdir "$task_root/.ui-snapshots/nested"
  git init --quiet "$task_root/.ui-snapshots/nested"
  expect_failure 'snapshot nested Git' 'Nested Git metadata' run_direct_artifact_cleanup "$task_root"
  test -f "$root/.husky/_/.gitignore" || fail 'nested Git rejection deleted Husky ignore'
  rm -rf "$task_root/.ui-snapshots/nested"

  # The tree owner's interior links are unlinked, not traversed. The worker
  # validates the whole Husky collection before deleting its inner ignore file.
  ln -s "$external" "$task_root/.ui-snapshots/external-link"
  run_in_fixture "$task_root" bash -c 'set -euo pipefail; source "$1"; oca_run_cleanup_artifact_phase "$2" "$2/upstream/opencode"' _ \
    "$task_root/scripts/agent-workflow-local.sh" "$task_root"
  test ! -e "$task_root/.ui-snapshots" || fail 'snapshot owner survived worker'
  test -f "$root/.husky/pre-push" || fail 'tracked project hook removed'
  for leaf in "${generated_husky_leaves[@]}"; do
    test ! -e "$root/.husky/_/$leaf" || fail "generated leaf survived worker: $leaf"
  done
  test "$(cat "$external/sentinel")" = keep || fail 'snapshot interior link was traversed'
  tests_run=$((tests_run + 6))

  new_fixture generated-tracked
  start_fixture_task generated-tracked
  create_generated_cleanup_outputs
  git -C "$task_root" add -f .ui-snapshots/run-local/frame.png
  git -C "$task_root" commit --quiet -m 'track snapshot sentinel'
  expect_failure 'tracked snapshot owner' 'Tracked files block cleanup' run_direct_artifact_cleanup "$task_root"
  test -f "$task_root/.ui-snapshots/run-local/manifest.json" || fail 'tracked snapshot guard deleted sibling'
  git -C "$task_root/upstream/opencode" add -f .husky/_/pre-push
  git -C "$task_root/upstream/opencode" commit --quiet -m 'track generated-name sentinel'
  expect_failure 'tracked Husky leaf' 'Tracked files block cleanup' \
    run_in_fixture "$task_root" bash -c 'source "$1"; oca_assert_known_cleanup_artifact_safe "$2" .husky/_/pre-push upstream/opencode/.husky/_/pre-push "!!"' _ \
    "$task_root/scripts/agent-workflow-local.sh" "$task_root/upstream/opencode"
  tests_run=$((tests_run + 1))
}

test_generated_hook_lifecycle() {
  local mode upstream parent_before authority_before task_before upstream_tip root_hooks hook_log unrelated unrelated_tip output leaf
  for mode in normal prepare; do
    new_fixture "generated-hooks-$mode"
    start_fixture_task "generated-hooks-$mode-unrelated"
    unrelated="$task_root"
    unrelated_tip="$(git -C "$unrelated" rev-parse HEAD)"
    start_fixture_task "generated-hooks-$mode"
    create_generated_cleanup_outputs
    upstream="$task_root/upstream/opencode"
    hook_log="$test_root/hooks-$mode.log"
    root_hooks="$test_root/root-hooks-$mode"
    mkdir "$root_hooks"
    printf '#!/bin/sh\nexit 0\n' > "$root_hooks/pre-push"
    git -C "$fixture_root/upstream/opencode" config core.hooksPath "$root_hooks"
    cat > "$upstream/.husky/pre-push" <<'EOF'
#!/bin/sh
set -eu
test -f .husky/_/h
test -f .husky/_/.gitignore
test -f node_modules/fixture-dependency
# Git exports repository-local variables to hooks; do not apply them to the
# separate authorities inspected by this fixture-only ordering assertion.
test "$(env -u GIT_DIR -u GIT_WORK_TREE -u GIT_INDEX_FILE git -C "$OCA_HOOK_PARENT" rev-parse dev_local)" = "$OCA_HOOK_PARENT_BEFORE"
test "$(env -u GIT_DIR -u GIT_WORK_TREE -u GIT_INDEX_FILE git -C "$OCA_HOOK_AUTHORITY" rev-parse dev_local)" = "$OCA_HOOK_AUTHORITY_BEFORE"
printf 'tracked-pre-push:%s\n' "$OCA_HOOK_RESULT" >> "$OCA_HOOK_LOG"
test "$OCA_HOOK_RESULT" = allow
EOF
    git -C "$upstream" add .husky/pre-push
    git -C "$upstream" commit --quiet -m 'instrument tracked pre-push'
    git -C "$task_root" add upstream/opencode
    git -C "$task_root" commit --quiet -m 'select instrumented hook'
    # Fixture-only dispatcher models the generated launcher -> h -> tracked hook path.
    printf '#!/bin/sh\n. "$(dirname "$0")/h"\n' > "$upstream/.husky/_/pre-push"
    printf 'exec sh -e .husky/"$(basename "$0")" "$@"\n' > "$upstream/.husky/_/h"
    chmod +x "$upstream/.husky/_/pre-push"
    git -C "$upstream" config core.hooksPath .husky/_
    mkdir "$upstream/node_modules"
    printf 'dependency\n' > "$upstream/node_modules/fixture-dependency"
    if [ "$mode" = prepare ]; then
      commit_parent_change "$fixture_root" generated-divergence
    fi
    parent_before="$(git -C "$fixture_root" rev-parse dev_local)"
    authority_before="$(git -C "$fixture_authority" rev-parse dev_local)"
    task_before="$(git -C "$task_root" rev-parse HEAD)"
    upstream_tip="$(git -C "$upstream" rev-parse HEAD)"
    run_in_fixture "$task_root" bash scripts/agent-closeout-dev-local.sh --cleanup-preflight >/dev/null
    local -a arguments=(--validation-evidence generated-hook-fixture)
    [ "$mode" != prepare ] || arguments=(--prepare-divergence)
    expect_failure "$mode tracked-hook rejection" 'Unable to fast-forward permanent upstream' \
      run_in_fixture "$task_root" env OCA_HOOK_PARENT="$fixture_root" OCA_HOOK_PARENT_BEFORE="$parent_before" \
      OCA_HOOK_AUTHORITY="$fixture_authority" OCA_HOOK_AUTHORITY_BEFORE="$authority_before" \
      OCA_HOOK_LOG="$hook_log" OCA_HOOK_RESULT=reject bash scripts/agent-closeout-dev-local.sh "${arguments[@]}"
    test "$(cat "$hook_log")" = tracked-pre-push:reject || fail 'tracked hook was not reached with dependencies intact'
    test "$(git -C "$fixture_root" rev-parse dev_local)" = "$parent_before" || fail 'rejected hook advanced parent'
    test "$(git -C "$fixture_authority" rev-parse dev_local)" = "$authority_before" || fail 'rejected hook advanced upstream'
    test "$(git -C "$task_root" rev-parse HEAD)" = "$task_before" || fail 'rejected hook prepared parent merge'
    run_in_fixture "$task_root" env OCA_HOOK_PARENT="$fixture_root" OCA_HOOK_PARENT_BEFORE="$parent_before" \
      OCA_HOOK_AUTHORITY="$fixture_authority" OCA_HOOK_AUTHORITY_BEFORE="$authority_before" \
      OCA_HOOK_LOG="$hook_log" OCA_HOOK_RESULT=allow bash scripts/agent-closeout-dev-local.sh "${arguments[@]}" >/dev/null
    test "$(cat "$hook_log")" = $'tracked-pre-push:reject\ntracked-pre-push:allow' || fail 'successful integration bypassed tracked hook'
    test "$(git -C "$fixture_authority" rev-parse dev_local)" = "$upstream_tip" || fail 'upstream authority did not advance'
    if [ "$mode" = prepare ]; then
      test "$(git -C "$fixture_root" rev-parse dev_local)" = "$parent_before" || fail 'prepare advanced parent'
      test "$(git -C "$task_root" rev-parse MERGE_HEAD)" = "$parent_before" || fail 'prepare lacks exact parent merge'
      git -C "$task_root" commit --quiet -m 'retain ordered parent merge'
      test "$(git -C "$task_root" rev-parse HEAD^1)" = "$task_before" || fail 'wrong first merge parent'
      test "$(git -C "$task_root" rev-parse HEAD^2)" = "$parent_before" || fail 'wrong second merge parent'
      run_in_fixture "$task_root" bash scripts/agent-closeout-dev-local.sh --cleanup-preflight >/dev/null
      close_fixture_task "$task_root"
    fi
    test "$(git -C "$fixture_root" rev-parse dev_local)" = "$(git -C "$task_root" rev-parse HEAD)" || fail 'parent containment missing'
    for leaf in "${generated_husky_leaves[@]}"; do
      test -f "$upstream/.husky/_/$leaf" || fail 'integration deleted generated hooks'
    done
    test -f "$upstream/node_modules/fixture-dependency" || fail 'integration deleted dependencies'
    test -f "$task_root/.ui-snapshots/run-local/frame.png" || fail 'automatic preflight deleted snapshots'
    output="$(run_in_fixture "$fixture_root" bash scripts/agent-cleanup-task-worktree.sh "$task_root" "ai/generated-hooks-$mode" 2>&1)" \
      || fail "generated lifecycle cleanup failed: $output"
    assert_output_in_order 'generated post-containment cleanup' "$output" \
      'stage=safety-containment status=passed' 'deleted-owners=19 remaining-owners=0 unknown=0' 'stage=submodule-deinit status=started'
    test ! -e "$task_root" || fail 'contained generated task survived cleanup'
    test "$(git -C "$fixture_root/upstream/opencode" config core.hooksPath)" = "$root_hooks" || fail 'root hook configuration changed'
    test "$(cat "$root_hooks/pre-push")" = $'#!/bin/sh\nexit 0' || fail 'root hook changed'
    test "$(git -C "$unrelated" rev-parse HEAD)" = "$unrelated_tip" || fail 'unrelated task changed'
    test -e "$unrelated/upstream/opencode/.git" || fail 'unrelated submodule deinitialized'
    assert_fixture_root_upstream_ready 'generated hook cleanup'
    tests_run=$((tests_run + 1))
  done
}

test_cleanup_artifact_parity() {
  local path external index output nested owner_count expected
  local -a generated_paths=(
    artifacts/cache/deep/item.bin
    TestResults/results.trx
    .vs/cache.bin
    .idea/index.bin
    coverage/report.bin
    bin/root-output.dll
    obj/root-output.bin
    src/Generated/bin/nested-output.exe
    tests/Generated/obj/nested-output.pdb
    upstream/opencode/node_modules/package/index.js
    upstream/opencode/.bun/cache.bin
    upstream/opencode/.turbo/cache.bin
    upstream/opencode/.cache/cache.bin
    upstream/opencode/dist/cli/bin/opencode
    upstream/opencode/packages/app/.turbo/turbo-typecheck.log
    upstream/opencode/packages/app/dist/assets/app.js
    upstream/opencode/packages/opencode/node_modules/package/index.js
    upstream/opencode/packages/client/.cache/cache.bin
    upstream/opencode/packages/core/.bun/cache.bin
    upstream/opencode/packages/app/e2e/playwright-report/index.html
    upstream/opencode/packages/app/e2e/test-results/results.json
    upstream/opencode/packages/sdk/js/tsconfig.tsbuildinfo
    upstream/opencode/.opencode/node_modules/@opencode-ai/plugin/index.js
    upstream/opencode/.opencode/package.json
    upstream/opencode/.opencode/package-lock.json
    upstream/opencode/.opencode/bun.lock
  )

  new_fixture artifact-parity
  start_fixture_task artifact-parity
  for path in "${generated_paths[@]}"; do
    mkdir -p -- "$task_root/${path%/*}"
    printf 'generated\n' > "$task_root/$path"
  done
  for index in {1..25}; do
    printf 'generated duplicate\n' > "$task_root/artifacts/cache/deep/duplicate-$index.bin"
  done
  printf 'generated duplicate\n' > "$task_root/src/Generated/bin/second-output.dll"
  # The child Bash process expands the cleanup array after sourcing the helper.
  # shellcheck disable=SC2016
  owner_count="$(run_in_fixture "$task_root" bash -c '
    source "$1"
    oca_assert_artifact_operation_readiness "$2" "$3"
    printf "%d\n" "${#OCA_KNOWN_ARTIFACTS[@]}"
  ' _ "$task_root/scripts/agent-workflow-local.sh" "$task_root" "$task_root/upstream/opencode")"
  test "$owner_count" -eq 26 \
    || fail "known cleanup leaves did not collapse to 26 generated owners: $owner_count"
  run_direct_artifact_cleanup "$task_root"
  for path in "${generated_paths[@]}"; do
    test ! -e "$task_root/$path" || fail "known generated artifact remained after cleanup: $path"
  done
  test -f "$task_root/upstream/opencode/.opencode/.gitignore" \
    || fail 'narrow .opencode cleanup removed tracked ignore policy'

  mkdir -p -- "$task_root/data" "$task_root/upstream/opencode/.opencode/dist"
  printf 'retain\n' > "$task_root/data/manual.bin"
  printf 'retain\n' > "$task_root/upstream/opencode/.opencode/agent.md"
  printf 'retain\n' > "$task_root/upstream/opencode/.opencode/dist/output.bin"
  expect_failure 'unknown binary and authored .opencode cleanup' 'cleanup-readiness' \
    run_direct_artifact_cleanup "$task_root"
  test -f "$task_root/data/manual.bin" || fail 'unknown binary was removed'
  test -f "$task_root/upstream/opencode/.opencode/agent.md" || fail 'authored .opencode content was removed'
  test -f "$task_root/upstream/opencode/.opencode/dist/output.bin" \
    || fail 'generated-looking authored .opencode content was removed'
  rm -f -- "$task_root/data/manual.bin" "$task_root/upstream/opencode/.opencode/agent.md" \
    "$task_root/upstream/opencode/.opencode/dist/output.bin"
  rmdir "$task_root/upstream/opencode/.opencode/dist"
  rmdir "$task_root/data"
  if bash -c 'source "$1"; oca_is_known_disposable_artifact "$2" "??"' _ \
      "$task_root/scripts/agent-workflow-local.sh" upstream/opencode/.opencode/package.json; then
    fail 'unignored upstream .opencode package state was classified as disposable'
  fi
  for path in \
      upstream/opencode/packages/app/e2e/playwright-report/index.html \
      upstream/opencode/packages/app/e2e/test-results/results.json \
      upstream/opencode/packages/sdk/js/tsconfig.tsbuildinfo; do
    if bash -c 'source "$1"; oca_is_known_disposable_artifact "$2" "??"' _ \
        "$task_root/scripts/agent-workflow-local.sh" "$path"; then
      fail "unignored exact generated owner was classified as disposable: $path"
    fi
  done

  external="$test_root/artifact-parity-external"
  mkdir -p -- "$external" "$task_root/artifacts/generated"
  printf 'keep\n' > "$external/sentinel"
  ln -s "$external" "$task_root/artifacts/generated/package-link"
  run_direct_artifact_cleanup "$task_root"
  test ! -e "$task_root/artifacts/generated/package-link" \
    || fail 'generated artifact symlink remained after cleanup'
  test "$(cat "$external/sentinel")" = keep || fail 'generated artifact symlink target was touched'

  ln -s "$external" "$task_root/coverage"
  expect_failure 'known artifact owner symlink cleanup' 'Symbolic-link cleanup owner blocks deletion' \
    run_direct_artifact_cleanup "$task_root"
  test -L "$task_root/coverage" || fail 'known-artifact owner symlink was removed'
  test "$(cat "$external/sentinel")" = keep || fail 'known-artifact owner symlink target was touched'
  rm -f -- "$task_root/coverage"

  mkdir -p -- "$task_root/upstream/opencode/packages/nested"
  ln -s "$external" "$task_root/upstream/opencode/packages/nested/node_modules"
  expect_failure 'nested upstream artifact owner symlink cleanup' 'Symbolic-link cleanup owner blocks deletion' \
    run_direct_artifact_cleanup "$task_root"
  test -L "$task_root/upstream/opencode/packages/nested/node_modules" \
    || fail 'nested upstream generated-owner symlink was removed'
  test "$(cat "$external/sentinel")" = keep \
    || fail 'nested upstream generated-owner symlink target was touched'
  rm -f -- "$task_root/upstream/opencode/packages/nested/node_modules"
  rmdir "$task_root/upstream/opencode/packages/nested"

  for path in \
      packages/app/e2e/playwright-report \
      packages/app/e2e/test-results \
      packages/sdk/js/tsconfig.tsbuildinfo; do
    mkdir -p -- "$task_root/upstream/opencode/${path%/*}"
    if [ "$path" = packages/sdk/js/tsconfig.tsbuildinfo ]; then
      ln -s "$external/sentinel" "$task_root/upstream/opencode/$path"
      expected='Symbolic-link cleanup owner blocks deletion'
    else
      ln -s "$external" "$task_root/upstream/opencode/$path"
      expected='cleanup-readiness'
    fi
    expect_failure "exact ignored generated owner symlink cleanup: $path" \
      "$expected" \
      run_direct_artifact_cleanup "$task_root"
    test -L "$task_root/upstream/opencode/$path" \
      || fail "exact generated-owner symlink was removed: $path"
    test "$(cat "$external/sentinel")" = keep \
      || fail "exact generated-owner symlink target was touched: $path"
    rm -f -- "$task_root/upstream/opencode/$path"
  done

  nested="$task_root/coverage/nested"
  mkdir -p -- "$nested"
  git init --quiet --initial-branch=main "$nested"
  expect_failure 'known artifact nested Git cleanup' 'Nested Git metadata blocks cleanup' \
    run_direct_artifact_cleanup "$task_root"
  test -d "$nested/.git" || fail 'nested Git metadata was removed'
  rm -rf -- "$task_root/coverage"

  mkdir -p -- "$task_root/:retained/bin"
  printf 'tracked\n' > "$task_root/:retained/bin/tracked.txt"
  git -C "$task_root" --literal-pathspecs add -f -- ':retained/bin/tracked.txt'
  git -C "$task_root" commit --quiet -m 'track magic-path cleanup sentinel'
  printf 'generated\n' > "$task_root/:retained/bin/generated.bin"
  expect_failure 'magic-path tracked owner cleanup' 'Tracked files block cleanup' \
    run_direct_artifact_cleanup "$task_root"
  test -f "$task_root/:retained/bin/tracked.txt" || fail 'magic-path tracked sentinel was removed'
  test -f "$task_root/:retained/bin/generated.bin" || fail 'magic-path generated sibling was removed before tracked-owner rejection'
  tests_run=$((tests_run + 5))
}

install_cleanup_removal_failure_git_wrapper() {
  local bin="$1"
  mkdir -p -- "$bin"
  cat > "$bin/git" <<'EOF'
#!/usr/bin/env bash
set -euo pipefail
command_name=''
skip_next=no
for argument in "$@"; do
  if [ "$skip_next" = yes ]; then
    skip_next=no
    continue
  fi
  case "$argument" in
    -C|-c|--git-dir|--work-tree) skip_next=yes ;;
    -*) ;;
    *) command_name="$argument"; break ;;
  esac
done
if [ "$command_name" = worktree ] && [[ " $* " == *' worktree remove '* ]]; then
  mode=normal
  if [[ " $* " == *' --force '* ]]; then
    mode=force
  fi
  printf '%s\n' "$mode" >> "${OCA_CLEANUP_REMOVE_CALL_LOG:?}"
  printf 'injected-%s-stdout\n' "$mode"
  printf 'injected-%s-stderr\n' "$mode" >&2
  if [ "$mode" = normal ]; then
    exit 96
  fi
  if [ "${OCA_CLEANUP_FORCE_FAILURE:-no}" = yes ]; then
    exit 95
  fi
fi
exec "$OCA_REAL_GIT" "$@"
EOF
  chmod +x "$bin/git"
}

install_fake_gnu_timeout() {
  local bin="$1"
  mkdir -p -- "$bin"
  cat > "$bin/timeout" <<'EOF'
#!/usr/bin/env bash
set -euo pipefail
if [ "${1:-}" = --version ]; then
  printf 'timeout (GNU coreutils) fixture\n'
  exit 0
fi
printf 'call\n' >> "${OCA_FAKE_TIMEOUT_CALL_LOG:?}"
printf '%s\n' "$@" > "${OCA_FAKE_TIMEOUT_ARGUMENT_LOG:?}"
exit "${OCA_FAKE_TIMEOUT_STATUS:?}"
EOF
  chmod +x "$bin/timeout"
}

assert_fake_timeout_invocation() {
  local label="$1" deadline="$2" expected_calls="${3:-1}"
  local -a arguments=()
  mapfile -t arguments < "$fake_timeout_argument_log"
  test "$(wc -l < "$fake_timeout_call_log")" -eq "$expected_calls" \
    || fail "$label retried or omitted its bounded worker"
  test "${arguments[0]:-}" = --signal=TERM || fail "$label did not request TERM"
  test "${arguments[1]:-}" = --kill-after=15s || fail "$label did not request a 15-second KILL escalation"
  test "${arguments[2]:-}" = "${deadline}s" || fail "$label used the wrong fixed deadline"
}

run_direct_fake_timeout_case() {
  local phase="$1" status="$2" expected="$3" output
  : > "$fake_timeout_call_log"
  : > "$fake_timeout_argument_log"
  output=''
  # The child Bash process expands its positional parameters.
  # shellcheck disable=SC2016
  if output="$(env PATH="$fake_timeout_bin:$PATH" \
      OCA_FAKE_TIMEOUT_CALL_LOG="$fake_timeout_call_log" \
      OCA_FAKE_TIMEOUT_ARGUMENT_LOG="$fake_timeout_argument_log" \
      OCA_FAKE_TIMEOUT_STATUS="$status" \
      OCA_CLEANUP_PREFLIGHT_TIMEOUT_SECONDS=1 OCA_CLEANUP_ARTIFACT_TIMEOUT_SECONDS=1 \
      bash -c 'source "$1"; oca_run_bounded_phase "$2" true' _ \
        "$repo_root/scripts/agent-workflow-local.sh" "$phase" 2>&1)"; then
    fail "$phase fake-timeout status $status unexpectedly succeeded"
  fi
  case "$output" in *"$expected"*) ;; *) fail "$phase fake-timeout status $status was misclassified: $output" ;; esac
  case "$phase" in
    cleanup-preflight) assert_fake_timeout_invocation "$phase status $status" 600 ;;
    cleanup-artifacts) assert_fake_timeout_invocation "$phase status $status" 900 ;;
  esac
}

test_cleanup_timeout_contract() {
  local empty_bin output before after branch source_check
  fake_timeout_bin="$test_root/fake-gnu-timeout"
  fake_timeout_call_log="$test_root/fake-timeout.calls"
  fake_timeout_argument_log="$test_root/fake-timeout.arguments"
  install_fake_gnu_timeout "$fake_timeout_bin"

  run_direct_fake_timeout_case cleanup-preflight 42 'failed with status 42; no retry is permitted'
  run_direct_fake_timeout_case cleanup-preflight 124 'timed out after 600s; no retry is permitted'
  run_direct_fake_timeout_case cleanup-preflight 137 'timed out after 600s; no retry is permitted'
  run_direct_fake_timeout_case cleanup-artifacts 42 'failed with status 42; no retry is permitted'
  run_direct_fake_timeout_case cleanup-artifacts 124 'timed out after 900s; no retry is permitted'
  run_direct_fake_timeout_case cleanup-artifacts 137 'timed out after 900s; no retry is permitted'

  empty_bin="$test_root/no-timeout-bin"
  mkdir -p -- "$empty_bin"
  output=''
  # The child Bash process expands its positional parameter.
  # shellcheck disable=SC2016
  if output="$(env PATH="$empty_bin" /bin/bash -c \
      'source "$1"; oca_run_bounded_phase cleanup-preflight /bin/true' _ \
      "$repo_root/scripts/agent-workflow-local.sh" 2>&1)"; then
    fail 'missing GNU timeout unexpectedly admitted an unbounded preflight'
  fi
  case "$output" in *'GNU timeout is required for bounded workflow phase cleanup-preflight'*) ;;
    *) fail "missing GNU timeout reported the wrong blocker: $output" ;;
  esac

  new_fixture cleanup-artifact-timeout
  start_fixture_task cleanup-artifact-timeout
  branch=ai/cleanup-artifact-timeout
  commit_parent_change "$task_root" cleanup-artifact-timeout
  close_fixture_task "$task_root"
  mkdir -p -- "$task_root/coverage"
  printf 'retain\n' > "$task_root/coverage/worker-timeout.info"
  before="$(capture_closeout_immutable_state "$task_root" "$branch")"
  : > "$fake_timeout_call_log"
  : > "$fake_timeout_argument_log"
  output=''
  if output="$(cd "$fixture_root" && env PATH="$fake_timeout_bin:$PATH" \
      OCA_FAKE_TIMEOUT_CALL_LOG="$fake_timeout_call_log" \
      OCA_FAKE_TIMEOUT_ARGUMENT_LOG="$fake_timeout_argument_log" \
      OCA_FAKE_TIMEOUT_STATUS=124 OCA_CLEANUP_ARTIFACT_TIMEOUT_SECONDS=1 \
      bash scripts/agent-cleanup-task-worktree.sh "$task_root" "$branch" 2>&1)"; then
    fail 'timed-out cleanup artifact worker unexpectedly continued'
  fi
  case "$output" in *'timed out after 900s; no retry is permitted'*) ;;
    *) fail "artifact worker timeout reported the wrong blocker: $output" ;;
  esac
  assert_fake_timeout_invocation 'cleanup artifact worker' 900
  after="$(capture_closeout_immutable_state "$task_root" "$branch")"
  test "$after" = "$before" || fail 'artifact worker timeout changed retained task/root/provenance state'
  test -f "$task_root/coverage/worker-timeout.info" || fail 'artifact worker timeout deleted admitted output'
  test -e "$task_root/upstream/opencode/.git" || fail 'artifact worker timeout deinitialized the submodule'
  case "$output" in
    *'stage=submodule-deinit'*|*'stage=worktree-remove'*|*'stage=branch-provenance-cleanup'*)
      fail 'artifact worker timeout reached post-worker lifecycle' ;;
  esac

  source_check="$(python3 - "$repo_root" <<'PY'
import pathlib
import re
import sys

root = pathlib.Path(sys.argv[1])
library = (root / "scripts/agent-workflow-local.sh").read_text(encoding="utf-8")
cleanup = (root / "scripts/agent-cleanup-task-worktree.sh").read_text(encoding="utf-8")

def body(name: str) -> str:
    match = re.search(rf"^{name}\(\) \{{\n(.*?)^\}}$", library, re.M | re.S)
    if match is None:
        raise SystemExit(f"missing function {name}")
    return match.group(1)

bounded = body("oca_run_bounded_phase")
preflight = body("oca_run_cleanup_preflight")
artifacts = body("oca_run_cleanup_artifact_phase")
if 'if "$timeout_path" --signal=TERM --kill-after=15s "${deadline}s" "$@"; then' not in bounded:
    raise SystemExit("bounded phase does not synchronously wait for GNU timeout")
for name, text, call in (
    ("preflight", preflight, "oca_run_bounded_phase cleanup-preflight"),
    ("artifacts", artifacts, "oca_run_bounded_phase cleanup-artifacts"),
):
    if text.count(call) != 1:
        raise SystemExit(f"{name} does not have exactly one bounded worker invocation")
    if re.search(r"\b(?:nohup|disown)\b", text) or "&" in text:
        raise SystemExit(f"{name} contains a detached/background route")
artifact_call = cleanup.find('oca_run_cleanup_artifact_phase "$task_root" "$submodule_root"')
deinit = cleanup.find('submodule deinit -f -- upstream/opencode')
removal = cleanup.find('worktree remove "$task_root"')
if min(artifact_call, deinit, removal) < 0 or not artifact_call < deinit < removal:
    raise SystemExit("cleanup lifecycle does not wait for the foreground artifact worker")
print("foreground-worker-contract-ok")
PY
)" || fail "foreground bounded-worker source contract failed: $source_check"
  test "$source_check" = foreground-worker-contract-ok || fail 'foreground worker source assertion returned unexpected output'
  tests_run=$((tests_run + 8))
}

assert_fixture_root_upstream_ready() {
  local label="$1" expected status remotes
  expected="$(git -C "$fixture_root" rev-parse HEAD:upstream/opencode)"
  test -e "$fixture_root/upstream/opencode/.git" || fail "$label left root submodule uninitialized"
  status="$(git -C "$fixture_root" submodule status upstream/opencode)"
  case "$status" in ' '*) ;; *) fail "$label left root submodule unregistered: $status" ;; esac
  test "$(git -C "$fixture_root/upstream/opencode" rev-parse HEAD)" = "$expected" \
    || fail "$label left root submodule misaligned"
  if git -C "$fixture_root/upstream/opencode" symbolic-ref -q HEAD >/dev/null 2>&1; then
    fail "$label left root submodule attached"
  fi
  remotes="$(git -C "$fixture_root/upstream/opencode" remote)"
  test "$remotes" = $'local\norigin' || fail "$label left malformed root remotes: $remotes"
  test -z "$(git -C "$fixture_root" status --short --ignore-submodules=none)" \
    || fail "$label left protected root dirty"
}

test_cleanup_root_postcondition() {
  local removal_wrapper output call_log branch_tip provenance_base provenance_verified

  new_fixture cleanup-root-success
  start_fixture_task cleanup-root-success
  commit_parent_change "$task_root" cleanup-root-success
  close_fixture_task "$task_root"
  mkdir -p -- "$task_root/TestResults" "$task_root/coverage"
  printf 'generated\n' > "$task_root/TestResults/progress-owner-a.trx"
  printf 'generated\n' > "$task_root/coverage/progress-owner-b.info"
  removal_wrapper="$test_root/cleanup-removal-success-git"
  call_log="$test_root/cleanup-removal-success.calls"
  install_cleanup_removal_failure_git_wrapper "$removal_wrapper"
  output="$(cd "$fixture_root" && env \
    PATH="$removal_wrapper:$PATH" OCA_REAL_GIT="$(command -v git)" \
    OCA_CLEANUP_REMOVE_CALL_LOG="$call_log" \
    bash scripts/agent-cleanup-task-worktree.sh "$task_root" ai/cleanup-root-success 2>&1)" \
    || fail "cleanup observability success fixture failed: $output"
  assert_output_in_order 'successful cleanup progress' "$output" \
    '[agent-workflow:progress] stage=cleanup status=started' \
    '[agent-workflow:progress] stage=safety-containment status=started' \
    '[agent-workflow:progress] stage=safety-containment status=passed' \
    '[agent-workflow:progress] stage=artifact-worker deadline=900s status=started' \
    '[agent-workflow:bounded-phase] phase=cleanup-artifacts deadline=900s status=started' \
    '[agent-workflow:artifact-worker] status=ready owners=2 unknown=0' \
    '[agent-workflow:artifact-worker] status=passed deleted-owners=2 remaining-owners=0 unknown=0' \
    '[agent-workflow:bounded-phase] phase=cleanup-artifacts deadline=900s status=passed' \
    '[agent-workflow:progress] stage=artifact-worker deadline=900s status=passed' \
    '[agent-workflow:progress] stage=submodule-deinit status=started' \
    '[agent-workflow:progress] stage=submodule-deinit status=passed' \
    '[agent-workflow:progress] stage=root-restoration mode=post-deinit status=started' \
    '[agent-workflow:progress] stage=root-restoration mode=post-deinit status=passed' \
    '[agent-workflow:progress] stage=worktree-remove mode=normal status=started' \
    'injected-normal-stdout' \
    '[agent-workflow:progress] stage=worktree-remove mode=normal status=refused' \
    '[agent-workflow:progress] stage=root-restoration mode=normal-refusal status=started' \
    '[agent-workflow:progress] stage=root-restoration mode=normal-refusal status=passed' \
    '[agent-workflow:progress] stage=worktree-remove mode=guarded-force status=started' \
    'injected-force-stdout' \
    '[agent-workflow:progress] stage=worktree-remove mode=guarded-force status=passed' \
    '[agent-workflow:progress] stage=root-restoration mode=final status=started' \
    '[agent-workflow:progress] stage=root-restoration mode=final status=passed' \
    '[agent-workflow:progress] stage=branch-provenance-cleanup status=started' \
    '[agent-workflow:progress] stage=branch-provenance-cleanup status=passed' \
    '[agent-workflow:progress] stage=cleanup status=passed' \
    'Removed contained local task worktree and branch ai/cleanup-root-success. No remote was mutated.'
  test "$(cat "$call_log")" = $'normal\nforce' \
    || fail 'successful cleanup did not make exactly one normal and one force removal call'
  case "$output" in
    *injected-normal-stderr*|*injected-force-stderr*|*'fatal:'*)
      fail "successful cleanup replayed a captured Git diagnostic: $output"
      ;;
    *progress-owner-a.trx*|*progress-owner-b.info*)
      fail 'successful cleanup emitted a per-entry artifact path'
      ;;
  esac
  assert_fixture_root_upstream_ready 'successful cleanup'

  new_fixture cleanup-root-removal-failure
  start_fixture_task cleanup-root-removal-failure
  commit_parent_change "$task_root" cleanup-root-removal-failure
  close_fixture_task "$task_root"
  removal_wrapper="$test_root/cleanup-removal-failure-git"
  call_log="$test_root/cleanup-removal-failure.calls"
  install_cleanup_removal_failure_git_wrapper "$removal_wrapper"
  branch_tip="$(git -C "$fixture_root" rev-parse refs/heads/ai/cleanup-root-removal-failure)"
  provenance_base="$(git -C "$task_root" config --get branch.ai/cleanup-root-removal-failure.oca-dev-local-base)"
  provenance_verified="$(git -C "$task_root" config --get branch.ai/cleanup-root-removal-failure.oca-dev-local-verified)"
  output=''
  if output="$(cd "$fixture_root" && env \
      PATH="$removal_wrapper:$PATH" OCA_REAL_GIT="$(command -v git)" \
      OCA_CLEANUP_REMOVE_CALL_LOG="$call_log" OCA_CLEANUP_FORCE_FAILURE=yes \
      bash scripts/agent-cleanup-task-worktree.sh "$task_root" ai/cleanup-root-removal-failure 2>&1)"; then
    fail 'injected cleanup worktree removal failure unexpectedly succeeded'
  fi
  assert_output_in_order 'failed cleanup progress' "$output" \
    '[agent-workflow:progress] stage=worktree-remove mode=normal status=started' \
    'injected-normal-stdout' \
    '[agent-workflow:progress] stage=worktree-remove mode=normal status=refused' \
    '[agent-workflow:progress] stage=root-restoration mode=normal-refusal status=passed' \
    '[agent-workflow:progress] stage=worktree-remove mode=guarded-force status=started' \
    'injected-force-stdout' \
    '[agent-workflow:progress] stage=root-restoration mode=guarded-force-failure status=started' \
    '[agent-workflow:progress] stage=root-restoration mode=guarded-force-failure status=passed' \
    'single Git-managed force-removal attempt failed'
  test "$(cat "$call_log")" = $'normal\nforce' \
    || fail 'failed cleanup did not make exactly one normal and one force removal call'
  case "$output" in *'single Git-managed force-removal attempt failed'*) ;;
    *) fail "injected cleanup removal reported the wrong blocker: $output" ;;
  esac
  case "$output" in
    *injected-normal-stderr*|*injected-force-stderr*|*'fatal:'*)
      fail "failed cleanup replayed a captured Git diagnostic: $output"
      ;;
  esac
  case "$output" in
    *'stage=worktree-remove mode=guarded-force status=passed'*|*'stage=cleanup status=passed'*)
      fail 'failed cleanup emitted a false success transition'
      ;;
  esac
  assert_fixture_root_upstream_ready 'failed cleanup removal'
  test -d "$task_root" || fail 'failed cleanup removal deleted task path'
  git -C "$fixture_root" worktree list --porcelain | grep -Fqx "worktree $task_root" \
    || fail 'failed cleanup removal deleted task registration'
  test "$(git -C "$fixture_root" rev-parse refs/heads/ai/cleanup-root-removal-failure)" = "$branch_tip" \
    || fail 'failed cleanup removal changed the task branch'
  test "$(git -C "$task_root" config --get branch.ai/cleanup-root-removal-failure.oca-dev-local-base)" = "$provenance_base" \
    || fail 'failed cleanup removal changed base provenance'
  test "$(git -C "$task_root" config --get branch.ai/cleanup-root-removal-failure.oca-dev-local-verified)" = "$provenance_verified" \
    || fail 'failed cleanup removal changed verified provenance'
  tests_run=$((tests_run + 2))
}

test_worker_cleanup_into_retained_task() {
  local retained worker slug tip root_tip retained_tip authority_tip before_merge merge_tip
  new_fixture worker-consolidation
  git -C "$fixture_root/upstream/opencode" checkout --quiet --detach
  root_tip="$(git -C "$fixture_root" rev-parse HEAD)"
  authority_tip="$(git -C "$fixture_authority" rev-parse dev_local)"
  start_fixture_task retained
  retained="$task_root"
  commit_parent_change "$retained" coordinator
  mkdir -p "$retained/artifacts"
  printf 'retain proof\n' > "$retained/artifacts/proof.log"
  for slug in worker-one worker-two; do
    start_fixture_task "$slug"
    worker="$task_root"
    commit_parent_change "$worker" "$slug"
    tip="$(git -C "$worker" rev-parse HEAD)"
    before_merge="$(git -C "$retained" rev-parse HEAD)"
    git -C "$retained" merge --quiet --no-ff -m "integrate $slug" "ai/$slug"
    merge_tip="$(git -C "$retained" rev-parse HEAD)"
    test "$(git -C "$retained" rev-list --parents -n 1 HEAD)" = "$merge_tip $before_merge $tip" \
      || fail 'worker integration lost exact two-parent provenance'
    mkdir -p "$worker/artifacts"
    printf 'disposable proof\n' > "$worker/artifacts/proof.log"
    expect_failure 'default cleanup still needs dev_local containment' 'Task tip is not contained by local dev_local' \
      run_in_fixture "$fixture_root" bash scripts/agent-cleanup-task-worktree.sh "$worker" "ai/$slug"
    retained_tip="$(git -C "$retained" rev-parse HEAD)"
    run_in_fixture "$retained" bash scripts/agent-cleanup-task-worktree.sh \
      --into-task "$retained" ai/retained "$worker" "ai/$slug" >/dev/null
    test ! -e "$worker" || fail 'contained worker directory remained'
    if git -C "$retained" show-ref --verify --quiet "refs/heads/ai/$slug"; then fail 'contained worker branch remained'; fi
    git -C "$retained" merge-base --is-ancestor "$tip" HEAD || fail 'worker history lost from retained task'
    test "$(git -C "$retained" rev-parse HEAD)" = "$retained_tip" || fail 'cleanup advanced retained task'
    test "$(git -C "$fixture_root" rev-parse HEAD)" = "$root_tip" || fail 'worker cleanup advanced dev_local'
    test "$(git -C "$fixture_authority" rev-parse dev_local)" = "$authority_tip" || fail 'worker cleanup advanced upstream authority'
    test "$(cat "$retained/artifacts/proof.log")" = 'retain proof' || fail 'retained artifacts were removed'
    assert_fixture_root_upstream_ready 'worker cleanup'
    case "$(git -C "$retained" submodule status upstream/opencode)" in ' '*) ;; *) fail 'retained submodule registration was lost' ;; esac
    test -z "$(git -C "$retained" status --short)" || fail 'retained task was dirtied'
    bash -c 'source "$1"; oca_assert_dev_local_provenance_absent "$2" "$3"' _ \
      "$repo_root/scripts/agent-workflow-local.sh" "$retained" "ai/$slug"
  done
  tests_run=$((tests_run + 1))
}

prepare_worker_cleanup_fixture() {
  new_fixture "$1"
  git -C "$fixture_root/upstream/opencode" checkout --quiet --detach
  start_fixture_task retained
  worker_retained="$task_root"
  commit_parent_change "$worker_retained" coordinator
  start_fixture_task worker
  worker_deleted="$task_root"
  commit_parent_change "$worker_deleted" worker
  git -C "$worker_retained" merge --quiet --no-ff -m integrate ai/worker
  mkdir -p "$worker_deleted/artifacts" "$worker_retained/artifacts"
  printf 'worker proof\n' > "$worker_deleted/artifacts/proof.log"
  printf 'retained proof\n' > "$worker_retained/artifacts/proof.log"
}

assert_worker_cleanup_preserved() {
  test -d "$worker_deleted" && test -d "$worker_retained" || fail 'cleanup rejection removed a task'
  test -e "$worker_deleted/upstream/opencode/.git" || fail 'cleanup rejection deinitialized worker'
  test -f "$worker_deleted/artifacts/proof.log" || fail 'cleanup rejection removed worker evidence'
  test -f "$worker_retained/artifacts/proof.log" || fail 'cleanup rejection touched retained evidence'
  git -C "$fixture_root" show-ref --verify --quiet refs/heads/ai/worker || fail 'cleanup rejection deleted worker branch'
}

test_worker_cleanup_admission() {
  local mode cwd retained_arg retained_branch worker_arg worker_branch before_root before_authority old
  for mode in caller branch self root authority foreign-repo other-parent alias alias-parent retained-dirty worker-dirty uncontained unknown operation provenance upstream-branch; do
    prepare_worker_cleanup_fixture "worker-$mode"
    cwd="$worker_retained"; retained_arg="$worker_retained"; retained_branch=ai/retained
    worker_arg="$worker_deleted"; worker_branch=ai/worker
    before_root="$(git -C "$fixture_root" rev-parse HEAD)"
    before_authority="$(git -C "$fixture_authority" rev-parse dev_local)"
    case "$mode" in
      caller) cwd="$worker_deleted" ;;
      branch) retained_branch=ai/wrong ;;
      self) worker_arg="$worker_retained"; worker_branch=ai/retained ;;
      root) worker_arg="$fixture_root"; worker_branch=dev_local ;;
      authority) worker_arg="$fixture_authority"; worker_branch=ai/authority ;;
      foreign-repo)
        worker_arg="$test_root/foreign-worker"; mkdir "$worker_arg"
        git init --quiet --initial-branch=ai/worker "$worker_arg"
        configure_identity "$worker_arg"; commit_parent_change "$worker_arg" foreign ;;
      other-parent)
        mkdir "$test_root/other-parent"
        worker_arg="$test_root/other-parent/OpenCodeAvalonia-elsewhere"; worker_branch=ai/elsewhere
        git -C "$fixture_root" worktree add --quiet -b "$worker_branch" "$worker_arg" ;;
      alias)
        ln -s "$worker_deleted" "$fixture_worktrees/worker-alias"
        worker_arg="$fixture_worktrees/worker-alias" ;;
      alias-parent)
        ln -s "$fixture_worktrees" "$test_root/alias-parent"
        worker_arg="$test_root/alias-parent/OpenCodeAvalonia-worker" ;;
      retained-dirty) printf 'dirty\n' >> "$worker_retained/coordinator.txt" ;;
      worker-dirty) printf 'dirty\n' >> "$worker_deleted/worker.txt" ;;
      uncontained) commit_parent_change "$worker_deleted" unmerged ;;
      unknown) printf 'keep\n' > "$worker_deleted/unknown-evidence.txt" ;;
      operation) printf '%s\n' "$before_root" > "$(git -C "$worker_deleted" rev-parse --git-path MERGE_HEAD)" ;;
      provenance) git -C "$worker_deleted" config --unset-all branch.ai/worker.oca-dev-local-base ;;
      upstream-branch)
        old="$(git -C "$worker_deleted/upstream/opencode" rev-parse HEAD)"
        git -C "$worker_deleted/upstream/opencode" switch --quiet -c uncontained
        commit_parent_change "$worker_deleted/upstream/opencode" uncontained
        git -C "$worker_deleted/upstream/opencode" checkout --quiet --detach "$old" ;;
    esac
    expect_failure "worker cleanup $mode" '[agent-workflow:blocked]' \
      run_in_fixture "$cwd" bash "$worker_retained/scripts/agent-cleanup-task-worktree.sh" \
      --into-task "$retained_arg" "$retained_branch" "$worker_arg" "$worker_branch"
    assert_worker_cleanup_preserved
    test "$(git -C "$fixture_root" rev-parse HEAD)" = "$before_root" || fail 'rejected cleanup moved dev_local'
    test "$(git -C "$fixture_authority" rev-parse dev_local)" = "$before_authority" || fail 'rejected cleanup moved upstream authority'
    tests_run=$((tests_run + 1))
  done
}

test_worker_cleanup_enumeration_failures() {
  local kind shape wrapper output base
  for kind in history branches; do
    for shape in empty partial; do
      prepare_worker_cleanup_fixture "worker-enumeration-$kind-$shape"
      wrapper="$test_root/enum-$kind-$shape"; mkdir "$wrapper"
      cat > "$wrapper/git" <<'EOF'
#!/usr/bin/env bash
set -euo pipefail
if { [ "$OCA_ENUM_KIND" = history ] && [[ " $* " == *" -C $OCA_ENUM_WORKER rev-list --reverse "* ]]; } \
  || { [ "$OCA_ENUM_KIND" = branches ] && [[ " $* " == *" -C $OCA_ENUM_WORKER/upstream/opencode for-each-ref "* ]] && [[ " $* " == *' refs/heads '* ]]; }; then
  if [ "$OCA_ENUM_SHAPE" = partial ]; then "$OCA_REAL_GIT" "$@" | head -n 1; fi
  exit 72
fi
exec "$OCA_ENUM_NEXT_GIT" "$@"
EOF
      chmod +x "$wrapper/git"
      base="$(git -C "$worker_deleted" config --get branch.ai/worker.oca-dev-local-base)"
      if output="$(cd "$worker_retained" && env PATH="$wrapper:$PATH" OCA_REAL_GIT="$(command -v git)" \
        OCA_ENUM_NEXT_GIT="$fixture_guard/git" OCA_ENUM_KIND="$kind" OCA_ENUM_SHAPE="$shape" OCA_ENUM_WORKER="$worker_deleted" \
        bash scripts/agent-cleanup-task-worktree.sh --into-task "$worker_retained" ai/retained "$worker_deleted" ai/worker 2>&1)"; then
        fail "failed $kind/$shape enumeration authorized deletion"
      fi
      case "$output" in *'partial output was rejected'*) ;; *) fail "wrong enumeration failure: $output" ;; esac
      assert_worker_cleanup_preserved
      test "$(git -C "$worker_deleted" config --get branch.ai/worker.oca-dev-local-base)" = "$base" || fail 'failed enumeration cleared provenance'
      tests_run=$((tests_run + 1))
    done
  done
}

test_worker_cleanup_ref_freshness() {
  local which wrapper move_root output
  for which in worker retained root authority; do
    prepare_worker_cleanup_fixture "worker-freshness-$which"
    case "$which" in worker) move_root="$worker_deleted" ;; retained) move_root="$worker_retained" ;; root) move_root="$fixture_root" ;; authority) move_root="$fixture_authority" ;; esac
    wrapper="$test_root/freshness-$which"; mkdir "$wrapper"
    cat > "$wrapper/timeout" <<'EOF'
#!/usr/bin/env bash
set -euo pipefail
"$OCA_REAL_TIMEOUT" "$@"
if [[ " $* " == *' 900s '* ]]; then
  old="$(git -C "$OCA_MOVE_ROOT" rev-parse HEAD)"
  new="$(printf 'injected concurrent change\n' | git -C "$OCA_MOVE_ROOT" -c user.name=Fixture -c user.email=fixture@example.invalid commit-tree "$old^{tree}" -p "$old")"
  git -C "$OCA_MOVE_ROOT" update-ref HEAD "$new" "$old"
fi
EOF
    chmod +x "$wrapper/timeout"
    if output="$(cd "$worker_retained" && env PATH="$wrapper:$fixture_guard:$PATH" OCA_REAL_GIT="$(command -v git)" \
      OCA_REAL_TIMEOUT="$(command -v timeout)" OCA_MOVE_ROOT="$move_root" \
      bash scripts/agent-cleanup-task-worktree.sh --into-task "$worker_retained" ai/retained "$worker_deleted" ai/worker 2>&1)"; then
      fail "changed $which identity authorized lifecycle cleanup"
    fi
    case "$output" in *'changed during cleanup'*) ;; *) fail "wrong freshness failure: $output" ;; esac
    test -e "$worker_deleted/upstream/opencode/.git" || fail 'freshness failure deinitialized worker'
    git -C "$fixture_root" show-ref --verify --quiet refs/heads/ai/worker || fail 'freshness failure deleted worker branch'
    test -f "$worker_retained/artifacts/proof.log" || fail 'freshness failure deleted retained evidence'
    tests_run=$((tests_run + 1))
  done
}

test_worker_cleanup_failure_lifecycle() {
  local wrapper output calls base fake_timeout_call_log fake_timeout_argument_log
  prepare_worker_cleanup_fixture worker-timeout
  wrapper="$test_root/worker-timeout-wrapper"
  install_fake_gnu_timeout "$wrapper"
  fake_timeout_call_log="$test_root/worker-timeout.calls"
  fake_timeout_argument_log="$test_root/worker-timeout.args"
  if output="$(cd "$worker_retained" && env PATH="$wrapper:$fixture_guard:$PATH" OCA_REAL_GIT="$(command -v git)" \
    OCA_FAKE_TIMEOUT_CALL_LOG="$fake_timeout_call_log" OCA_FAKE_TIMEOUT_ARGUMENT_LOG="$fake_timeout_argument_log" OCA_FAKE_TIMEOUT_STATUS=124 \
    bash scripts/agent-cleanup-task-worktree.sh --into-task "$worker_retained" ai/retained "$worker_deleted" ai/worker 2>&1)"; then
    fail 'worker artifact timeout authorized lifecycle cleanup'
  fi
  case "$output" in *'timed out after 900s; no retry is permitted'*) ;; *) fail "wrong worker timeout: $output" ;; esac
  assert_fake_timeout_invocation 'worker artifact cleanup' 900
  assert_worker_cleanup_preserved

  prepare_worker_cleanup_fixture worker-remove-failure
  wrapper="$test_root/worker-remove-wrapper"; calls="$test_root/worker-remove.calls"
  install_cleanup_removal_failure_git_wrapper "$wrapper"
  base="$(git -C "$worker_deleted" config --get branch.ai/worker.oca-dev-local-base)"
  if output="$(cd "$worker_retained" && env PATH="$wrapper:$fixture_guard:$PATH" OCA_REAL_GIT="$(command -v git)" \
    OCA_CLEANUP_REMOVE_CALL_LOG="$calls" OCA_CLEANUP_FORCE_FAILURE=yes \
    bash scripts/agent-cleanup-task-worktree.sh --into-task "$worker_retained" ai/retained "$worker_deleted" ai/worker 2>&1)"; then
    fail 'failed worker removal reported success'
  fi
  test "$(cat "$calls")" = $'normal\nforce' || fail 'worker removal did not use the one guarded force attempt'
  test -d "$worker_deleted" || fail 'failed removal lost worker path'
  git -C "$fixture_root" show-ref --verify --quiet refs/heads/ai/worker || fail 'failed removal deleted worker branch'
  test "$(git -C "$worker_deleted" config --get branch.ai/worker.oca-dev-local-base)" = "$base" || fail 'failed removal cleared provenance'
  assert_fixture_root_upstream_ready 'failed worker removal'
  case "$(git -C "$worker_retained" submodule status upstream/opencode)" in ' '*) ;; *) fail 'failed removal broke retained registration' ;; esac
  test -f "$worker_retained/artifacts/proof.log" || fail 'failed removal deleted retained proof'
  tests_run=$((tests_run + 2))
}

if [ "${1:-}" = --worker-cleanup-focused-only ]; then
  test_worker_cleanup_into_retained_task
  test_worker_cleanup_admission
  test_worker_cleanup_enumeration_failures
  test_worker_cleanup_ref_freshness
  test_worker_cleanup_failure_lifecycle
  printf 'Focused worker cleanup checks passed (%d cases/groups).\n' "$tests_run"
  exit 0
fi

if [ "$#" -eq 0 ] || [ "${1:-}" = --cleanup-classification-focused-only ]; then
  bash "$repo_root/tests/AgentCleanupReadiness.Tests.sh"
  tests_run=$((tests_run + 1))
fi

if [ "${1:-}" = --cleanup-classification-focused-only ]; then
  test_generated_cleanup_readiness
  test_generated_cleanup_boundaries
  test_generated_hook_lifecycle
  test_cleanup_preflight_parity_and_admission
  test_cleanup_readiness_producer_failures
  test_partial_allocation_nested_git_producer_failures
  test_cleanup_known_blockers_and_grouped_diagnostics
  test_operation_and_artifact_safety
  test_cleanup_artifact_parity
  test_cleanup_timeout_contract
  test_cleanup_root_postcondition
  printf 'Focused cleanup classification checks passed (%d cases/groups).\n' "$tests_run"
  exit 0
fi

if [ "${1:-}" = --cleanup-observability-focused-only ]; then
  test_cleanup_root_postcondition
  printf 'Focused cleanup observability checks passed (%d cases/groups).\n' "$tests_run"
  exit 0
fi

if [ "${1:-}" = --parent-retry-focused-only ]; then
  test_parent_pending_completion_lifetime
  printf 'Focused parent retry lifetime checks passed (%d cases/groups).\n' "$tests_run"
  exit 0
fi

if [ "${1:-}" = --repair-focused-only ]; then
  test_parent_privacy_gate
  test_production_entry_allocation_rollbacks
  test_upstream_final_transition_authentication
  test_cleanup_negative_gate_preservation
  printf 'Focused final-review repair checks passed (%d cases/groups).\n' "$tests_run"
  exit 0
fi

test_parent_privacy_gate
test_bootstrap_idempotence_and_marker_matrix
test_transport_and_authority_exclusion
test_registered_rollback_shape_matrix
test_production_entry_allocation_rollbacks
test_parent_pending_completion_lifetime
test_closeout_paths_and_failures
test_upstream_final_transition_authentication
test_root_recovery_and_cleanup
test_cleanup_negative_gate_preservation
test_generated_cleanup_readiness
test_generated_cleanup_boundaries
test_generated_hook_lifecycle
test_cleanup_preflight_parity_and_admission
test_cleanup_readiness_producer_failures
test_partial_allocation_nested_git_producer_failures
test_cleanup_known_blockers_and_grouped_diagnostics
test_operation_and_artifact_safety
test_cleanup_artifact_parity
test_cleanup_timeout_contract
test_cleanup_root_postcondition

test_worker_cleanup_into_retained_task
test_worker_cleanup_admission
test_worker_cleanup_enumeration_failures
test_worker_cleanup_ref_freshness
test_worker_cleanup_failure_lifecycle

python3 - "$repo_root" <<'PY'
import pathlib
import re
import sys

root = pathlib.Path(sys.argv[1])
bash = (root / "scripts/agent-workflow-local.sh").read_text(encoding="utf-8")
cleanup = (root / "scripts/agent-cleanup-task-worktree.sh").read_text(encoding="utf-8")
powershell = (root / "scripts/agent-workflow-common.ps1").read_text(encoding="utf-8")
expected = [
    "MERGE_HEAD", "MERGE_AUTOSTASH", "rebase-merge", "rebase-apply",
    "CHERRY_PICK_HEAD", "sequencer", "REVERT_HEAD", "BISECT_LOG",
    "BISECT_START", "NOTES_MERGE_PARTIAL", "NOTES_MERGE_REF",
    "NOTES_MERGE_WORKTREE",
]
bash_block = re.search(r"OCA_GIT_OPERATION_ENTRIES=\(\n(.*?)\n\)", bash, re.S)
ps_block = re.search(r"\$script:WorkflowGitOperationEntries = @\(\n(.*?)\n\)", powershell, re.S)
if bash_block is None or ps_block is None:
    raise SystemExit("Operation-entry declarations are missing.")
if [line.strip() for line in bash_block.group(1).splitlines() if line.strip()] != expected:
    raise SystemExit("Bash operation-entry inventory changed.")
if re.findall(r'"([A-Za-z0-9_-]+)"', ps_block.group(1)) != expected:
    raise SystemExit("PowerShell operation-entry inventory disagrees with Bash.")
for obsolete in (
    "oca_assert_final_gitlink_unchanged",
    "refs/agent-workflow/origin-heads",
    'worktree prune',
):
    if obsolete in bash or obsolete in cleanup:
        raise SystemExit(f"Obsolete ordinary mechanism remains: {obsolete}")
worker = re.search(r"^oca_cleanup_artifact_worker\(\) \{\n(.*?)^\}$", bash, re.M | re.S)
if worker is None:
    raise SystemExit("Cleanup artifact worker is missing.")
worker_ordered = [
    'oca_assert_artifact_operation_readiness "$task_root" "$submodule_root"',
    'oca_delete_live_smoke_evidence "$task_root"',
    'oca_remove_known_cleanup_artifacts',
    'oca_assert_artifact_operation_readiness "$task_root" "$submodule_root"',
]
worker_positions = []
cursor = 0
for value in worker_ordered:
    position = worker.group(1).find(value, cursor)
    worker_positions.append(position)
    if position >= 0:
        cursor = position + len(value)
if -1 in worker_positions:
    raise SystemExit(f"Artifact worker destructive ordering changed: {worker_positions!r}")
ordered = [
    'oca_run_cleanup_artifact_phase "$task_root" "$submodule_root"',
    'submodule deinit -f -- upstream/opencode',
    'oca_restore_root_upstream_after_cleanup "$dev_root" "$authority" "$current_parent_gitlink"',
    'worktree remove "$task_root"',
    'branch -d "$task_branch"',
]
positions = []
cursor = 0
for value in ordered:
    position = cleanup.find(value, cursor)
    positions.append(position)
    if position >= 0:
        cursor = position + len(value)
if -1 in positions:
    raise SystemExit(f"Cleanup destructive ordering changed: {positions!r}")
final_root_repair = cleanup.rfind(
    'oca_restore_root_upstream_after_cleanup "$dev_root" "$authority" "$current_parent_gitlink"'
)
branch_delete = cleanup.find('branch -d "$task_branch"')
if final_root_repair < positions[-2] or branch_delete < final_root_repair:
    raise SystemExit(
        f"Cleanup final root-repair ordering changed: {final_root_repair}, {branch_delete}"
    )
for relative in (
    "scripts/agent-merge-to-dev.ps1",
    "scripts/agent-merge-to-dev-fastpath.ps1",
    "scripts/agent-recover-merge-closeout.ps1",
):
    text = (root / relative).read_text(encoding="utf-8")
    if "Assert-WorkflowCleanupOperationState" not in text:
        raise SystemExit(f"Operator PowerShell cleanup lost operation-state safety: {relative}")
for relative in (".github/workflows", "upstream/opencode/.github/workflows"):
    workflows = sorted(
        path for path in (root / relative).glob("*")
        if path.suffix in (".yml", ".yaml")
    )
    if workflows:
        raise SystemExit(f"GitHub workflow definitions must remain absent: {workflows}")
PY
tests_run=$((tests_run + 1))

printf 'Agent-local workflow checks passed (%d cases/groups).\n' "$tests_run"
