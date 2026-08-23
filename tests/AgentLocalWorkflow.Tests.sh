#!/usr/bin/env bash
set -euo pipefail

repo_root="$(cd -- "${BASH_SOURCE[0]%/*}/.." && pwd)"
if [ "$#" -gt 1 ] || { [ "$#" -eq 1 ] && [ "$1" != --early-falsifier-only ]; }; then
  printf 'Usage: bash tests/AgentLocalWorkflow.Tests.sh [--early-falsifier-only]\n' >&2
  exit 2
fi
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

assert_failure_output() {
  local label="$1" output="$2" expected="$3" forbidden
  shift 3
  case "$output" in
    *"$expected"*) ;;
    *)
      printf 'Expected rejection diagnostic was absent for %s. Expected: %s. Output: %s\n' "$label" "$expected" "$output" >&2
      exit 1
      ;;
  esac
  for forbidden in "$@"; do
    case "$output" in
      *"$forbidden"*)
        printf 'Competing rejection diagnostic was present for %s. Forbidden: %s. Output: %s\n' "$label" "$forbidden" "$output" >&2
        exit 1
        ;;
    esac
  done
}

expect_closeout_block() {
  local root="$1" label="$2" expected="$3" output=""
  shift 3
  if output="$(cd "$root" && bash scripts/agent-closeout-dev-local.sh --validation-evidence fixture 2>&1)"; then
    printf 'Unsafe closeout was not blocked: %s\n' "$label" >&2
    exit 1
  fi
  assert_failure_output "$label" "$output" "$expected" "$@"
}

expect_cleanup_block() {
  local coordinator="$1" task_root="$2" task_branch="$3" label="$4" expected="$5" output=""
  shift 5
  if output="$(cd "$coordinator" && bash scripts/agent-cleanup-task-worktree.sh "$task_root" "$task_branch" 2>&1)"; then
    printf 'Unsafe cleanup was not blocked: %s\n' "$label" >&2
    exit 1
  fi
  assert_failure_output "$label" "$output" "$expected" "$@"
}

early_submodule_rebase_seed="$test_root/early-submodule-seed"
early_submodule_rebase_remote="$test_root/early-submodule-remote.git"
early_submodule_rebase_root="$test_root/early-submodule-root"
early_submodule_rebase_worktree="$worktrees/OpenCodeAvalonia-early-submodule-rebase"
mkdir -p "$early_submodule_rebase_seed" "$early_submodule_rebase_root/scripts"
git init --quiet --initial-branch=main "$early_submodule_rebase_seed"
git -C "$early_submodule_rebase_seed" config user.name "Local Workflow Tests"
git -C "$early_submodule_rebase_seed" config user.email "workflow-tests@example.invalid"
printf 'upstream\n' > "$early_submodule_rebase_seed/upstream.txt"
git -C "$early_submodule_rebase_seed" add upstream.txt
git -C "$early_submodule_rebase_seed" commit --quiet -m upstream
git clone --quiet --bare "$early_submodule_rebase_seed" "$early_submodule_rebase_remote"
git init --quiet --initial-branch=dev_local "$early_submodule_rebase_root"
git -C "$early_submodule_rebase_root" config user.name "Local Workflow Tests"
git -C "$early_submodule_rebase_root" config user.email "workflow-tests@example.invalid"
git -C "$early_submodule_rebase_root" config remote.origin.url "$test_root/unused-early-parent-remote.git"
git -C "$early_submodule_rebase_root" config remote.origin.fetch '+refs/heads/*:refs/remotes/origin/*'
cp "$repo_root/scripts/agent-workflow-local.sh" "$early_submodule_rebase_root/scripts/"
cp "$repo_root/scripts/agent-start-task-worktree.sh" "$early_submodule_rebase_root/scripts/"
cp "$repo_root/scripts/agent-cleanup-task-worktree.sh" "$early_submodule_rebase_root/scripts/"
printf 'artifacts/\ncoverage/\n' > "$early_submodule_rebase_root/.gitignore"
git -C "$early_submodule_rebase_root" -c protocol.file.allow=always submodule add --quiet "$early_submodule_rebase_remote" upstream/opencode
git -C "$early_submodule_rebase_root" add .
git -C "$early_submodule_rebase_root" commit --quiet -m base
(cd "$early_submodule_rebase_root" && bash scripts/agent-start-task-worktree.sh early-submodule-rebase "$worktrees") >/dev/null
git -C "$early_submodule_rebase_worktree" -c protocol.file.allow=always submodule update --init --quiet upstream/opencode
early_submodule_rebase_repo="$early_submodule_rebase_worktree/upstream/opencode"
early_submodule_rebase_base="$(git -C "$early_submodule_rebase_worktree" config --get branch.ai/early-submodule-rebase.oca-dev-local-base)"
early_submodule_rebase_verified="$(git -C "$early_submodule_rebase_worktree" config --get branch.ai/early-submodule-rebase.oca-dev-local-verified)"
early_rebase_marker="$(git -C "$early_submodule_rebase_repo" rev-parse --path-format=absolute --git-path rebase-merge)"
mkdir -p "$early_rebase_marker" "$early_submodule_rebase_worktree/artifacts/live-smoke" "$early_submodule_rebase_worktree/coverage/known"
printf 'private\n' > "$early_submodule_rebase_worktree/artifacts/live-smoke/evidence.txt"
printf 'known\n' > "$early_submodule_rebase_worktree/coverage/known/sentinel.txt"
early_gitlink="$(git -C "$early_submodule_rebase_worktree" rev-parse HEAD:upstream/opencode)"
early_cleanup_output=""
if early_cleanup_output="$(cd "$early_submodule_rebase_root" && bash scripts/agent-cleanup-task-worktree.sh "$early_submodule_rebase_worktree" ai/early-submodule-rebase 2>&1)"; then
  printf 'Clean-index initialized-submodule rebase-merge state was not blocked before destruction.\n' >&2
  exit 1
fi
case "$early_cleanup_output" in
  *"Repository has Git operation state 'rebase-merge'"*) ;;
  *)
    printf 'Initialized-submodule fixture did not reach the intended operation-state blocker: %s\n' "$early_cleanup_output" >&2
    exit 1
    ;;
esac
assert_failure_output \
  'early initialized-submodule rebase-merge' \
  "$early_cleanup_output" \
  "Repository has Git operation state 'rebase-merge'" \
  'provenance' \
  'Final upstream/opencode differs from dev_local'
test -d "$early_rebase_marker"
test -f "$early_submodule_rebase_worktree/artifacts/live-smoke/evidence.txt"
test -f "$early_submodule_rebase_worktree/coverage/known/sentinel.txt"
test -d "$early_submodule_rebase_worktree/upstream/opencode"
git -C "$early_submodule_rebase_root" worktree list --porcelain | grep -Fqx "worktree $early_submodule_rebase_worktree"
git -C "$early_submodule_rebase_root" show-ref --verify --quiet refs/heads/ai/early-submodule-rebase
[ "$early_gitlink" = "$(git -C "$early_submodule_rebase_worktree" rev-parse HEAD:upstream/opencode)" ]
[ "$early_gitlink" = "$(git -C "$early_submodule_rebase_repo" rev-parse HEAD)" ]
[ "$early_submodule_rebase_base" = "$(git -C "$early_submodule_rebase_worktree" config --get branch.ai/early-submodule-rebase.oca-dev-local-base)" ]
[ "$early_submodule_rebase_verified" = "$(git -C "$early_submodule_rebase_worktree" config --get branch.ai/early-submodule-rebase.oca-dev-local-verified)" ]
[ -z "$(git -C "$early_submodule_rebase_worktree" status --short --untracked-files=no --ignore-submodules=untracked)" ]
[ -z "$(git -C "$early_submodule_rebase_repo" status --short --untracked-files=no)" ]

start_task early-contained-changed-gitlink
early_changed_cleanup="$worktrees/OpenCodeAvalonia-early-contained-changed-gitlink"
early_changed_base="$(git -C "$early_changed_cleanup" config --get branch.ai/early-contained-changed-gitlink.oca-dev-local-base)"
early_changed_verified="$(git -C "$early_changed_cleanup" config --get branch.ai/early-contained-changed-gitlink.oca-dev-local-verified)"
mkdir -p "$early_changed_cleanup/upstream" "$early_changed_cleanup/artifacts/live-smoke" "$early_changed_cleanup/coverage/known"
git -C "$early_changed_cleanup" update-index --add --cacheinfo "160000,$early_changed_base,upstream/opencode"
git -C "$early_changed_cleanup" commit --quiet -m 'select changed cleanup gitlink'
early_changed_tip="$(git -C "$early_changed_cleanup" rev-parse HEAD)"
early_changed_gitlink="$(git -C "$early_changed_cleanup" rev-parse HEAD:upstream/opencode)"
git clone --quiet "$fixture" "$early_changed_cleanup/upstream/opencode"
git -C "$early_changed_cleanup/upstream/opencode" checkout --quiet --detach "$early_changed_gitlink"
printf 'private\n' > "$early_changed_cleanup/artifacts/live-smoke/evidence.txt"
printf 'known\n' > "$early_changed_cleanup/coverage/known/sentinel.txt"
git -C "$fixture" merge --quiet --ff-only "$early_changed_tip"
expect_cleanup_block \
  "$fixture" "$early_changed_cleanup" ai/early-contained-changed-gitlink \
  'early contained final changed gitlink' \
  'Final upstream/opencode differs from dev_local' \
  'provenance' \
  'Git operation state'
test -f "$early_changed_cleanup/artifacts/live-smoke/evidence.txt"
test -f "$early_changed_cleanup/coverage/known/sentinel.txt"
git -C "$fixture" worktree list --porcelain | grep -Fqx "worktree $early_changed_cleanup"
git -C "$fixture" show-ref --verify --quiet refs/heads/ai/early-contained-changed-gitlink
[ "$early_changed_gitlink" = "$(git -C "$early_changed_cleanup" rev-parse HEAD:upstream/opencode)" ]
[ "$early_changed_gitlink" = "$(git -C "$early_changed_cleanup/upstream/opencode" rev-parse HEAD)" ]
[ "$early_changed_base" = "$(git -C "$early_changed_cleanup" config --get branch.ai/early-contained-changed-gitlink.oca-dev-local-base)" ]
[ "$early_changed_verified" = "$(git -C "$early_changed_cleanup" config --get branch.ai/early-contained-changed-gitlink.oca-dev-local-verified)" ]
git -C "$fixture" reset --quiet --hard "$early_changed_base"
if [ "$#" -eq 1 ]; then
  printf 'Earliest falsifiers passed: operation state and direct contained changed-gitlink cleanup preserved all destructive targets.\n'
  exit 0
fi

rm -rf -- "$early_rebase_marker"

source "$repo_root/scripts/agent-workflow-local.sh"

create_operation_entry() {
  local operation_repo="$1" entry="$2" operation_path
  operation_path="$(git -C "$operation_repo" rev-parse --path-format=absolute --git-path "$entry")"
  case "$entry" in
    rebase-merge|rebase-apply|sequencer|NOTES_MERGE_WORKTREE)
      mkdir -p -- "$operation_path"
      ;;
    *)
      mkdir -p -- "${operation_path%/*}"
      printf 'fixture\n' > "$operation_path"
      ;;
  esac
  printf '%s\n' "$operation_path"
}

assert_cleanup_operation_rejected() {
  local task_root="$1" label="$2" entry="$3" output=""
  if output="$(oca_assert_cleanup_operation_state "$task_root" 2>&1)"; then
    printf 'Cleanup operation state was not rejected: %s\n' "$label" >&2
    exit 1
  fi
  assert_failure_output "$label" "$output" "Repository has Git operation state '$entry'"
}

assert_direct_operation_rejected() {
  local operation_repo="$1" label="$2" entry="$3" output=""
  if output="$(oca_assert_no_git_operation_in_progress "$operation_repo" 2>&1)"; then
    printf 'Git operation state was not rejected: %s\n' "$label" >&2
    exit 1
  fi
  assert_failure_output "$label" "$output" "Repository has Git operation state '$entry'"
}

assert_operation_entries_absent() {
  local operation_repo="$1" entry operation_path
  for entry in "${OCA_GIT_OPERATION_ENTRIES[@]}"; do
    operation_path="$(git -C "$operation_repo" rev-parse --path-format=absolute --git-path "$entry")"
    if [ -e "$operation_path" ] || [ -L "$operation_path" ]; then
      printf 'Completed Git operation retained primary entry %s in %s.\n' "$entry" "$operation_repo" >&2
      exit 1
    fi
  done
  oca_assert_no_git_operation_in_progress "$operation_repo"
}

python3 - "$repo_root" <<'PY'
import pathlib
import re
import sys

expected = [
    "MERGE_HEAD", "MERGE_AUTOSTASH", "rebase-merge", "rebase-apply",
    "CHERRY_PICK_HEAD", "sequencer", "REVERT_HEAD", "BISECT_LOG",
    "BISECT_START", "NOTES_MERGE_PARTIAL", "NOTES_MERGE_REF",
    "NOTES_MERGE_WORKTREE",
]
root = pathlib.Path(sys.argv[1])
bash = (root / "scripts/agent-workflow-local.sh").read_text(encoding="utf-8")
powershell = (root / "scripts/agent-workflow-common.ps1").read_text(encoding="utf-8")
bash_block = re.search(r"OCA_GIT_OPERATION_ENTRIES=\(\n(.*?)\n\)", bash, re.S)
ps_block = re.search(r"\$script:WorkflowGitOperationEntries = @\(\n(.*?)\n\)", powershell, re.S)
if bash_block is None or ps_block is None:
    raise SystemExit("Operation-entry source declarations were not found.")
bash_entries = [line.strip() for line in bash_block.group(1).splitlines() if line.strip()]
ps_entries = re.findall(r'"([A-Za-z0-9_-]+)"', ps_block.group(1))
if bash_entries != expected or ps_entries != expected:
    raise SystemExit(f"Bash/PowerShell operation entries differ: bash={bash_entries!r} powershell={ps_entries!r}")

def require_order(text: str, label: str, *needles: str) -> None:
    positions = [text.find(needle) for needle in needles]
    if -1 in positions or positions != sorted(positions):
        raise SystemExit(f"Destructive caller order is not guarded for {label}: {positions!r}")

bash_cleanup = (root / "scripts/agent-cleanup-task-worktree.sh").read_text(encoding="utf-8")
require_order(
    bash_cleanup,
    "Bash cleanup",
    'oca_assert_cleanup_operation_state "$task_root"',
    'oca_remove_live_smoke_evidence "$task_root"',
    'oca_remove_known_cleanup_artifacts',
    'submodule deinit -f -- upstream/opencode',
    'worktree remove "$task_root"',
    'worktree prune',
    'branch -d "$task_branch"',
)
require_order(
    bash_cleanup,
    "Bash cleanup final-gitlink gate",
    'base="$(oca_read_required_dev_local_provenance "$task_root" "$task_branch" base)"',
    'oca_assert_final_gitlink_unchanged "$task_root" "$base" "$task_tip"',
    'oca_remove_live_smoke_evidence "$task_root"',
    'oca_remove_known_cleanup_artifacts',
    'submodule deinit -f -- upstream/opencode',
    'worktree remove "$task_root"',
    'worktree prune',
    'branch -d "$task_branch"',
)
if bash_cleanup.rfind('oca_assert_cleanup_operation_state "$task_root"', 0, bash_cleanup.find('worktree remove --force')) < bash_cleanup.find('worktree remove "$task_root"'):
    raise SystemExit("Bash guarded-force removal does not reconsume operation state.")

for relative, guard, live, deinit, remove, prune, branch in [
    ("scripts/agent-merge-to-dev.ps1", 'Assert-WorkflowCleanupOperationState $TaskRoot "cleanup-operation-state"', 'Remove-WorkflowLiveSmokeEvidence $TaskRoot', 'submodule", "deinit"', 'Remove-WorkflowTaskWorktree $TaskRoot', 'worktree", "prune"', 'branch", "-d"'),
    ("scripts/agent-merge-to-dev-fastpath.ps1", 'Assert-WorkflowCleanupOperationState $TaskRoot "cleanup-operation-state"', 'Remove-WorkflowLiveSmokeEvidence $TaskRoot', 'submodule", "deinit"', 'Remove-WorkflowTaskWorktree $TaskRoot', 'worktree", "prune"', 'branch", "-d"'),
    ("scripts/agent-recover-merge-closeout.ps1", 'Assert-WorkflowCleanupOperationState $Root "recovery-operation-state"', 'Remove-WorkflowLiveSmokeEvidence $Root', 'submodule", "deinit"', 'Remove-WorkflowTaskWorktree $Root', 'worktree", "prune"', 'branch", "-d"'),
]:
    require_order((root / relative).read_text(encoding="utf-8"), relative, guard, live, deinit, remove, prune, branch)

live_start = powershell.find("function Remove-WorkflowLiveSmokeEvidence")
live_end = powershell.find("function Assert-WorkflowCleanupArtifactsSafe", live_start)
require_order(powershell[live_start:live_end], "PowerShell direct Live Smoke", "Assert-WorkflowCleanupOperationState", "[System.IO.Directory]::Delete")
remove_start = powershell.find("function Remove-WorkflowTaskWorktree")
remove_end = powershell.find("function Confirm-WorkflowProtectedRootSubmoduleAfterCleanup", remove_start)
remove_body = powershell[remove_start:remove_end]
require_order(remove_body, "PowerShell normal worktree removal", 'Assert-WorkflowCleanupOperationState $TaskRoot "cleanup-worktree-operation-state"', '"worktree", "remove", $TaskRoot')
require_order(remove_body, "PowerShell guarded-force removal", 'Assert-WorkflowCleanupOperationState $TaskRoot "cleanup-worktree-force-operation-state"', '"worktree", "remove", "--force", $TaskRoot')
outcome_start = powershell.find("function Get-WorkflowWorktreeRemovalOutcome")
outcome_end = powershell.find("function Remove-WorkflowTaskWorktree", outcome_start)
if '"worktree", "prune"' in powershell[outcome_start:outcome_end]:
    raise SystemExit("PowerShell removal-outcome inspection must not prune absent registered worktree metadata.")
recovery = (root / "scripts/agent-recover-merge-closeout.ps1").read_text(encoding="utf-8")
require_order(
    recovery,
    "PowerShell recovery explicit prune",
    '$removal = Remove-WorkflowTaskWorktree $Root $CoordinatorRoot $hadInitializedSubmodule',
    'Complete-WorkflowTaskWorktreeRemovalAttempt $removal',
    'Invoke-WorkflowGit @("worktree", "prune")',
)

powershell_tests = (root / "tests/WorkflowScripts.Tests.ps1").read_text(encoding="utf-8")
throw_invocations = re.findall(
    r'^\s+Assert-Throws\s*\{.*?\}\s+@\((.*?)\)\s+@\((.*?)\)\s+"[^"]*"',
    powershell_tests,
    re.M | re.S,
)
throw_call_count = len(re.findall(r'^\s+Assert-Throws\s*\{', powershell_tests, re.M))
if throw_call_count != 44 or len(throw_invocations) != throw_call_count:
    raise SystemExit(
        f"PowerShell expected-failure oracle coverage is incomplete: calls={throw_call_count} matched={len(throw_invocations)}"
    )
for index, (expected_source, _) in enumerate(throw_invocations, start=1):
    if len(re.findall(r'"(?:[^"`]|`.)*"', expected_source)) < 2:
        raise SystemExit(f"PowerShell expected-failure call {index} lacks stable stage/reason fragments.")
for oracle_fragment in (
    '& $Action *>&1 | ForEach-Object { $captured += $_.ToString() }',
    'Expected diagnostic fragment',
    'Competing diagnostic fragment',
):
    if oracle_fragment not in powershell_tests:
        raise SystemExit(f"PowerShell cause-sensitive oracle is missing: {oracle_fragment}")

ci = (root / ".github/workflows/ci.yml").read_text(encoding="utf-8")
if ci.count("./tests/WorkflowScripts.Tests.ps1") != 2:
    raise SystemExit("CI must route WorkflowScripts.Tests.ps1 through both retained Windows engines.")
if "run: bash tests/AgentLocalWorkflow.Tests.sh" not in ci:
    raise SystemExit("CI does not route the Linux agent-local workflow harness.")
PY

for entry in "${OCA_GIT_OPERATION_ENTRIES[@]}"; do
  parent_operation_path="$(create_operation_entry "$early_submodule_rebase_worktree" "$entry")"
  assert_cleanup_operation_rejected "$early_submodule_rebase_worktree" "linked parent $entry" "$entry"
  if [ ! -e "$parent_operation_path" ] && [ ! -L "$parent_operation_path" ]; then
    printf 'Linked-parent operation entry was not preserved: %s\n' "$entry" >&2
    exit 1
  fi
  test -f "$early_submodule_rebase_worktree/artifacts/live-smoke/evidence.txt"
  test -f "$early_submodule_rebase_worktree/coverage/known/sentinel.txt"
  test -d "$early_submodule_rebase_worktree/upstream/opencode"
  git -C "$early_submodule_rebase_root" worktree list --porcelain | grep -Fqx "worktree $early_submodule_rebase_worktree"
  git -C "$early_submodule_rebase_root" show-ref --verify --quiet refs/heads/ai/early-submodule-rebase
  [ "$early_gitlink" = "$(git -C "$early_submodule_rebase_worktree" rev-parse HEAD:upstream/opencode)" ]
  [ -z "$(git -C "$early_submodule_rebase_worktree" status --short --untracked-files=no --ignore-submodules=untracked)" ]
  [ -z "$(git -C "$early_submodule_rebase_repo" status --short --untracked-files=no)" ]
  rm -rf -- "$parent_operation_path"

  submodule_operation_path="$(create_operation_entry "$early_submodule_rebase_repo" "$entry")"
  assert_cleanup_operation_rejected "$early_submodule_rebase_worktree" "initialized submodule $entry" "$entry"
  if [ ! -e "$submodule_operation_path" ] && [ ! -L "$submodule_operation_path" ]; then
    printf 'Initialized-submodule operation entry was not preserved: %s\n' "$entry" >&2
    exit 1
  fi
  test -f "$early_submodule_rebase_worktree/artifacts/live-smoke/evidence.txt"
  test -f "$early_submodule_rebase_worktree/coverage/known/sentinel.txt"
  test -d "$early_submodule_rebase_worktree/upstream/opencode"
  git -C "$early_submodule_rebase_root" worktree list --porcelain | grep -Fqx "worktree $early_submodule_rebase_worktree"
  git -C "$early_submodule_rebase_root" show-ref --verify --quiet refs/heads/ai/early-submodule-rebase
  [ "$early_gitlink" = "$(git -C "$early_submodule_rebase_worktree" rev-parse HEAD:upstream/opencode)" ]
  [ "$early_gitlink" = "$(git -C "$early_submodule_rebase_repo" rev-parse HEAD)" ]
  [ -z "$(git -C "$early_submodule_rebase_worktree" status --short --untracked-files=no --ignore-submodules=untracked)" ]
  [ -z "$(git -C "$early_submodule_rebase_repo" status --short --untracked-files=no)" ]
  rm -rf -- "$submodule_operation_path"
done

for negative_entry in ORIG_HEAD FETCH_HEAD; do
  negative_path="$(git -C "$early_submodule_rebase_worktree" rev-parse --path-format=absolute --git-path "$negative_entry")"
  git -C "$early_submodule_rebase_worktree" rev-parse HEAD > "$negative_path"
done
negative_path="$(git -C "$early_submodule_rebase_worktree" rev-parse --path-format=absolute --git-path COMMIT_EDITMSG)"
printf 'negative control\n' > "$negative_path"
printf 'stash control\n' >> "$early_submodule_rebase_worktree/.gitignore"
git -C "$early_submodule_rebase_worktree" stash push --quiet -m operation-negative-control
git -C "$early_submodule_rebase_worktree" show-ref --verify --quiet refs/stash
oca_assert_cleanup_operation_state "$early_submodule_rebase_worktree"
test -f "$early_submodule_rebase_worktree/artifacts/live-smoke/evidence.txt"
test -f "$early_submodule_rebase_worktree/coverage/known/sentinel.txt"

parent_rebase_marker="$(create_operation_entry "$early_submodule_rebase_worktree" rebase-merge)"
expect_cleanup_block \
  "$early_submodule_rebase_root" "$early_submodule_rebase_worktree" ai/early-submodule-rebase \
  'linked-parent rebase-merge end-to-end cleanup' \
  "Repository has Git operation state 'rebase-merge'" \
  'provenance' \
  'Final upstream/opencode differs from dev_local'
test -d "$parent_rebase_marker"
test -f "$early_submodule_rebase_worktree/artifacts/live-smoke/evidence.txt"
test -f "$early_submodule_rebase_worktree/coverage/known/sentinel.txt"
git -C "$early_submodule_rebase_root" worktree list --porcelain | grep -Fqx "worktree $early_submodule_rebase_worktree"
git -C "$early_submodule_rebase_root" show-ref --verify --quiet refs/heads/ai/early-submodule-rebase
rm -rf -- "$parent_rebase_marker"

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
changed_tip="$(git -C "$changed_gitlink" rev-parse HEAD)"
changed_selected_gitlink="$(git -C "$changed_gitlink" rev-parse HEAD:upstream/opencode)"
git clone --quiet "$fixture" "$changed_gitlink/upstream/opencode"
git -C "$changed_gitlink/upstream/opencode" checkout --quiet --detach "$changed_selected_gitlink"
dev_before_gitlink_block="$(git -C "$fixture" rev-parse dev_local)"
expect_closeout_block \
  "$changed_gitlink" 'final changed gitlink closeout' \
  'Final upstream/opencode differs from dev_local' \
  'provenance' \
  'Git operation state'
[ "$(git -C "$fixture" rev-parse dev_local)" = "$dev_before_gitlink_block" ]
[ "$(git -C "$changed_gitlink" rev-parse HEAD)" = "$changed_tip" ]
[ "$(git -C "$changed_gitlink" rev-parse HEAD:upstream/opencode)" = "$changed_selected_gitlink" ]
[ "$(git -C "$changed_gitlink/upstream/opencode" rev-parse HEAD)" = "$changed_selected_gitlink" ]
git -C "$fixture" show-ref --verify --quiet refs/heads/ai/changed-gitlink
[ -z "$(git -C "$changed_gitlink" status --short --untracked-files=no --ignore-submodules=untracked)" ]
[ -z "$(git -C "$changed_gitlink/upstream/opencode" status --short --untracked-files=no)" ]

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
expect_closeout_block "$aborted_merge" 'aborted prepared merge' 'recorded exact two-parent dev_local merge is missing' 'Final upstream/opencode differs from dev_local'

start_task rebased
rebased="$worktrees/OpenCodeAvalonia-rebased"
commit_task_change "$rebased" rebase-task
advance_dev rebase-dev
(cd "$rebased" && bash scripts/agent-closeout-dev-local.sh --prepare-divergence) >/dev/null
git -C "$rebased" merge --abort
git -C "$rebased" rebase dev_local >/dev/null
expect_closeout_block "$rebased" 'rebased incorporation' 'recorded exact two-parent dev_local merge is missing' 'Final upstream/opencode differs from dev_local'

start_task squashed
squashed="$worktrees/OpenCodeAvalonia-squashed"
commit_task_change "$squashed" squash-task
advance_dev squash-dev
(cd "$squashed" && bash scripts/agent-closeout-dev-local.sh --prepare-divergence) >/dev/null
git -C "$squashed" merge --abort
git -C "$squashed" merge --squash dev_local >/dev/null
git -C "$squashed" commit --quiet -m 'squashed dev_local incorporation'
expect_closeout_block "$squashed" 'squashed incorporation' 'recorded exact two-parent dev_local merge is missing' 'Final upstream/opencode differs from dev_local'

start_task cherry-picked
cherry_picked="$worktrees/OpenCodeAvalonia-cherry-picked"
commit_task_change "$cherry_picked" cherry-task
advance_dev cherry-dev
(cd "$cherry_picked" && bash scripts/agent-closeout-dev-local.sh --prepare-divergence) >/dev/null
cherry_dev="$(git -C "$cherry_picked" config --get branch.ai/cherry-picked.oca-dev-local-pending-dev)"
git -C "$cherry_picked" merge --abort
git -C "$cherry_picked" cherry-pick "$cherry_dev" >/dev/null
expect_closeout_block "$cherry_picked" 'cherry-picked incorporation' 'recorded exact two-parent dev_local merge is missing' 'Final upstream/opencode differs from dev_local'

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
expect_closeout_block "$replacement" 'single-parent replacement' 'recorded exact two-parent dev_local merge is missing' 'Final upstream/opencode differs from dev_local'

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
expect_closeout_block "$wrong_parent" 'wrong-parent-order merge' 'recorded exact two-parent dev_local merge is missing' 'Final upstream/opencode differs from dev_local'

start_task unrecorded
unrecorded="$worktrees/OpenCodeAvalonia-unrecorded"
commit_task_change "$unrecorded" unrecorded-task
advance_dev unrecorded-dev
git -C "$unrecorded" merge --no-ff --no-edit dev_local >/dev/null
expect_closeout_block "$unrecorded" 'unrecorded merge incorporation' 'Task history incorporated a newer dev_local tip without its recorded exact two-parent merge' 'Final upstream/opencode differs from dev_local'

start_task stale-preparation
stale_preparation="$worktrees/OpenCodeAvalonia-stale-preparation"
commit_task_change "$stale_preparation" stale-task
advance_dev stale-dev-one
(cd "$stale_preparation" && bash scripts/agent-closeout-dev-local.sh --prepare-divergence) >/dev/null
git -C "$stale_preparation" commit --quiet -m 'merge stale dev_local tip'
advance_dev stale-dev-two
expect_closeout_block "$stale_preparation" 'stale prepared merge after dev_local advanced again' 'Task branch diverged from dev_local' 'Final upstream/opencode differs from dev_local'

start_task cleanup-unknown
cleanup_unknown="$worktrees/OpenCodeAvalonia-cleanup-unknown"
(cd "$cleanup_unknown" && bash scripts/agent-closeout-dev-local.sh --validation-evidence fixture) >/dev/null
mkdir -p "$cleanup_unknown/artifacts/live-smoke"
printf 'private\n' > "$cleanup_unknown/artifacts/live-smoke/evidence.txt"
unknown="$cleanup_unknown/unknown.txt"
printf 'unknown\n' > "$unknown"
expect_cleanup_block \
  "$fixture" "$cleanup_unknown" ai/cleanup-unknown \
  'unknown cleanup artifact' \
  'Unknown untracked or ignored artifacts' \
  'Final upstream/opencode differs from dev_local' \
  'Git operation state'
test -f "$unknown"
[ ! -e "$cleanup_unknown/artifacts/live-smoke" ]

start_task cleanup-symlink
cleanup_symlink="$worktrees/OpenCodeAvalonia-cleanup-symlink"
(cd "$cleanup_symlink" && bash scripts/agent-closeout-dev-local.sh --validation-evidence fixture) >/dev/null
external_artifacts="$test_root/external-artifacts"
mkdir -p "$external_artifacts"
printf 'keep\n' > "$external_artifacts/keep.txt"
ln -s "$external_artifacts" "$cleanup_symlink/artifacts"
expect_cleanup_block \
  "$fixture" "$cleanup_symlink" ai/cleanup-symlink \
  'symbolic-link cleanup target' \
  'Symbolic-link cleanup target blocks deletion of artifacts' \
  'Unknown untracked or ignored artifacts' \
  'Final upstream/opencode differs from dev_local'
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
expect_cleanup_block \
  "$fixture" "$cleanup_live_smoke_target_link" ai/cleanup-live-smoke-target-link \
  'Live Smoke target symbolic link' \
  'artifacts/live-smoke is a symbolic link' \
  'Unknown untracked or ignored artifacts' \
  'Final upstream/opencode differs from dev_local'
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
expect_cleanup_block \
  "$fixture" "$cleanup_live_smoke_descendant_link" ai/cleanup-live-smoke-descendant-link \
  'Live Smoke descendant symbolic link' \
  'A symbolic link below artifacts/live-smoke blocks Live Smoke cleanup' \
  'Unknown untracked or ignored artifacts' \
  'Final upstream/opencode differs from dev_local'
test -L "$cleanup_live_smoke_descendant_link/artifacts/live-smoke/run/external"
test -f "$cleanup_live_smoke_descendant_link/artifacts/live-smoke/run/evidence.txt"
test -f "$external_live_smoke_descendant/keep.txt"
git -C "$fixture" show-ref --verify --quiet refs/heads/ai/cleanup-live-smoke-descendant-link

start_task cleanup-nested-git
cleanup_nested_git="$worktrees/OpenCodeAvalonia-cleanup-nested-git"
(cd "$cleanup_nested_git" && bash scripts/agent-closeout-dev-local.sh --validation-evidence fixture) >/dev/null
mkdir -p "$cleanup_nested_git/coverage/nested"
git init --quiet --initial-branch=main "$cleanup_nested_git/coverage/nested"
expect_cleanup_block \
  "$fixture" "$cleanup_nested_git" ai/cleanup-nested-git \
  'nested Git cleanup content' \
  'Nested Git metadata blocks cleanup of coverage' \
  'Unknown untracked or ignored artifacts' \
  'Final upstream/opencode differs from dev_local'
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
residual_rescan_output=""
if residual_rescan_output="$(cd "$fixture" && env \
    PATH="$reappear_bin:$PATH" \
    OCA_REAL_GIT="$(command -v git)" \
    OCA_REAPPEAR_ROOT="$cleanup_residual_rescan" \
    OCA_REAPPEAR_COUNT="$test_root/reappear-count" \
    bash scripts/agent-cleanup-task-worktree.sh "$cleanup_residual_rescan" ai/cleanup-residual-rescan 2>&1)"; then
  printf 'Residual artifact reappearing before the source-of-truth rescan was not blocked.\n' >&2
  exit 1
fi
assert_failure_output \
  'residual artifact source-of-truth rescan' \
  "$residual_rescan_output" \
  'Known cleanup artifacts remain after exact-path deletion and rescan' \
  'Final upstream/opencode differs from dev_local' \
  'Git operation state'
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
expect_cleanup_block \
  "$fixture" "$initialized_active_merge" ai/initialized-active-merge \
  'clean-index initialized-submodule active merge' \
  "Repository has Git operation state 'MERGE_HEAD'" \
  'provenance' \
  'Final upstream/opencode differs from dev_local'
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
expect_cleanup_block \
  "$fixture" "$initialized_unrecoverable" ai/initialized-unrecoverable \
  'unrecoverable initialized submodule branch' \
  'Local upstream branch avalonia/local-only is not recoverable from freshly fetched remote heads' \
  'Git operation state' \
  'Final upstream/opencode differs from dev_local'
test -d "$initialized_unrecoverable"
git -C "$fixture" show-ref --verify --quiet refs/heads/ai/initialized-unrecoverable

start_task cleanup-gitlink-restored
cleanup_gitlink_restored="$worktrees/OpenCodeAvalonia-cleanup-gitlink-restored"
cleanup_gitlink_base="$(git -C "$cleanup_gitlink_restored" rev-parse HEAD:upstream/opencode)"
git -C "$cleanup_gitlink_restored" update-index --cacheinfo "160000,$first_tip,upstream/opencode"
git -C "$cleanup_gitlink_restored" commit --quiet -m 'temporary cleanup gitlink change'
git -C "$cleanup_gitlink_restored" update-index --cacheinfo "160000,$cleanup_gitlink_base,upstream/opencode"
git -C "$cleanup_gitlink_restored" commit --quiet -m 'restore cleanup gitlink endpoint'
(cd "$cleanup_gitlink_restored" && bash scripts/agent-closeout-dev-local.sh --validation-evidence fixture) >/dev/null
(cd "$fixture" && bash scripts/agent-cleanup-task-worktree.sh "$cleanup_gitlink_restored" ai/cleanup-gitlink-restored) >/dev/null
[ ! -e "$cleanup_gitlink_restored" ]

start_task cleanup-missing-base
cleanup_missing_base="$worktrees/OpenCodeAvalonia-cleanup-missing-base"
(cd "$cleanup_missing_base" && bash scripts/agent-closeout-dev-local.sh --validation-evidence fixture) >/dev/null
mkdir -p "$cleanup_missing_base/artifacts/live-smoke"
printf 'private\n' > "$cleanup_missing_base/artifacts/live-smoke/evidence.txt"
git -C "$cleanup_missing_base" config --unset-all branch.ai/cleanup-missing-base.oca-dev-local-base
expect_cleanup_block \
  "$fixture" "$cleanup_missing_base" ai/cleanup-missing-base \
  'missing allocation-base provenance' \
  'Missing or ambiguous base dev_local merge provenance' \
  'Final upstream/opencode differs from dev_local' \
  'Git operation state'
test -f "$cleanup_missing_base/artifacts/live-smoke/evidence.txt"
git -C "$fixture" worktree list --porcelain | grep -Fqx "worktree $cleanup_missing_base"
git -C "$fixture" show-ref --verify --quiet refs/heads/ai/cleanup-missing-base

start_task cleanup-invalid-base
cleanup_invalid_base="$worktrees/OpenCodeAvalonia-cleanup-invalid-base"
(cd "$cleanup_invalid_base" && bash scripts/agent-closeout-dev-local.sh --validation-evidence fixture) >/dev/null
mkdir -p "$cleanup_invalid_base/coverage/known"
printf 'known\n' > "$cleanup_invalid_base/coverage/known/sentinel.txt"
git -C "$cleanup_invalid_base" config branch.ai/cleanup-invalid-base.oca-dev-local-base not-an-exact-commit
expect_cleanup_block \
  "$fixture" "$cleanup_invalid_base" ai/cleanup-invalid-base \
  'invalid allocation-base provenance' \
  'Recorded task base does not name a retained commit' \
  'Final upstream/opencode differs from dev_local' \
  'Git operation state'
test -f "$cleanup_invalid_base/coverage/known/sentinel.txt"
git -C "$fixture" worktree list --porcelain | grep -Fqx "worktree $cleanup_invalid_base"
git -C "$fixture" show-ref --verify --quiet refs/heads/ai/cleanup-invalid-base

start_task cleanup-tracked-live-smoke
cleanup_tracked="$worktrees/OpenCodeAvalonia-cleanup-tracked-live-smoke"
mkdir -p "$cleanup_tracked/artifacts/live-smoke"
printf 'tracked\n' > "$cleanup_tracked/artifacts/live-smoke/evidence.txt"
git -C "$cleanup_tracked" add -f artifacts/live-smoke/evidence.txt
git -C "$cleanup_tracked" commit --quiet -m 'tracked live smoke fixture'
(cd "$cleanup_tracked" && bash scripts/agent-closeout-dev-local.sh --validation-evidence fixture) >/dev/null
expect_cleanup_block \
  "$fixture" "$cleanup_tracked" ai/cleanup-tracked-live-smoke \
  'tracked Live Smoke content' \
  'artifacts/live-smoke is not ignored; refusing automatic deletion' \
  'Final upstream/opencode differs from dev_local' \
  'Git operation state'
test -f "$cleanup_tracked/artifacts/live-smoke/evidence.txt"
git -C "$fixture" rm --quiet artifacts/live-smoke/evidence.txt
git -C "$fixture" commit --quiet -m 'restore untracked Live Smoke fixture state'

start_task cleanup-contained-changed-gitlink
cleanup_contained_changed="$worktrees/OpenCodeAvalonia-cleanup-contained-changed-gitlink"
git -C "$cleanup_contained_changed" -c protocol.file.allow=always submodule update --init --quiet upstream/opencode
cleanup_contained_submodule="$cleanup_contained_changed/upstream/opencode"
git -C "$cleanup_contained_submodule" switch --quiet -c avalonia/cleanup-contained-changed
printf 'local\n' > "$cleanup_contained_submodule/local.txt"
git -C "$cleanup_contained_submodule" add local.txt
git -C "$cleanup_contained_submodule" -c user.name='Local Workflow Tests' -c user.email=workflow-tests@example.invalid commit --quiet -m local
git -C "$cleanup_contained_changed" add upstream/opencode
git -C "$cleanup_contained_changed" commit --quiet -m 'select final changed cleanup gitlink'
cleanup_contained_tip="$(git -C "$cleanup_contained_changed" rev-parse HEAD)"
cleanup_contained_gitlink="$(git -C "$cleanup_contained_changed" rev-parse HEAD:upstream/opencode)"
cleanup_contained_base="$(git -C "$cleanup_contained_changed" config --get branch.ai/cleanup-contained-changed-gitlink.oca-dev-local-base)"
cleanup_contained_verified="$(git -C "$cleanup_contained_changed" config --get branch.ai/cleanup-contained-changed-gitlink.oca-dev-local-verified)"
mkdir -p "$cleanup_contained_changed/coverage/known"
printf 'known\n' > "$cleanup_contained_changed/coverage/known/sentinel.txt"
mkdir -p "$cleanup_contained_changed/artifacts/live-smoke"
printf 'private\n' > "$cleanup_contained_changed/artifacts/live-smoke/evidence.txt"
git -C "$fixture" merge --quiet --ff-only "$cleanup_contained_tip"
git -C "$fixture/upstream/opencode" fetch --quiet "$cleanup_contained_submodule" "$cleanup_contained_gitlink"
git -C "$fixture/upstream/opencode" checkout --quiet --detach "$cleanup_contained_gitlink"
expect_cleanup_block \
  "$fixture" "$cleanup_contained_changed" ai/cleanup-contained-changed-gitlink \
  'contained final changed gitlink with initialized submodule' \
  'Final upstream/opencode differs from dev_local' \
  'provenance' \
  'Git operation state'
test -f "$cleanup_contained_changed/artifacts/live-smoke/evidence.txt"
test -f "$cleanup_contained_changed/coverage/known/sentinel.txt"
test -e "$cleanup_contained_submodule/.git"
git -C "$fixture" worktree list --porcelain | grep -Fqx "worktree $cleanup_contained_changed"
git -C "$fixture" show-ref --verify --quiet refs/heads/ai/cleanup-contained-changed-gitlink
[ "$cleanup_contained_gitlink" = "$(git -C "$cleanup_contained_changed" rev-parse HEAD:upstream/opencode)" ]
[ "$cleanup_contained_gitlink" = "$(git -C "$cleanup_contained_submodule" rev-parse HEAD)" ]
[ "$cleanup_contained_gitlink" = "$(git -C "$fixture" rev-parse HEAD:upstream/opencode)" ]
[ "$cleanup_contained_gitlink" = "$(git -C "$fixture/upstream/opencode" rev-parse HEAD)" ]
[ "$cleanup_contained_base" = "$(git -C "$cleanup_contained_changed" config --get branch.ai/cleanup-contained-changed-gitlink.oca-dev-local-base)" ]
[ "$cleanup_contained_verified" = "$(git -C "$cleanup_contained_changed" config --get branch.ai/cleanup-contained-changed-gitlink.oca-dev-local-verified)" ]
[ -z "$(git -C "$cleanup_contained_changed" status --short --untracked-files=no --ignore-submodules=untracked)" ]
[ -z "$(git -C "$cleanup_contained_submodule" status --short --untracked-files=no)" ]
[ -z "$(git -C "$fixture" status --short --untracked-files=no --ignore-submodules=untracked)" ]
[ -z "$(git -C "$cleanup_contained_submodule" for-each-ref --format='%(refname)' refs/agent-workflow/origin-heads)" ]

new_lifecycle_repo() {
  local name="$1"
  lifecycle_repo="$test_root/lifecycle-$name"
  mkdir -p "$lifecycle_repo"
  git init --quiet --initial-branch=main "$lifecycle_repo"
  git -C "$lifecycle_repo" config user.name "Local Workflow Tests"
  git -C "$lifecycle_repo" config user.email "workflow-tests@example.invalid"
  printf 'base\n' > "$lifecycle_repo/state.txt"
  git -C "$lifecycle_repo" add state.txt
  git -C "$lifecycle_repo" commit --quiet -m base
}

for lifecycle_action in commit abort quit; do
  new_lifecycle_repo "merge-$lifecycle_action"
  lifecycle_head="$(git -C "$lifecycle_repo" rev-parse HEAD)"
  lifecycle_tree="$(git -C "$lifecycle_repo" rev-parse 'HEAD^{tree}')"
  lifecycle_other="$(printf 'same-tree merge %s\n' "$lifecycle_action" | git -C "$lifecycle_repo" commit-tree "$lifecycle_tree" -p "$lifecycle_head")"
  git -C "$lifecycle_repo" merge --quiet --no-ff --no-commit "$lifecycle_other"
  assert_direct_operation_rejected "$lifecycle_repo" "real merge $lifecycle_action" MERGE_HEAD
  case "$lifecycle_action" in
    commit) git -C "$lifecycle_repo" commit --quiet -m 'complete merge' ;;
    abort) git -C "$lifecycle_repo" merge --abort ;;
    quit) git -C "$lifecycle_repo" merge --quit ;;
  esac
  assert_operation_entries_absent "$lifecycle_repo"
done

for lifecycle_action in continue abort quit; do
  new_lifecycle_repo "rebase-$lifecycle_action"
  lifecycle_base="$(git -C "$lifecycle_repo" rev-parse HEAD)"
  printf 'second\n' > "$lifecycle_repo/second.txt"
  git -C "$lifecycle_repo" add second.txt
  git -C "$lifecycle_repo" commit --quiet -m second
  if git -C "$lifecycle_repo" rebase --force-rebase --exec false "$lifecycle_base" >/dev/null 2>&1; then
    printf 'Real rebase fixture unexpectedly completed before %s control.\n' "$lifecycle_action" >&2
    exit 1
  fi
  test -d "$(git -C "$lifecycle_repo" rev-parse --path-format=absolute --git-path rebase-merge)"
  assert_direct_operation_rejected "$lifecycle_repo" "real rebase $lifecycle_action" rebase-merge
  git -C "$lifecycle_repo" rebase --"$lifecycle_action" >/dev/null
  assert_operation_entries_absent "$lifecycle_repo"
done

prepare_am_lifecycle() {
  local name="$1"
  new_lifecycle_repo "$name"
  lifecycle_base="$(git -C "$lifecycle_repo" rev-parse HEAD)"
  git -C "$lifecycle_repo" switch --quiet -c patch
  printf 'patch\n' > "$lifecycle_repo/state.txt"
  git -C "$lifecycle_repo" add state.txt
  git -C "$lifecycle_repo" commit --quiet -m patch
  lifecycle_patch="$test_root/$name.patch"
  git -C "$lifecycle_repo" format-patch --quiet -1 --stdout HEAD > "$lifecycle_patch"
  git -C "$lifecycle_repo" switch --quiet main
  printf 'target\n' > "$lifecycle_repo/state.txt"
  git -C "$lifecycle_repo" add state.txt
  git -C "$lifecycle_repo" commit --quiet -m target
  if git -C "$lifecycle_repo" am "$lifecycle_patch" >/dev/null 2>&1; then
    printf 'Real git-am fixture unexpectedly completed.\n' >&2
    exit 1
  fi
}

for lifecycle_action in continue abort quit; do
  prepare_am_lifecycle "am-$lifecycle_action"
  test -d "$(git -C "$lifecycle_repo" rev-parse --path-format=absolute --git-path rebase-apply)"
  assert_direct_operation_rejected "$lifecycle_repo" "real git am $lifecycle_action" rebase-apply
  if [ "$lifecycle_action" = continue ]; then
    printf 'resolved\n' > "$lifecycle_repo/state.txt"
    git -C "$lifecycle_repo" add state.txt
  fi
  git -C "$lifecycle_repo" am --"$lifecycle_action" >/dev/null
  assert_operation_entries_absent "$lifecycle_repo"
done

prepare_cherry_pick_lifecycle() {
  local name="$1"
  new_lifecycle_repo "$name"
  git -C "$lifecycle_repo" switch --quiet -c source
  printf 'source\n' > "$lifecycle_repo/state.txt"
  git -C "$lifecycle_repo" add state.txt
  git -C "$lifecycle_repo" commit --quiet -m source
  lifecycle_source="$(git -C "$lifecycle_repo" rev-parse HEAD)"
  git -C "$lifecycle_repo" switch --quiet main
  printf 'target\n' > "$lifecycle_repo/state.txt"
  git -C "$lifecycle_repo" add state.txt
  git -C "$lifecycle_repo" commit --quiet -m target
  if git -C "$lifecycle_repo" cherry-pick "$lifecycle_source" >/dev/null 2>&1; then
    printf 'Real cherry-pick fixture unexpectedly completed.\n' >&2
    exit 1
  fi
}

for lifecycle_action in continue abort quit; do
  prepare_cherry_pick_lifecycle "cherry-pick-$lifecycle_action"
  assert_direct_operation_rejected "$lifecycle_repo" "real cherry-pick $lifecycle_action" CHERRY_PICK_HEAD
  if [ "$lifecycle_action" = continue ]; then
    printf 'resolved\n' > "$lifecycle_repo/state.txt"
    git -C "$lifecycle_repo" add state.txt
  fi
  git -C "$lifecycle_repo" cherry-pick --"$lifecycle_action" >/dev/null
  assert_operation_entries_absent "$lifecycle_repo"
done

prepare_revert_lifecycle() {
  local name="$1"
  new_lifecycle_repo "$name"
  printf 'revert-me\n' > "$lifecycle_repo/state.txt"
  git -C "$lifecycle_repo" add state.txt
  git -C "$lifecycle_repo" commit --quiet -m revert-me
  lifecycle_revert="$(git -C "$lifecycle_repo" rev-parse HEAD)"
  printf 'later\n' > "$lifecycle_repo/state.txt"
  git -C "$lifecycle_repo" add state.txt
  git -C "$lifecycle_repo" commit --quiet -m later
  if git -C "$lifecycle_repo" revert "$lifecycle_revert" >/dev/null 2>&1; then
    printf 'Real revert fixture unexpectedly completed.\n' >&2
    exit 1
  fi
}

for lifecycle_action in continue abort quit; do
  prepare_revert_lifecycle "revert-$lifecycle_action"
  assert_direct_operation_rejected "$lifecycle_repo" "real revert $lifecycle_action" REVERT_HEAD
  if [ "$lifecycle_action" = continue ]; then
    printf 'resolved\n' > "$lifecycle_repo/state.txt"
    git -C "$lifecycle_repo" add state.txt
  fi
  git -C "$lifecycle_repo" revert --"$lifecycle_action" >/dev/null
  assert_operation_entries_absent "$lifecycle_repo"
done

new_lifecycle_repo bisect-reset
lifecycle_good="$(git -C "$lifecycle_repo" rev-parse HEAD)"
printf 'bad\n' > "$lifecycle_repo/bad.txt"
git -C "$lifecycle_repo" add bad.txt
git -C "$lifecycle_repo" commit --quiet -m bad
git -C "$lifecycle_repo" bisect start HEAD "$lifecycle_good" >/dev/null
assert_direct_operation_rejected "$lifecycle_repo" "real bisect reset" BISECT_LOG
git -C "$lifecycle_repo" bisect reset >/dev/null
assert_operation_entries_absent "$lifecycle_repo"

for lifecycle_action in commit abort; do
  new_lifecycle_repo "notes-merge-$lifecycle_action"
  git -C "$lifecycle_repo" notes --ref=local add -m local HEAD
  git -C "$lifecycle_repo" notes --ref=remote add -m remote HEAD
  if git -C "$lifecycle_repo" notes --ref=local merge refs/notes/remote >/dev/null 2>&1; then
    printf 'Real notes-merge fixture unexpectedly completed.\n' >&2
    exit 1
  fi
  assert_direct_operation_rejected "$lifecycle_repo" "real notes merge $lifecycle_action" NOTES_MERGE_PARTIAL
  if [ "$lifecycle_action" = commit ]; then
    notes_worktree="$(git -C "$lifecycle_repo" rev-parse --path-format=absolute --git-path NOTES_MERGE_WORKTREE)"
    notes_object="$(git -C "$lifecycle_repo" rev-parse HEAD)"
    printf 'resolved\n' > "$notes_worktree/$notes_object"
    git -C "$lifecycle_repo" notes --ref=local merge --commit >/dev/null
  else
    git -C "$lifecycle_repo" notes --ref=local merge --abort >/dev/null
    notes_worktree="$(git -C "$lifecycle_repo" rev-parse --path-format=absolute --git-path NOTES_MERGE_WORKTREE)"
  fi
  assert_direct_operation_rejected "$lifecycle_repo" "Git 2.43 retained notes worktree after $lifecycle_action" NOTES_MERGE_WORKTREE
  rmdir -- "$notes_worktree"
  assert_operation_entries_absent "$lifecycle_repo"
done

for script in agent-workflow-local.sh agent-start-task-worktree.sh agent-closeout-dev-local.sh agent-cleanup-task-worktree.sh; do
  if grep -Eq 'git([^\n]*[[:space:]])(push|remote[[:space:]]+(add|set-url|remove|rename)|tag[[:space:]]+-d)' "$repo_root/scripts/$script"; then
    printf 'Ordinary agent script contains a remote mutation command: %s\n' "$script" >&2
    exit 1
  fi
done

printf 'Agent-local workflow checks passed, including 24 exact operation-entry role cases, 18 real lifecycle controls, 4 negative controls, and parent/submodule destructive-caller preservation.\n'
