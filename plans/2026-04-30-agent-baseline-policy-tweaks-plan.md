# Agent Baseline Policy Tweaks Plan

Date: 2026-04-30

## Scope
- Add a read-only investigation/review exception to `AGENTS.md` so pure reviews do not require worktree, plan, docs, commit, or mutation mechanics.
- Raise foundational repo-operating policy changes to `xhigh` reasoning and require pre-implementation read-only review lanes.
- Remove the unused `.github/agents/` catalog while keeping `.github/copilot-instructions.md`, and keep active repo-specific agent operating policy centralized in `AGENTS.md`.
- Clarify that user shorthand such as `xhigh agent` maps to a read-only `investigate` subagent by default.
- Clarify implementation-gap-check modes and Windows task-worktree cleanup targeting.

## Assumptions And Unknowns
- This task is documentation/policy-only and does not change product code, public control contracts, sidecar behavior, or sample behavior.
- No separate live subagent dispatch tool is available in this coordinator context; this task implements the new future gate as requested rather than retroactively requiring it for this already-scoped change.
- The follow-up `xhigh agent` wording is a user-scoped clarification to this same policy task, not a broad redesign of dispatch policy.
- Docs-only validation should be limited to diff/status review and targeted text checks unless the repository exposes a dedicated docs linter.

## Done Ledger
| Item | Status | Evidence | Validation | Blocker |
| --- | --- | --- | --- | --- |
| Read-only investigation exception added to `AGENTS.md` | Complete | `AGENTS.md` now has `Read-Only Investigation Or Review Mode` and a guardrail exception. | `git diff --check`; targeted `git grep` policy wording check | None |
| Foundational policy reasoning defaults updated | Complete | `AGENTS.md` `Subagent Defaults` explicitly includes foundational repo-operating policy categories. | `git diff --check`; targeted `git grep` policy wording check | None |
| Foundational workflow-policy change gate added | Complete | `AGENTS.md` now has `Foundational Workflow Policy Change Gate`. | `git diff --check`; targeted `git grep` policy wording check | None |
| `xhigh agent` shorthand mapped to `investigate` | Complete | `AGENTS.md`, current-state docs, dispatch/gap-check playbooks, and the baseline decision define `xhigh agent` as a read-only `investigate` subagent by default. | `git diff --check`; targeted `git grep` shorthand wording check | None |
| Unused `.github/agents/` catalog removed while leaving `.github/copilot-instructions.md` | Complete | Six unused repo-specific `.agent.md` files were deleted, and stale catalog references were removed from current docs. | `git diff --check`; targeted `git grep` stale-catalog check | None |
| `implementation-gap-check-skill.md` distinguishes read-only review mode from durable gap-ledger mode | Complete | `docs/playbooks/implementation-gap-check-skill.md` now has a `Modes` section and adjusted guardrails. | `git diff --check`; targeted `git grep` policy wording check | None |
| Windows cleanup target wording clarified | Complete | `AGENTS.md` and `docs/decisions/2026-04-28-windows-submodule-worktree-cleanup.md` clarify explicit task-worktree Git targets. | `git diff --check`; targeted `git grep` cleanup wording check | None |
| Directly related docs updated minimally | Complete | `docs/architecture/current-state.md`, `docs/playbooks/agent-dispatch-prompt-standard.md`, and `docs/decisions/2026-04-30-agent-baseline-policy-tweaks.md` reflect the policy change. | `git diff --check`; targeted `git grep` policy wording check | None |
| Docs-oriented validation run and local task-branch commit created | Complete | Validation is recorded here; the local task-branch commit is the immediate closeout step for this plan update. | `git diff --check`; targeted `git grep`; `git status --short` | None |

## Manual Blocker And Bypass Ledger
| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| None | None | None | None | None | Not needed | Clear | Continue |

## Validation Plan
- Review `git diff --check` for whitespace/errors.
- Review changed files and `git status --short` before committing.
- Use text search to confirm the new policy phrases appear in intended docs.
