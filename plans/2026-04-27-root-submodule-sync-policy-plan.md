# Root Submodule Sync Policy Plan

Date: 2026-04-27

## Trigger
After the staged-context branch was pushed to `origin/dev`, the protected root checkout fast-forwarded correctly but still showed `M upstream/opencode` because the initialized submodule working tree remained at the previous commit while the parent gitlink now pointed at the new reachable upstream commit.

## Decision
Root checkout synchronization after an authorized merge-to-`origin/dev` must include submodule working-tree synchronization when the fast-forwarded parent commit records a different submodule gitlink.

This is not normal feature editing in the protected root. It is part of making the protected root checkout accurately match the already-pushed parent commit.

## Done Ledger
| Status | Scope | Deliverable | Verification |
| --- | --- | --- | --- |
| completed | protected root | Sync `upstream/opencode` to the recorded gitlink `c130b40e0` | `git submodule update --init upstream/opencode`; root `git status --short --branch` clean |
| completed | workflow docs | Lock root submodule sync into merge-to-dev procedure | doc diff review |
| pending | repo | Commit and push docs policy to `origin/dev` | task branch commit, fast-forward push, root sync, cleanup |

## Rules Added
- After a protected-root fast-forward, run `git submodule status` or an equivalent check when the commit includes submodule gitlinks.
- If a submodule is initialized and its working tree is behind or ahead of the recorded gitlink, run `git submodule update --init <path>` for the changed submodule path.
- This sync is allowed only to align the root working tree to the exact recorded parent gitlink; it must not include submodule source edits, branch switching, conflict resolution, commits, or ad hoc submodule updates.

## Validation
- Docs-only change. Validation is doc diff plus branch/root status checks.
