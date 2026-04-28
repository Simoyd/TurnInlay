# Manual QA Acceptance Checkpoint Plan

Date: 2026-04-28

Status: docs/process implementation complete in this task branch.

Branch: `ai/compaction-virtualized-recall`

Worktree: `C:\Users\operator\source\repos\worktrees\OpenCodeAvalonia-compaction-virtualized-recall`

## Purpose

Lock the manual QA acceptance process into repo docs so agents can use explicit conversational QA as accepted validation evidence without either ignoring the user or silently weakening completion integrity.

## Done Ledger

| Item | State | Evidence |
| --- | --- | --- |
| Add durable decision | complete | `docs/decisions/2026-04-28-manual-qa-acceptance-checkpoints.md` defines the checkpoint protocol |
| Update agent workflow | complete | `AGENTS.md` references accepted manual QA checkpoints in current truth, completion integrity, and planning guidance |
| Update current-state dashboard | complete | `docs/architecture/current-state.md` points to the new decision alongside the manual blocker ledger |
| Update plan routing | complete | `plans/README.md` lists the new manual QA process authority |
| Preserve compaction context | complete | Existing compaction plan remains the active feature discussion record |

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| None | None | None | None | None | Not needed | Clear | Continue |

## Validation

- Docs-only workflow update. Product build/test is not required because no product code, contracts, or commands changed.
- Validation performed by reviewing the edited docs and `git diff` before commit.

## Where We Were

The compaction thread was deciding whether expanded `Compacted` archive detail should come only from runtime `compacted_range` recall, allowing the old eager local compacted-detail projection/cache to be deleted, or whether local projected detail should remain as fallback for unproven/unavailable recall cases.

The next useful compaction step is a manual QA acceptance checkpoint for the runtime recall behavior that the user has already been exercising, followed by the product decision for uncovered cases: fail closed, keep local fallback, or explicitly defer.
