# Philosophy And Workflow Hardening Plan

Date: 2026-05-01

## Scope
- Re-audit OpenCodeAvalonia operating and product philosophy against the user's stated concern that earlier medium-reasoning transcription may have distorted prior intent.
- Use DayTrading as the strongest historical source for operating discipline, and BurnWindow/PnL-Drive as secondary lineage references where available.
- Use targeted online research for current agent-workflow practice around worktrees, parallel lanes, read-only investigation, validation evidence, and instruction-file durability.
- Update this repo's current docs so OpenCodeAvalonia remains the authoritative source while preserving the best imported philosophy.

## Investigation Method
- Read `AGENTS.md` in full before substantive work.
- Created an isolated task worktree from `origin/dev`: `C:\Users\operator\source\repos\worktrees\OpenCodeAvalonia-philosophy-workflow-hardening` on `ai/philosophy-workflow-hardening`.
- Ran 8 read-only `investigate` lanes with requested `gpt-5.5`/`xhigh` intent, no file mutation, in two waves of 4:
  - DayTrading workflow/procedure philosophy.
  - DayTrading implementation practice.
  - BurnWindow lineage.
  - PnL-Drive lineage.
  - OpenCodeAvalonia current-doc drift.
  - OpenCodeAvalonia workflow-risk audit.
  - Targeted online agent-workflow guidance.
  - Control/product philosophy synthesis.

## Synthesis
- OpenCodeAvalonia must be the current authority. DayTrading, BurnWindow, and PnL-Drive are source inspirations and evidence of prior intent, not live external policy authorities.
- The best DayTrading imports are discipline patterns: docs as durable truth, support surfaces subordinate to product truth, evidence-backed capability claims, fail-closed status, explicit fallback/blocker reporting, and end-to-end completion.
- The DayTrading branch/root workflow, user-overridable out-of-repo writes, and `rg`/`Grep` bans are intentionally not imported.
- PnL-Drive contributes Avalonia/UI discipline: keyboard behavior as product behavior, snapshot-style UI evidence when useful, clear testing maps, and avoiding duplicated instruction-file drift.
- BurnWindow could not be inspected at the expected sibling path in this pass, so it remains a secondary recorded influence for reading order and wayfinding only.
- Online guidance supports this repo's worktree isolation, plan-before-large-change posture, explicit validation evidence, and read-only research lanes, while warning that long instruction files and permissive agent defaults need compact top-level guardrails and script-backed enforcement.

## Done Ledger
| Item | Status | Evidence |
| --- | --- | --- |
| Create isolated task worktree | Complete | `ai/philosophy-workflow-hardening` from `origin/dev` |
| Run read-only investigation lanes in waves of at most 4 | Complete | 8 total lanes, 4 per wave |
| Reconcile previous-repo philosophy into current authority model | Complete | `AGENTS.md`, decision record, current docs updates |
| Fix read-only/write workflow contradictions | Complete | `AGENTS.md`, playbooks, plan index, manual-ledger decision updates |
| Clarify product/control philosophy and sample non-authority | Complete | `AGENTS.md`, product boundary, current state, control contract updates |
| Record online-agent guidance without making external docs authority | Complete | `docs/decisions/2026-05-01-philosophy-and-agent-workflow-hardening.md` |
| Validate docs-only change | Complete | `git diff --check`, `git diff --stat`, `git status --short`, and targeted stale-wording searches; line-ending warnings only |
| Commit completed work locally | Complete | Task branch commits record the docs hardening and final ledger status |

## Manual Blocker And Bypass Ledger
| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| BurnWindow absent | Full source-backed BurnWindow lineage review | Provide or restore exact BurnWindow sibling repo path if fresh BurnWindow source review is required | `C:\Users\operator\source\repos\BurnWindow`, lowercase variant, and `C:\Users\operator\source\repos\Burn Window` were unavailable, and parent-directory broad listing is intentionally avoided | Treat BurnWindow as secondary recorded influence only; do not import unverified implementation patterns | Not requested yet | Open, non-blocking for this docs hardening | Report as concern; revisit if the repo becomes available |

## Oddities And Concerns To Carry Forward
- `AGENTS.md` had started to act like a plan archive. The hardening keeps critical facts there but routes current implementation detail to `current-state.md` and `plans/README.md`.
- Read-only review playbooks were partly self-contradictory because they said not to mutate but also said to fetch latest code. Fetch is now treated as mutation for read-only lanes.
- Some current control-contract compaction wording contained same-day supersession notes in the current contract. The update consolidates that behavior into current wording instead of patch-note prose.
- OpenCodeAvalonia has a stricter workflow than DayTrading and PnL-Drive. That is intentional because this newer repo owns the current task-worktree, `origin/dev`, no-out-of-repo-write, and custom-sidecar policies.
