# Current Plan Hard Descope Plan

Date: 2026-04-28

## Status
- Status: implemented in plan/docs; follow-up clarification validation passed
- Owner: current agent thread
- Branch: `ai/manual-blocker-ledger`
- Worktree: `C:\Users\operator\source\repos\worktrees\OpenCodeAvalonia-manual-blocker-ledger`

## Goal
Remove only the user-confirmed non-current scopes from the active post-route plan so future agents stop treating speech, non-Windows, CI/release, and stable API stabilization as current blockers. Restore other manual/resource-sensitive topics to a discussion queue instead of silently hard-descoping them.

## Manual Blocker And Bypass Ledger
| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| None | None | None | None | None | Not needed | Clear | Continue docs-only hard-descope update |

## Hard-Descoped From Current Plan
- Text-to-speech and speech-to-text.
- Non-Windows validation, packaging, sidecar, accessibility, or platform-readiness work.
- CI/release-readiness, release publication, NuGet release, package signing, checksum/signature, and release-grade sidecar distribution.
- Stable API decisions, API minimization, and stable compatibility gates.

## Not Hard-Descoped; Needs Discussion If Relevant
- Live provider-overflow proof for automatic provider compaction is later user/manual compaction proof under real provider pressure. It is not required for current route-backed compaction snapshot tests.
- Accessibility remains desired repo policy. Obvious accessibility improvements should be included in adjacent UI work, but formal Windows accessibility validation is deferred until after first RC.
- `SampleHost` starter posture is decided for now: no upgrade. It remains a debug host for one control while the first publishable control is prioritized.

## Why These Kept Reappearing
- Earlier gap plans intentionally audited release/compatibility and API surfaces broadly, so those items were listed as incomplete even when the next engineering work did not need them.
- Generic prompt templates included release/readiness/API lanes by default, which made subagents pull those topics into unrelated engineering plans.
- Some manual/resource-sensitive items were mistakenly lumped into the hard-descope list. This correction keeps those as discussion items rather than treating them as removed scope.

## Current Engineering Scope That Remains
- Route-first seams: compose resolver, command/action resolver, capability/session snapshot, and tool display descriptors. Session-scoped event cursor replay is not retained as an OpenCodeAvalonia-owned current gap or deferred obligation.
- Windows/current-RID runtime validation for changed seams.
- Compaction snapshot export/import reprojection tests and negative fact tests.
- Historical docs supersession cleanup where stale route/official-sidecar text can mislead current work.

## Done Ledger
| Item | State | Evidence |
| --- | --- | --- |
| Hard-descope active post-route plan | done | `plans/2026-04-28-post-route-boundary-gap-check-plan.md` now has `Current Hard Descope` limited to speech, non-Windows, CI/release, and stable API stabilization |
| Restore non-descoped manual topics | done | Provider-overflow proof, Windows accessibility/manual validation, and sample starter posture are discussion items rather than hard-descoped work |
| Lock follow-up clarifications | done | Provider-overflow is later user/manual compaction proof, formal accessibility validation is post-RC, and SampleHost stays a one-control debug host |
| Route deferred topics to future ideas | done | `docs/architecture/power-user-control-feature-ideas.md` now names deferred-outside-current-plan topics |
| Stop generic prompts from pulling descoped items by default | done | `docs/playbooks/head-down-implementation-skill.md` and `docs/playbooks/implementation-gap-check-skill.md` now gate release/API/non-Windows/speech lanes on active-plan scope and keep other manual topics explicit |
| Align current-state and plan index | done | `AGENTS.md`, `docs/architecture/current-state.md`, and `plans/README.md` updated |
| Validate docs diff | done | `git diff --check` passed; targeted grep found descoped terms only in hard-descope/future-only routing text |
| Commit local task branch | done | Local task-branch git history is the handoff evidence |
| Commit follow-up clarification | tracked | Local task-branch commit is reported in final handoff |

## Validation Plan
- `git diff --check`
- targeted grep in the current post-route plan for descoped terms to ensure they appear only as hard-descoped/future-only text
- `git status --short`

## Validation Results
- `git diff --check`: passed; only normal line-ending warnings were printed.
- Targeted grep for descoped terms in the post-route plan: reviewed; hard-descoped matches are limited to the four confirmed groups, while other manual/resource-sensitive topics are discussion items.
- `git status --short`: only the intended docs/plan files are modified or added.
- Follow-up clarification validation: `git diff --check` passed with only normal line-ending warnings; targeted grep confirmed provider-overflow, accessibility, and SampleHost routing text is present.

Product build/tests are not required because this is docs/plan routing only.
