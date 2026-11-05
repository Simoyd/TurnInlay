#!/usr/bin/env bash
set -euo pipefail

repo_root="$(cd -- "${BASH_SOURCE[0]%/*}/.." && pwd)"
source "$repo_root/scripts/agent-workflow-local.sh"
test_root="$(mktemp -d)"
trap 'rm -rf -- "$test_root"' EXIT

fail() { printf 'Cleanup readiness test failed: %s\n' "$1" >&2; exit 1; }
expect_failure() {
  local expected="$1" output
  shift
  if output="$("$@" 2>&1)"; then fail "expected rejection: $expected"; fi
  [[ "$output" == *"$expected"* ]] || fail "wrong rejection: $output"
}

# Exercise the production collector, not a substitute classification loop. Any
# command substitution around owner derivation changes BASHPID and fails here.
eval "$(declare -f oca_cleanup_artifact_owner_relative | sed '1s/oca_cleanup_artifact_owner_relative/original_owner/')"
collector_pid="$BASHPID"
oca_cleanup_artifact_owner_relative() {
  [ "$BASHPID" = "$collector_pid" ] || oca_fail 'per-leaf subshell'
  original_owner "$@"
}
git() { printf '!! artifacts/deep/leaf\0!! src/space * : -/bin/output\0?? unknown/suffix\0!! artifacts/again\0'; }
oca_reset_cleanup_artifact_state
oca_collect_cleanup_artifacts "$test_root" parent '' yes
[ "${#OCA_KNOWN_ARTIFACTS[@]}" -eq 2 ] || fail 'owner dedup'
[ "${OCA_KNOWN_ARTIFACT_PATHS[1]}" = 'src/space * : -/bin' ] || fail 'literal ownership'
[ "${OCA_UNKNOWN_ARTIFACT_PATHS[0]}" = unknown/suffix ] || fail 'unknown suffix lost'
unset -f git

for prefix in 'plain' 'with spaces' 'glob[*]?' ':literal' '-dash' $'line\nbreak' $'trailing\n'; do
  owner='unset'
  oca_cleanup_artifact_owner_relative "$prefix/bin/file" "$prefix/bin/file" owner
  [ "$owner" = "$prefix/bin" ] || fail 'slash decomposition changed bytes'
  oca_cleanup_artifact_owner_relative "upstream/opencode/$prefix/node_modules/pkg/file" "$prefix/node_modules/pkg/file" owner
  [ "$owner" = "$prefix/node_modules" ] || fail 'upstream owner changed bytes'
done

# The mock above was removed; this call deliberately reaches native Git.
# shellcheck disable=SC2218
command git init --quiet "$test_root/repo"
mkdir -p "$test_root/repo/actual/bin"
printf data > "$test_root/repo/actual/bin/output"
ln -s actual "$test_root/repo/"$'line\nbreak'
expect_failure 'Symbolic-link traversal' bash -c '
  source "$1"
  oca_assert_known_cleanup_artifact_safe "$2" "$3/bin" "$3/bin" "??"
' _ "$repo_root/scripts/agent-workflow-local.sh" "$test_root/repo" $'line\nbreak'

# Large complete NUL input, then an unknown suffix, then failed producer after
# the same known prefix. No wall-clock threshold: BASHPID is the causal proof.
python3 - "$test_root/inventory" <<'PY'
import sys
with open(sys.argv[1], 'wb') as f:
    for i in range(100000):
        f.write(f'!! artifacts/opencode-sidecars/workspace/node_modules/package-{i}/dist/file.js\0'.encode())
    f.write(b'?? unknown/last\0')
PY
git() { cat "$test_root/inventory"; }
oca_reset_cleanup_artifact_state
started=$SECONDS
oca_collect_cleanup_artifacts "$test_root" parent '' yes
[ "${#OCA_KNOWN_ARTIFACTS[@]}" -eq 1 ] || fail 'large owner collapse'
[ "${#OCA_UNKNOWN_ARTIFACT_PATHS[@]}" -eq 1 ] || fail 'large unknown preservation'
printf '100000-record production collector passed in %ss.\n' "$((SECONDS-started))"
expect_failure 'partial output was rejected' bash -c '
  source "$1"
  fixture_inventory="$2"
  git() { cat "$fixture_inventory" || exit; return 73; }
  oca_reset_cleanup_artifact_state
  oca_collect_cleanup_artifacts "$3" parent "" yes
' _ "$repo_root/scripts/agent-workflow-local.sh" "$test_root/inventory" "$test_root"
unset -f git
expect_failure 'incomplete NUL record' bash -c '
  source "$1"
  git() { printf "!! artifacts/complete\0?? incomplete"; }
  oca_reset_cleanup_artifact_state
  oca_collect_cleanup_artifacts "$2" parent "" yes
' _ "$repo_root/scripts/agent-workflow-local.sh" "$test_root"

for fail_at in 0 1; do
  expect_failure 'reader failure' bash -c '
    source "$1"
    failure_at="$3"; reads=0
    git() { printf "!! artifacts/known\\0?? unknown/suffix\\0"; }
    read() {
      if [ "$reads" -eq "$failure_at" ]; then entry=""; return 1; fi
      reads=$((reads+1))
      builtin read "$@"
    }
    oca_reset_cleanup_artifact_state
    oca_collect_cleanup_artifacts "$2" parent "" yes
    echo unsafe-reader-success
  ' _ "$repo_root/scripts/agent-workflow-local.sh" "$test_root" "$fail_at"
done
git() { :; }
oca_reset_cleanup_artifact_state
oca_collect_cleanup_artifacts "$test_root" parent '' yes
[ "${#OCA_KNOWN_ARTIFACTS[@]}" -eq 0 ] || fail 'empty inventory acquired an owner'
unset -f git
printf 'Cleanup owner/inventory falsifiers passed.\n'

# These two actual test projects own VSTest output; this is not permission to
# delete arbitrary nested directories named TestResults.
for project in Runtime Controls; do
  trx_owner="tests/OpenCodeAvalonia.$project.Tests/TestResults"
  oca_is_known_disposable_artifact "$trx_owner/result.trx" '!!' || fail "$project VSTest owner rejected"
  if oca_is_known_disposable_artifact "$trx_owner/result.trx" '??'; then fail "unignored $project VSTest admitted"; fi
  oca_cleanup_artifact_owner_relative "$trx_owner/result.trx" "$trx_owner/result.trx" owner
  [ "$owner" = "$trx_owner" ] || fail "$project VSTest owner not collapsed"
done
if oca_is_known_disposable_artifact tests/Other.Tests/TestResults/result.trx '!!'; then fail 'unrelated nested TestResults admitted'; fi

results_repo="$test_root/results-repo"
git init --quiet "$results_repo"
trx_owner=tests/OpenCodeAvalonia.Controls.Tests/TestResults
mkdir -p "$results_repo/$trx_owner"
printf 'TestResults/\n' > "$results_repo/.gitignore"
git -C "$results_repo" add .gitignore
for index in 1 2 3 4 5; do
  mkdir "$results_repo/$trx_owner/run-$index"
  printf '<TestSequence><Test Name="fixture" /></TestSequence>\n' > "$results_repo/$trx_owner/run-$index/Sequence_fixture.xml"
done

# Real Git inventory, read-only readiness, whole-owner removal and checked rescan.
oca_assert_artifact_operation_readiness "$results_repo" ''
[ "${#OCA_KNOWN_ARTIFACTS[@]}" -eq 1 ] || fail 'Controls sequences did not collapse to one owner'
[ "${OCA_KNOWN_ARTIFACT_PATHS[0]}" = "$trx_owner" ] || fail 'wrong Controls owner'
[ -f "$results_repo/$trx_owner/run-5/Sequence_fixture.xml" ] || fail 'readiness deleted diagnostics'

expect_results_failure() {
  expect_failure "$1" bash -c '
    set -euo pipefail
    source "$1"
    oca_cleanup_artifact_worker "$2" ""
  ' _ "$repo_root/scripts/agent-workflow-local.sh" "$results_repo"
  [ -f "$results_repo/$trx_owner/run-5/Sequence_fixture.xml" ] || fail 'negative worker deleted admitted diagnostics'
}
for outside in tests/Other.Tests/TestResults/item tests/OpenCodeAvalonia.Controls.Tests/TestResults-other/item; do
  mkdir -p "$results_repo/${outside%/*}"
  printf 'retain\n' > "$results_repo/$outside"
  expect_results_failure cleanup-readiness
  [ -f "$results_repo/$outside" ] || fail 'unknown sibling removed'
  rm "$results_repo/$outside"
done
printf '' > "$results_repo/.gitignore"
expect_results_failure cleanup-readiness
printf 'TestResults/\n' > "$results_repo/.gitignore"
printf 'tracked\n' > "$results_repo/$trx_owner/tracked.xml"
git -C "$results_repo" add -f "$trx_owner/tracked.xml"
expect_results_failure 'Tracked files block cleanup'
git -C "$results_repo" rm --cached --quiet -f "$trx_owner/tracked.xml"
rm "$results_repo/$trx_owner/tracked.xml"
mkdir "$results_repo/$trx_owner/nested"
git init --quiet "$results_repo/$trx_owner/nested"
expect_results_failure 'Nested Git metadata'
rm -rf "$results_repo/$trx_owner/nested"

external="$test_root/results-external"
mkdir "$external"
printf 'keep\n' > "$external/sentinel"
for linked in "$trx_owner" tests/OpenCodeAvalonia.Controls.Tests tests; do
  mv "$results_repo/$linked" "$test_root/saved-results"
  ln -s "$external" "$results_repo/$linked"
  if [ "$linked" = "$trx_owner" ]; then rejection='Symbolic-link cleanup owner'; else rejection='Symbolic-link traversal'; fi
  expect_failure "$rejection" bash -c '
    source "$1"
    oca_assert_known_cleanup_artifact_safe "$2" "$3" "$3" "!!"
  ' _ "$repo_root/scripts/agent-workflow-local.sh" "$results_repo" "$trx_owner"
  [ -L "$results_repo/$linked" ] || fail 'owner/ancestor link deleted'
  [ "$(cat "$external/sentinel")" = keep ] || fail 'owner/ancestor link target changed'
  rm "$results_repo/$linked"
  mv "$test_root/saved-results" "$results_repo/$linked"
done
mv "$results_repo/$trx_owner" "$test_root/saved-results"
printf 'not-directory\n' > "$results_repo/$trx_owner"
expect_failure 'not a directory' bash -c '
  source "$1"
  oca_assert_known_cleanup_artifact_safe "$2" "$3" "$3" "!!"
' _ "$repo_root/scripts/agent-workflow-local.sh" "$results_repo" "$trx_owner"
rm "$results_repo/$trx_owner"
mv "$test_root/saved-results" "$results_repo/$trx_owner"

# An interior link belongs to the admitted generated tree but its target does not.
ln -s "$external" "$results_repo/$trx_owner/external-link"
oca_cleanup_artifact_worker "$results_repo" ''
[ ! -e "$results_repo/$trx_owner" ] || fail 'Controls results survived worker'
[ "$(cat "$external/sentinel")" = keep ] || fail 'interior results link was traversed'
printf 'Controls VSTest readiness, disposal and boundary guards passed.\n'

# Real ignored files, exact new generated leaves, and conditional SQLite owners.
python3 "$repo_root/tests/AgentCleanupWrangler.Tests.py" "$repo_root" "$test_root"
