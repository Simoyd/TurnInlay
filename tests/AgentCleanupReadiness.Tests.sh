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

# The actual Runtime test project owns this VSTest output directory; this is
# not permission to delete arbitrary nested directories named TestResults.
trx_owner=tests/OpenCodeAvalonia.Runtime.Tests/TestResults
oca_is_known_disposable_artifact "$trx_owner/result.trx" '!!' || fail 'Runtime TRX owner rejected'
if oca_is_known_disposable_artifact "$trx_owner/result.trx" '??'; then fail 'unignored Runtime TRX admitted'; fi
if oca_is_known_disposable_artifact tests/Other.Tests/TestResults/result.trx '!!'; then fail 'unrelated nested TestResults admitted'; fi
oca_cleanup_artifact_owner_relative "$trx_owner/result.trx" "$trx_owner/result.trx" owner
[ "$owner" = "$trx_owner" ] || fail 'Runtime TRX owner not collapsed'
mkdir -p "$test_root/repo/$trx_owner"
printf '/%s/\n' "$trx_owner" > "$test_root/repo/.gitignore"
printf 'fixture result\n' > "$test_root/repo/$trx_owner/result.trx"
oca_assert_known_cleanup_artifact_safe "$test_root/repo" "$trx_owner" "$trx_owner" '!!'

# Real ignored files, exact new generated leaves, and conditional SQLite owners.
python3 "$repo_root/tests/AgentCleanupWrangler.Tests.py" "$repo_root" "$test_root"
