# Current Plan Hard Descope Plan

Date: 2026-04-28

## Status
- Status: implemented in plan/docs; docs-only validation passed; committed to local task branch
- Owner: current agent thread
- Branch: `ai/manual-blocker-ledger`
- Worktree: `C:\Users\operator\source\repos\worktrees\OpenCodeAvalonia-manual-blocker-ledger`

## Goal
Remove non-current scopes from the active post-route plan so future agents stop treating release, accessibility, non-Windows, speech, stable API, provider-overflow, and polished-starter work as current blockers.

## Manual Blocker And Bypass Ledger
| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| None | None | None | None | None | Not needed | Clear | Continue docs-only hard-descope update |

## Hard-Descoped From Current Plan
- Text-to-speech and speech-to-text.
- Non-Windows validation, packaging, sidecar, accessibility, or platform-readiness work.
- CI/release-readiness, release publication, NuGet release, package signing, checksum/signature, and release-grade sidecar distribution.
- Stable API decisions, API minimization, and stable compatibility gates.
- Live provider-overflow proof for automatic provider compaction.
- Polished starter conversion for `SampleHost`.

## Why These Kept Reappearing
- Earlier gap plans intentionally audited release/accessibility/compatibility and API surfaces broadly, so those items were listed as incomplete even when the next engineering work did not need them.
- Generic prompt templates included release/readiness/accessibility/API lanes by default, which made subagents pull those topics into unrelated engineering plans.
- Reference docs for release/accessibility/compatibility exist as future posture, and agents were treating those honest future gaps as current blockers.

## Current Engineering Scope That Remains
- Route-first seams: session-scoped event replay, compose resolver, command/action resolver, capability/session snapshot, and tool display descriptors.
- Windows/current-RID runtime validation for changed seams.
- Compaction snapshot export/import reprojection tests and negative fact tests.
- Historical docs supersession cleanup where stale route/official-sidecar text can mislead current work.

## Done Ledger
| Item | State | Evidence |
| --- | --- | --- |
| Hard-descope active post-route plan | done | `plans/2026-04-28-post-route-boundary-gap-check-plan.md` now has `Current Hard Descope` and removes release/API/accessibility from current next order |
| Route deferred topics to future ideas | done | `docs/architecture/power-user-control-feature-ideas.md` now names deferred-outside-current-plan topics |
| Stop generic prompts from pulling descoped items by default | done | `docs/playbooks/head-down-implementation-skill.md` and `docs/playbooks/implementation-gap-check-skill.md` now gate release/API/accessibility lanes on active-plan scope |
| Align current-state and plan index | done | `AGENTS.md`, `docs/architecture/current-state.md`, and `plans/README.md` updated |
| Validate docs diff | done | `git diff --check` passed; targeted grep found descoped terms only in hard-descope/future-only routing text |
| Commit local task branch | done | Local task-branch git history is the handoff evidence |

## Validation Plan
- `git diff --check`
- targeted grep in the current post-route plan for descoped terms to ensure they appear only as hard-descoped/future-only text
- `git status --short`

## Validation Results
- `git diff --check`: passed; only normal line-ending warnings were printed.
- Targeted grep for descoped terms in the post-route plan: reviewed; matches are in `Current Hard Descope`, future-only, or out-of-scope wording.
- `git status --short`: only the intended docs/plan files are modified or added.

Product build/tests are not required because this is docs/plan routing only.
