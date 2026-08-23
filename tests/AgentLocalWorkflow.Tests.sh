#!/usr/bin/env bash
set -euo pipefail

repo_root="$(cd -- "${BASH_SOURCE[0]%/*}/.." && pwd)"
test_root="$(mktemp -d)"
trap 'rm -rf -- "$test_root"' EXIT

fixture="$test_root/repo"
worktrees="$test_root/worktrees"
mkdir -p -- "$fixture/scripts" "$worktrees"
git init --quiet --initial-branch=dev_local "$fixture"
git -C "$fixture" config user.name "Local Workflow Tests"
git -C "$fixture" config user.email "workflow-tests@example.invalid"
git -C "$fixture" config remote.origin.url "$test_root/unused-parent-remote.git"
git -C "$fixture" config remote.origin.fetch '+refs/heads/*:refs/remotes/origin/*'
cp "$repo_root/scripts/agent-workflow-local.sh" "$fixture/scripts/"
cp "$repo_root/scripts/agent-start-task-worktree.sh" "$fixture/scripts/"
cp "$repo_root/scripts/agent-closeout-dev-local.sh" "$fixture/scripts/"
cp "$repo_root/scripts/agent-cleanup-task-worktree.sh" "$fixture/scripts/"
printf 'base\n' > "$fixture/state.txt"
printf 'artifacts/\nTestResults/\n.vs/\n.idea/\ncoverage/\n**/bin/\n**/obj/\nupstream/opencode/node_modules/\nupstream/opencode/.bun/\nupstream/opencode/.turbo/\nupstream/opencode/.cache/\nupstream/opencode/dist/\n' > "$fixture/.gitignore"
git -C "$fixture" add .
git -C "$fixture" commit --quiet -m base

start_task() {
  local slug="$1"
  (cd "$fixture" && bash scripts/agent-start-task-worktree.sh "$slug" "$worktrees") >/dev/null
  git -C "$worktrees/OpenCodeAvalonia-$slug" config user.name "Local Workflow Tests"
  git -C "$worktrees/OpenCodeAvalonia-$slug" config user.email "workflow-tests@example.invalid"
}

commit_task_change() {
  local root="$1" name="$2"
  printf '%s\n' "$name" > "$root/$name.txt"
  git -C "$root" add "$name.txt"
  git -C "$root" commit --quiet -m "$name"
}

advance_dev() {
  local name="$1"
  printf '%s\n' "$name" > "$fixture/$name.txt"
  git -C "$fixture" add "$name.txt"
  git -C "$fixture" commit --quiet -m "$name"
}

expect_closeout_block() {
  local root="$1" label="$2"
  if (cd "$root" && bash scripts/agent-closeout-dev-local.sh --validation-evidence fixture) >/dev/null 2>&1; then
    printf 'Unsafe closeout was not blocked: %s\n' "$label" >&2
    exit 1
  fi
}

start_task first
first="$worktrees/OpenCodeAvalonia-first"
printf 'first\n' >> "$first/state.txt"
git -C "$first" add state.txt
git -C "$first" commit --quiet -m first
first_tip="$(git -C "$first" rev-parse HEAD)"
(cd "$first" && bash scripts/agent-closeout-dev-local.sh --validation-evidence fixture) >/dev/null
[ "$(git -C "$fixture" rev-parse dev_local)" = "$first_tip" ]

start_task gitlink-history
gitlink_history="$worktrees/OpenCodeAvalonia-gitlink-history"
mkdir -p "$gitlink_history/upstream"
git -C "$gitlink_history" update-index --add --cacheinfo "160000,$first_tip,upstream/opencode"
git -C "$gitlink_history" commit --quiet -m 'temporary gitlink change'
git -C "$gitlink_history" rm --quiet --cached upstream/opencode
git -C "$gitlink_history" commit --quiet -m 'restore gitlink endpoint'
(cd "$gitlink_history" && bash scripts/agent-closeout-dev-local.sh --validation-evidence fixture) >/dev/null
[ "$(git -C "$fixture" rev-parse dev_local)" = "$(git -C "$gitlink_history" rev-parse HEAD)" ]

start_task changed-gitlink
changed_gitlink="$worktrees/OpenCodeAvalonia-changed-gitlink"
mkdir -p "$changed_gitlink/upstream"
git -C "$changed_gitlink" update-index --add --cacheinfo "160000,$first_tip,upstream/opencode"
git -C "$changed_gitlink" commit --quiet -m 'select local gitlink'
dev_before_gitlink_block="$(git -C "$fixture" rev-parse dev_local)"
if (cd "$changed_gitlink" && bash scripts/agent-closeout-dev-local.sh --validation-evidence fixture) >/dev/null 2>&1; then
  printf 'Final changed gitlink was not blocked.\n' >&2
  exit 1
fi
[ "$(git -C "$fixture" rev-parse dev_local)" = "$dev_before_gitlink_block" ]

start_task divergence
divergence="$worktrees/OpenCodeAvalonia-divergence"
commit_task_change "$divergence" task
advance_dev dev
(cd "$divergence" && bash scripts/agent-closeout-dev-local.sh --prepare-divergence) >/dev/null
test -f "$(git -C "$divergence" rev-parse --git-path MERGE_HEAD)"
git -C "$divergence" commit --quiet -m 'merge dev_local into task'
[ "$(git -C "$divergence" rev-list --parents -n 1 HEAD | wc -w)" -eq 3 ]
commit_task_change "$divergence" after-merge
(cd "$divergence" && bash scripts/agent-closeout-dev-local.sh --validation-evidence fixture) >/dev/null

advance_dev dev-second
commit_task_change "$divergence" task-second
(cd "$divergence" && bash scripts/agent-closeout-dev-local.sh --prepare-divergence) >/dev/null
git -C "$divergence" commit --quiet -m 'merge second dev_local advancement'
commit_task_change "$divergence" after-second-merge
(cd "$divergence" && bash scripts/agent-closeout-dev-local.sh --validation-evidence fixture) >/dev/null

start_task aborted-merge
aborted_merge="$worktrees/OpenCodeAvalonia-aborted-merge"
commit_task_change "$aborted_merge" aborted-task
advance_dev aborted-dev
(cd "$aborted_merge" && bash scripts/agent-closeout-dev-local.sh --prepare-divergence) >/dev/null
git -C "$aborted_merge" merge --abort
expect_closeout_block "$aborted_merge" 'aborted prepared merge'

start_task rebased
rebased="$worktrees/OpenCodeAvalonia-rebased"
commit_task_change "$rebased" rebase-task
advance_dev rebase-dev
(cd "$rebased" && bash scripts/agent-closeout-dev-local.sh --prepare-divergence) >/dev/null
git -C "$rebased" merge --abort
git -C "$rebased" rebase dev_local >/dev/null
expect_closeout_block "$rebased" 'rebased incorporation'

start_task squashed
squashed="$worktrees/OpenCodeAvalonia-squashed"
commit_task_change "$squashed" squash-task
advance_dev squash-dev
(cd "$squashed" && bash scripts/agent-closeout-dev-local.sh --prepare-divergence) >/dev/null
git -C "$squashed" merge --abort
git -C "$squashed" merge --squash dev_local >/dev/null
git -C "$squashed" commit --quiet -m 'squashed dev_local incorporation'
expect_closeout_block "$squashed" 'squashed incorporation'

start_task cherry-picked
cherry_picked="$worktrees/OpenCodeAvalonia-cherry-picked"
commit_task_change "$cherry_picked" cherry-task
advance_dev cherry-dev
(cd "$cherry_picked" && bash scripts/agent-closeout-dev-local.sh --prepare-divergence) >/dev/null
cherry_dev="$(git -C "$cherry_picked" config --get branch.ai/cherry-picked.oca-dev-local-pending-dev)"
git -C "$cherry_picked" merge --abort
git -C "$cherry_picked" cherry-pick "$cherry_dev" >/dev/null
expect_closeout_block "$cherry_picked" 'cherry-picked incorporation'

start_task replacement
replacement="$worktrees/OpenCodeAvalonia-replacement"
commit_task_change "$replacement" replacement-task
advance_dev replacement-dev
(cd "$replacement" && bash scripts/agent-closeout-dev-local.sh --prepare-divergence) >/dev/null
replacement_task="$(git -C "$replacement" config --get branch.ai/replacement.oca-dev-local-pending-task)"
replacement_tree="$(git -C "$replacement" write-tree)"
git -C "$replacement" merge --abort
replacement_commit="$(printf 'single-parent replacement\n' | git -C "$replacement" commit-tree "$replacement_tree" -p "$replacement_task")"
git -C "$replacement" reset --hard "$replacement_commit" >/dev/null
expect_closeout_block "$replacement" 'single-parent replacement'

start_task wrong-parent
wrong_parent="$worktrees/OpenCodeAvalonia-wrong-parent"
commit_task_change "$wrong_parent" wrong-parent-task
advance_dev wrong-parent-dev
(cd "$wrong_parent" && bash scripts/agent-closeout-dev-local.sh --prepare-divergence) >/dev/null
wrong_task="$(git -C "$wrong_parent" config --get branch.ai/wrong-parent.oca-dev-local-pending-task)"
wrong_dev="$(git -C "$wrong_parent" config --get branch.ai/wrong-parent.oca-dev-local-pending-dev)"
wrong_tree="$(git -C "$wrong_parent" write-tree)"
git -C "$wrong_parent" merge --abort
wrong_commit="$(printf 'wrong-parent-order merge\n' | git -C "$wrong_parent" commit-tree "$wrong_tree" -p "$wrong_dev" -p "$wrong_task")"
git -C "$wrong_parent" reset --hard "$wrong_commit" >/dev/null
expect_closeout_block "$wrong_parent" 'wrong-parent-order merge'

start_task unrecorded
unrecorded="$worktrees/OpenCodeAvalonia-unrecorded"
commit_task_change "$unrecorded" unrecorded-task
advance_dev unrecorded-dev
git -C "$unrecorded" merge --no-ff --no-edit dev_local >/dev/null
expect_closeout_block "$unrecorded" 'unrecorded merge incorporation'

start_task stale-preparation
stale_preparation="$worktrees/OpenCodeAvalonia-stale-preparation"
commit_task_change "$stale_preparation" stale-task
advance_dev stale-dev-one
(cd "$stale_preparation" && bash scripts/agent-closeout-dev-local.sh --prepare-divergence) >/dev/null
git -C "$stale_preparation" commit --quiet -m 'merge stale dev_local tip'
advance_dev stale-dev-two
expect_closeout_block "$stale_preparation" 'stale prepared merge after dev_local advanced again'

start_task cleanup-unknown
cleanup_unknown="$worktrees/OpenCodeAvalonia-cleanup-unknown"
(cd "$cleanup_unknown" && bash scripts/agent-closeout-dev-local.sh --validation-evidence fixture) >/dev/null
mkdir -p "$cleanup_unknown/artifacts/live-smoke"
printf 'private\n' > "$cleanup_unknown/artifacts/live-smoke/evidence.txt"
unknown="$cleanup_unknown/unknown.txt"
printf 'unknown\n' > "$unknown"
if (cd "$fixture" && bash scripts/agent-cleanup-task-worktree.sh "$cleanup_unknown" ai/cleanup-unknown) >/dev/null 2>&1; then
  printf 'Unknown cleanup artifact was not blocked.\n' >&2
  exit 1
fi
test -f "$unknown"
[ ! -e "$cleanup_unknown/artifacts/live-smoke" ]

start_task cleanup-symlink
cleanup_symlink="$worktrees/OpenCodeAvalonia-cleanup-symlink"
(cd "$cleanup_symlink" && bash scripts/agent-closeout-dev-local.sh --validation-evidence fixture) >/dev/null
external_artifacts="$test_root/external-artifacts"
mkdir -p "$external_artifacts"
printf 'keep\n' > "$external_artifacts/keep.txt"
ln -s "$external_artifacts" "$cleanup_symlink/artifacts"
if (cd "$fixture" && bash scripts/agent-cleanup-task-worktree.sh "$cleanup_symlink" ai/cleanup-symlink) >/dev/null 2>&1; then
  printf 'Symbolic-link cleanup target was not blocked.\n' >&2
  exit 1
fi
test -f "$external_artifacts/keep.txt"
test -L "$cleanup_symlink/artifacts"

start_task cleanup-live-smoke-target-link
cleanup_live_smoke_target_link="$worktrees/OpenCodeAvalonia-cleanup-live-smoke-target-link"
(cd "$cleanup_live_smoke_target_link" && bash scripts/agent-closeout-dev-local.sh --validation-evidence fixture) >/dev/null
external_live_smoke_target="$test_root/external-live-smoke-target"
mkdir -p "$external_live_smoke_target"
printf 'keep\n' > "$external_live_smoke_target/keep.txt"
mkdir -p "$cleanup_live_smoke_target_link/artifacts"
ln -s "$external_live_smoke_target" "$cleanup_live_smoke_target_link/artifacts/live-smoke"
if (cd "$fixture" && bash scripts/agent-cleanup-task-worktree.sh "$cleanup_live_smoke_target_link" ai/cleanup-live-smoke-target-link) >/dev/null 2>&1; then
  printf 'Live Smoke target symbolic link was not blocked.\n' >&2
  exit 1
fi
test -L "$cleanup_live_smoke_target_link/artifacts/live-smoke"
test -f "$external_live_smoke_target/keep.txt"
git -C "$fixture" show-ref --verify --quiet refs/heads/ai/cleanup-live-smoke-target-link

start_task cleanup-live-smoke-descendant-link
cleanup_live_smoke_descendant_link="$worktrees/OpenCodeAvalonia-cleanup-live-smoke-descendant-link"
(cd "$cleanup_live_smoke_descendant_link" && bash scripts/agent-closeout-dev-local.sh --validation-evidence fixture) >/dev/null
external_live_smoke_descendant="$test_root/external-live-smoke-descendant"
mkdir -p "$external_live_smoke_descendant"
printf 'keep\n' > "$external_live_smoke_descendant/keep.txt"
mkdir -p "$cleanup_live_smoke_descendant_link/artifacts/live-smoke/run"
printf 'private\n' > "$cleanup_live_smoke_descendant_link/artifacts/live-smoke/run/evidence.txt"
ln -s "$external_live_smoke_descendant" "$cleanup_live_smoke_descendant_link/artifacts/live-smoke/run/external"
if (cd "$fixture" && bash scripts/agent-cleanup-task-worktree.sh "$cleanup_live_smoke_descendant_link" ai/cleanup-live-smoke-descendant-link) >/dev/null 2>&1; then
  printf 'Live Smoke descendant symbolic link was not blocked.\n' >&2
  exit 1
fi
test -L "$cleanup_live_smoke_descendant_link/artifacts/live-smoke/run/external"
test -f "$cleanup_live_smoke_descendant_link/artifacts/live-smoke/run/evidence.txt"
test -f "$external_live_smoke_descendant/keep.txt"
git -C "$fixture" show-ref --verify --quiet refs/heads/ai/cleanup-live-smoke-descendant-link

start_task cleanup-nested-git
cleanup_nested_git="$worktrees/OpenCodeAvalonia-cleanup-nested-git"
(cd "$cleanup_nested_git" && bash scripts/agent-closeout-dev-local.sh --validation-evidence fixture) >/dev/null
mkdir -p "$cleanup_nested_git/coverage/nested"
git init --quiet --initial-branch=main "$cleanup_nested_git/coverage/nested"
if (cd "$fixture" && bash scripts/agent-cleanup-task-worktree.sh "$cleanup_nested_git" ai/cleanup-nested-git) >/dev/null 2>&1; then
  printf 'Nested Git cleanup content was not blocked.\n' >&2
  exit 1
fi
test -e "$cleanup_nested_git/coverage/nested/.git"

start_task cleanup-residual-rescan
cleanup_residual_rescan="$worktrees/OpenCodeAvalonia-cleanup-residual-rescan"
(cd "$cleanup_residual_rescan" && bash scripts/agent-closeout-dev-local.sh --validation-evidence fixture) >/dev/null
mkdir -p "$cleanup_residual_rescan/coverage/report"
printf 'generated\n' > "$cleanup_residual_rescan/coverage/report/original.txt"
reappear_bin="$test_root/reappear-bin"
mkdir -p "$reappear_bin"
cat > "$reappear_bin/git" <<'EOF'
#!/usr/bin/env bash
set -euo pipefail
matches=no
if [ "${1:-}" = -C ] && [ "${2:-}" = "$OCA_REAPPEAR_ROOT" ]; then
  for argument in "$@"; do
    [ "$argument" != --porcelain=v1 ] || matches=yes
  done
fi
if [ "$matches" = yes ]; then
  count=0
  [ ! -f "$OCA_REAPPEAR_COUNT" ] || read -r count < "$OCA_REAPPEAR_COUNT"
  count=$((count + 1))
  printf '%s\n' "$count" > "$OCA_REAPPEAR_COUNT"
  if [ "$count" -eq 2 ]; then
    mkdir -p "$OCA_REAPPEAR_ROOT/coverage/reappeared"
    printf 'residual\n' > "$OCA_REAPPEAR_ROOT/coverage/reappeared/residual.txt"
  fi
fi
exec "$OCA_REAL_GIT" "$@"
EOF
chmod +x "$reappear_bin/git"
if (cd "$fixture" && env \
    PATH="$reappear_bin:$PATH" \
    OCA_REAL_GIT="$(command -v git)" \
    OCA_REAPPEAR_ROOT="$cleanup_residual_rescan" \
    OCA_REAPPEAR_COUNT="$test_root/reappear-count" \
    bash scripts/agent-cleanup-task-worktree.sh "$cleanup_residual_rescan" ai/cleanup-residual-rescan) >/dev/null 2>&1; then
  printf 'Residual artifact reappearing before the source-of-truth rescan was not blocked.\n' >&2
  exit 1
fi
test -f "$cleanup_residual_rescan/coverage/reappeared/residual.txt"
git -C "$fixture" show-ref --verify --quiet refs/heads/ai/cleanup-residual-rescan

submodule_seed="$test_root/submodule-seed"
submodule_remote="$test_root/submodule-remote.git"
git init --quiet --initial-branch=main "$submodule_seed"
git -C "$submodule_seed" config user.name "Local Workflow Tests"
git -C "$submodule_seed" config user.email "workflow-tests@example.invalid"
printf 'upstream\n' > "$submodule_seed/upstream.txt"
git -C "$submodule_seed" add upstream.txt
git -C "$submodule_seed" commit --quiet -m upstream
git clone --quiet --bare "$submodule_seed" "$submodule_remote"
git -C "$fixture" -c protocol.file.allow=always submodule add --quiet "$submodule_remote" upstream/opencode
git -C "$fixture" commit --quiet -m 'add upstream fixture'

start_task cleanup-known
cleanup_known="$worktrees/OpenCodeAvalonia-cleanup-known"
git -C "$cleanup_known" -c protocol.file.allow=always submodule update --init --quiet upstream/opencode
git -C "$cleanup_known/upstream/opencode" config protocol.file.allow always
(cd "$cleanup_known" && bash scripts/agent-closeout-dev-local.sh --validation-evidence fixture) >/dev/null
mkdir -p \
  "$cleanup_known/artifacts/cache" \
  "$cleanup_known/TestResults/run" \
  "$cleanup_known/.vs/state" \
  "$cleanup_known/.idea/state" \
  "$cleanup_known/coverage/report" \
  "$cleanup_known/src/Generated/bin" \
  "$cleanup_known/src/Generated/obj" \
  "$cleanup_known/upstream/opencode/node_modules/pkg" \
  "$cleanup_known/upstream/opencode/.bun/cache" \
  "$cleanup_known/upstream/opencode/.turbo/cache" \
  "$cleanup_known/upstream/opencode/.cache/data" \
  "$cleanup_known/upstream/opencode/dist/out"
for path in \
  artifacts/cache/item TestResults/run/item .vs/state/item .idea/state/item coverage/report/item \
  src/Generated/bin/item src/Generated/obj/item upstream/opencode/node_modules/pkg/item \
  upstream/opencode/.bun/cache/item upstream/opencode/.turbo/cache/item \
  upstream/opencode/.cache/data/item upstream/opencode/dist/out/item; do
  printf 'generated\n' > "$cleanup_known/$path"
done
(cd "$fixture" && bash scripts/agent-cleanup-task-worktree.sh "$cleanup_known" ai/cleanup-known) >/dev/null
[ ! -e "$cleanup_known" ]

start_task initialized-clean
initialized_clean="$worktrees/OpenCodeAvalonia-initialized-clean"
git -C "$initialized_clean" -c protocol.file.allow=always submodule update --init --quiet upstream/opencode
git -C "$initialized_clean/upstream/opencode" config protocol.file.allow always
(cd "$initialized_clean" && bash scripts/agent-closeout-dev-local.sh --validation-evidence fixture) >/dev/null
(cd "$fixture" && bash scripts/agent-cleanup-task-worktree.sh "$initialized_clean" ai/initialized-clean) >/dev/null
[ ! -e "$initialized_clean" ]

start_task initialized-active-merge
initialized_active_merge="$worktrees/OpenCodeAvalonia-initialized-active-merge"
git -C "$initialized_active_merge" -c protocol.file.allow=always submodule update --init --quiet upstream/opencode
git -C "$initialized_active_merge/upstream/opencode" config protocol.file.allow always
(cd "$initialized_active_merge" && bash scripts/agent-closeout-dev-local.sh --validation-evidence fixture) >/dev/null
active_submodule="$initialized_active_merge/upstream/opencode"
active_tree="$(git -C "$active_submodule" rev-parse 'HEAD^{tree}')"
active_head="$(git -C "$active_submodule" rev-parse HEAD)"
active_other="$(printf 'same-tree merge fixture\n' | git -C "$active_submodule" -c user.name='Local Workflow Tests' -c user.email=workflow-tests@example.invalid commit-tree "$active_tree" -p "$active_head")"
git -C "$active_submodule" merge --quiet --no-ff --no-commit "$active_other"
[ -z "$(git -C "$active_submodule" status --short)" ]
test -f "$(git -C "$active_submodule" rev-parse --git-path MERGE_HEAD)"
mkdir -p "$initialized_active_merge/artifacts/live-smoke"
printf 'private\n' > "$initialized_active_merge/artifacts/live-smoke/evidence.txt"
if (cd "$fixture" && bash scripts/agent-cleanup-task-worktree.sh "$initialized_active_merge" ai/initialized-active-merge) >/dev/null 2>&1; then
  printf 'Clean-index initialized-submodule active merge was not blocked.\n' >&2
  exit 1
fi
test -f "$(git -C "$active_submodule" rev-parse --git-path MERGE_HEAD)"
test -f "$initialized_active_merge/artifacts/live-smoke/evidence.txt"
test -d "$initialized_active_merge/upstream/opencode"
git -C "$fixture" show-ref --verify --quiet refs/heads/ai/initialized-active-merge

start_task initialized-unrecoverable
initialized_unrecoverable="$worktrees/OpenCodeAvalonia-initialized-unrecoverable"
git -C "$initialized_unrecoverable" -c protocol.file.allow=always submodule update --init --quiet upstream/opencode
git -C "$initialized_unrecoverable/upstream/opencode" config protocol.file.allow always
git -C "$initialized_unrecoverable/upstream/opencode" switch --quiet -c avalonia/local-only
recoverable_base="$(git -C "$initialized_unrecoverable/upstream/opencode" rev-parse HEAD)"
printf 'local\n' > "$initialized_unrecoverable/upstream/opencode/local.txt"
git -C "$initialized_unrecoverable/upstream/opencode" add local.txt
git -C "$initialized_unrecoverable/upstream/opencode" -c user.name='Local Workflow Tests' -c user.email=workflow-tests@example.invalid commit --quiet -m local
git -C "$initialized_unrecoverable/upstream/opencode" checkout --quiet --detach "$recoverable_base"
if (cd "$fixture" && bash scripts/agent-cleanup-task-worktree.sh "$initialized_unrecoverable" ai/initialized-unrecoverable) >/dev/null 2>&1; then
  printf 'Unrecoverable initialized submodule branch was not blocked.\n' >&2
  exit 1
fi
test -d "$initialized_unrecoverable"
git -C "$fixture" show-ref --verify --quiet refs/heads/ai/initialized-unrecoverable

start_task cleanup-tracked-live-smoke
cleanup_tracked="$worktrees/OpenCodeAvalonia-cleanup-tracked-live-smoke"
mkdir -p "$cleanup_tracked/artifacts/live-smoke"
printf 'tracked\n' > "$cleanup_tracked/artifacts/live-smoke/evidence.txt"
git -C "$cleanup_tracked" add -f artifacts/live-smoke/evidence.txt
git -C "$cleanup_tracked" commit --quiet -m 'tracked live smoke fixture'
(cd "$cleanup_tracked" && bash scripts/agent-closeout-dev-local.sh --validation-evidence fixture) >/dev/null
if (cd "$fixture" && bash scripts/agent-cleanup-task-worktree.sh "$cleanup_tracked" ai/cleanup-tracked-live-smoke) >/dev/null 2>&1; then
  printf 'Tracked Live Smoke content was not blocked.\n' >&2
  exit 1
fi
test -f "$cleanup_tracked/artifacts/live-smoke/evidence.txt"

for script in agent-workflow-local.sh agent-start-task-worktree.sh agent-closeout-dev-local.sh agent-cleanup-task-worktree.sh; do
  if grep -Eq 'git([^\n]*[[:space:]])(push|remote[[:space:]]+(add|set-url|remove|rename)|tag[[:space:]]+-d)' "$repo_root/scripts/$script"; then
    printf 'Ordinary agent script contains a remote mutation command: %s\n' "$script" >&2
    exit 1
  fi
done

printf 'Agent-local dev_local allocation, divergence, closeout, gitlink, and cleanup checks passed.\n'
