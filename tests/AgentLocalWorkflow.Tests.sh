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
printf 'artifacts/\nTestResults/\n.vs/\n.idea/\ncoverage/\n**/bin/\n**/obj/\nupstream/opencode/node_modules/\n' > "$fixture/.gitignore"
git -C "$fixture" add .
git -C "$fixture" commit --quiet -m base

start_task() {
  local slug="$1"
  (cd "$fixture" && bash scripts/agent-start-task-worktree.sh "$slug" "$worktrees") >/dev/null
  git -C "$worktrees/OpenCodeAvalonia-$slug" config user.name "Local Workflow Tests"
  git -C "$worktrees/OpenCodeAvalonia-$slug" config user.email "workflow-tests@example.invalid"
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
printf 'task\n' > "$divergence/task.txt"
git -C "$divergence" add task.txt
git -C "$divergence" commit --quiet -m task
printf 'dev\n' > "$fixture/dev.txt"
git -C "$fixture" add dev.txt
git -C "$fixture" commit --quiet -m dev
(cd "$divergence" && bash scripts/agent-closeout-dev-local.sh --prepare-divergence) >/dev/null
test -f "$(git -C "$divergence" rev-parse --git-path MERGE_HEAD)"
git -C "$divergence" commit --quiet -m 'merge dev_local into task'
[ "$(git -C "$divergence" rev-list --parents -n 1 HEAD | wc -w)" -eq 3 ]
(cd "$divergence" && bash scripts/agent-closeout-dev-local.sh --validation-evidence fixture) >/dev/null

start_task cleanup-known
cleanup_known="$worktrees/OpenCodeAvalonia-cleanup-known"
(cd "$cleanup_known" && bash scripts/agent-closeout-dev-local.sh --validation-evidence fixture) >/dev/null
mkdir -p "$cleanup_known/artifacts/live-smoke" "$cleanup_known/src/Generated/bin"
printf 'private\n' > "$cleanup_known/artifacts/live-smoke/evidence.txt"
printf 'generated\n' > "$cleanup_known/src/Generated/bin/output.txt"
unknown="$cleanup_known/unknown.txt"
printf 'unknown\n' > "$unknown"
if (cd "$fixture" && bash scripts/agent-cleanup-task-worktree.sh "$cleanup_known" ai/cleanup-known) >/dev/null 2>&1; then
  printf 'Unknown cleanup artifact was not blocked.\n' >&2
  exit 1
fi
test -f "$unknown"
[ ! -e "$cleanup_known/artifacts/live-smoke" ]
rm "$unknown"
(cd "$fixture" && bash scripts/agent-cleanup-task-worktree.sh "$cleanup_known" ai/cleanup-known) >/dev/null
[ ! -e "$cleanup_known" ]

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

start_task initialized-clean
initialized_clean="$worktrees/OpenCodeAvalonia-initialized-clean"
git -C "$initialized_clean" -c protocol.file.allow=always submodule update --init --quiet upstream/opencode
git -C "$initialized_clean/upstream/opencode" config protocol.file.allow always
(cd "$initialized_clean" && bash scripts/agent-closeout-dev-local.sh --validation-evidence fixture) >/dev/null
(cd "$fixture" && bash scripts/agent-cleanup-task-worktree.sh "$initialized_clean" ai/initialized-clean) >/dev/null
[ ! -e "$initialized_clean" ]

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

for script in agent-workflow-local.sh agent-start-task-worktree.sh agent-closeout-dev-local.sh agent-cleanup-task-worktree.sh; do
  if grep -Eq 'git([^\n]*[[:space:]])(push|remote[[:space:]]+(add|set-url|remove|rename)|tag[[:space:]]+-d)' "$repo_root/scripts/$script"; then
    printf 'Ordinary agent script contains a remote mutation command: %s\n' "$script" >&2
    exit 1
  fi
done

printf 'Agent-local dev_local allocation, divergence, closeout, gitlink, and cleanup checks passed.\n'
