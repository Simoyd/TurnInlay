#!/usr/bin/env bash
set -euo pipefail

repo_root="$(cd -- "${BASH_SOURCE[0]%/*}/.." && pwd)"
if [ "$#" -gt 1 ] || { [ "$#" -eq 1 ] && [ "$1" != --early-falsifier-only ]; }; then
  printf 'Usage: bash tests/AgentLocalWorkflow.Tests.sh [--early-falsifier-only]\n' >&2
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
  printf 'B\n' > "$lifecycle_seed/upstream.txt"
  git -C "$lifecycle_seed" add upstream.txt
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

  fresh=offline-fresh
  (cd "$lifecycle_root" && env PATH="$guard_bin:$PATH" OCA_REAL_GIT="$(command -v git)" \
    bash scripts/agent-start-task-worktree.sh "$fresh" "$lifecycle_worktrees") >/dev/null
  fresh_root="$lifecycle_worktrees/OpenCodeAvalonia-$fresh"
  test "$(git -C "$fresh_root" rev-parse HEAD:upstream/opencode)" = "$upstream_u" || fail 'fresh parent gitlink did not select U'
  test "$(git -C "$fresh_root/upstream/opencode" rev-parse HEAD)" = "$upstream_u" || fail 'fresh detached submodule did not materialize U'
  test "$(git -C "$authority" rev-parse refs/heads/dev_local)" = "$upstream_u" || fail 'authority moved away from U'
  git -C "$authority" merge-base --is-ancestor "$upstream_u" refs/heads/dev_local || fail 'authority no longer contains U'
  if git -C "$fresh_root/upstream/opencode" symbolic-ref -q HEAD >/dev/null 2>&1; then
    fail 'fresh submodule is not detached'
  fi
  tests_run=$((tests_run + 1))
}

run_earliest_offline_lifecycle
printf 'Earliest offline lifecycle falsifier passed (%d case).\n' "$tests_run"

if [ "$#" -eq 1 ]; then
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
  printf 'B\n' > "$fixture_seed/upstream.txt"
  git -C "$fixture_seed" add upstream.txt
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

commit_parent_change() {
  local root="$1" name="$2"
  printf '%s\n' "$name" > "$root/$name.txt"
  git -C "$root" add "$name.txt"
  git -C "$root" commit --quiet -m "$name"
}

test_closeout_paths_and_failures() {
  local authority_before root_before old first_parent second_parent upstream_tip parent_tip x_tip first_outgoing second_outgoing missing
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
  expect_failure 'missing upstream gitlink' 'Worktree is not clean' \
    run_in_fixture "$task_root" bash scripts/agent-closeout-dev-local.sh --validation-evidence broad-fixture
  test "$(git -C "$fixture_root" rev-parse dev_local)" = "$root_before" || fail 'missing upstream gitlink advanced parent'

  start_fixture_task uncontained-outgoing
  root_before="$(git -C "$fixture_root" rev-parse dev_local)"
  git -C "$task_root/upstream/opencode" switch --quiet -c orphan-upstream "$fixture_b"
  printf 'orphan\n' > "$task_root/upstream/opencode/orphan.txt"
  git -C "$task_root/upstream/opencode" add orphan.txt
  git -C "$task_root/upstream/opencode" commit --quiet -m orphan
  x_tip="$(git -C "$task_root/upstream/opencode" rev-parse HEAD)"
  git -C "$task_root" add upstream/opencode
  git -C "$task_root" commit --quiet -m 'select orphan'
  git -C "$task_root/upstream/opencode" switch --quiet -c final-upstream "$(git -C "$fixture_authority" rev-parse refs/heads/dev_local)"
  git -C "$task_root" add upstream/opencode
  git -C "$task_root" commit --quiet -m 'restore authority tip'
  expect_failure 'uncontained outgoing gitlink' "does not retain outgoing gitlink $x_tip" \
    run_in_fixture "$task_root" bash scripts/agent-closeout-dev-local.sh --validation-evidence broad-fixture
  test "$(git -C "$fixture_root" rev-parse dev_local)" = "$root_before" || fail 'uncontained outgoing gitlink advanced parent'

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
  expect_failure 'unknown artifact cleanup' 'Unknown untracked or ignored artifacts' \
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

test_bootstrap_idempotence_and_marker_matrix
test_transport_and_authority_exclusion
test_registered_rollback_shape_matrix
test_closeout_paths_and_failures
test_root_recovery_and_cleanup
test_operation_and_artifact_safety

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
ordered = [
    'oca_assert_cleanup_operation_state "$task_root"',
    'oca_remove_live_smoke_evidence "$task_root"',
    'oca_remove_known_cleanup_artifacts',
    'submodule deinit -f -- upstream/opencode',
    'worktree remove "$task_root"',
    'branch -d "$task_branch"',
]
positions = [cleanup.find(value) for value in ordered]
if -1 in positions or positions != sorted(positions):
    raise SystemExit(f"Cleanup destructive ordering changed: {positions!r}")
for relative in (
    "scripts/agent-merge-to-dev.ps1",
    "scripts/agent-merge-to-dev-fastpath.ps1",
    "scripts/agent-recover-merge-closeout.ps1",
):
    text = (root / relative).read_text(encoding="utf-8")
    if "Assert-WorkflowCleanupOperationState" not in text:
        raise SystemExit(f"Operator PowerShell cleanup lost operation-state safety: {relative}")
ci = (root / ".github/workflows/ci.yml").read_text(encoding="utf-8")
if "run: bash tests/AgentLocalWorkflow.Tests.sh" not in ci:
    raise SystemExit("CI no longer routes the Linux workflow harness.")
PY
tests_run=$((tests_run + 1))

printf 'Agent-local workflow checks passed (%d cases/groups).\n' "$tests_run"
