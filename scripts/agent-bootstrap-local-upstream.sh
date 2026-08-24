#!/usr/bin/env bash
set -euo pipefail

script_dir="$(cd -- "${BASH_SOURCE[0]%/*}" && pwd)"
# shellcheck source=scripts/agent-workflow-local.sh
source "$script_dir/agent-workflow-local.sh"

if [ "$#" -ne 1 ]; then
  printf 'Usage: bash scripts/agent-bootstrap-local-upstream.sh <worktree-parent>\n' >&2
  exit 2
fi

root="$(oca_repo_root)"
[ "$(git -C "$root" branch --show-current)" = dev_local ] \
  || oca_fail "Permanent upstream authority bootstrap must run from the protected root on dev_local."
oca_assert_registered_worktree_branch "$root" "$root" dev_local
oca_assert_clean "$root"
oca_assert_parent_metadata "$root"
worktree_parent="$(oca_canonical_worktree_parent "$1")"
authority="$(oca_local_upstream_authority_path "$worktree_parent")"
case "$authority" in
  "$worktree_parent/$OCA_LOCAL_UPSTREAM_REPOSITORY") ;;
  *) oca_fail "Derived permanent upstream authority escaped the canonical worktree parent." ;;
esac
submodule_root="$root/upstream/opencode"
[ -e "$submodule_root/.git" ] \
  || oca_fail "Protected-root upstream/opencode must be initialized before bootstrap."
selected="$(oca_gitlink_at "$root" HEAD)"
[ -n "$selected" ] || oca_fail "Protected-root dev_local does not select upstream/opencode."
[ "$(git -C "$submodule_root" rev-parse HEAD 2>/dev/null)" = "$selected" ] \
  || oca_fail "Protected-root upstream/opencode is not aligned to the selected gitlink."
oca_assert_clean "$submodule_root"

oca_acquire_lock "$root"
oca_assert_clean "$root"
oca_bootstrap_local_upstream_authority "$submodule_root" "$authority" "$selected"
oca_assert_upstream_remote_shape "$submodule_root" "$authority"

printf 'Permanent workflow-owned upstream authority is active at %s with %s containing %s. It is not a task worktree, lease, artifact, or cleanup target. No network remote was mutated.\n' \
  "$authority" "$OCA_LOCAL_UPSTREAM_REF" "$selected"
