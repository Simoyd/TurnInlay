# Agent Docs Optimization Implementation Plan

Date: 2026-05-08

## Status
- Status: complete; local task-branch handoff committed
- Owner: current coordinating agent thread
- Branch: `ai/agent-docs-implementation`
- Worktree: `C:\Users\operator\source\repos\worktrees\OpenCodeAvalonia-agent-docs-implementation`
- Scope type: docs/workflow documentation implementation, classified as routing/clarity work rather than semantic workflow-policy change

## User Request
Implement the recommended agent documentation updates from `plans/2026-05-08-agent-docs-optimization-rc-plan.md`, and establish the recommendations at the start of implementation so scope does not drift while editing.

## Frozen Implementation Recommendation Baseline
This section is frozen at implementation start. Later edits in this work unit must implement this baseline or report an explicit blocker; they must not expand the scope merely because another possible improvement is discovered.

| Area | Implement now | Out of scope for this implementation |
| --- | --- | --- |
| AGENTS quick-scan front matter | Add `First 60 Seconds`, `Common Agent Commands`, `Testing Quick Reference`, `Boundary Quick Reference`, `Project Structure Cheat Sheet`, and `Where Code Goes` near the top of `AGENTS.md`. | Do not weaken or replace the existing workflow obligations; do not change read-only, worktree, commit, push, merge, cleanup, or completion semantics. |
| AGENTS slimming | Replace the long volatile `Current Repo Truth` chronology in `AGENTS.md` with a compact dashboard that links to `docs/architecture/current-state.md`, `plans/README.md`, and current authority references. | Do not delete safety-critical policy, product boundary rules, or validation/finish requirements from `AGENTS.md`. |
| Commands | Add common-command visibility in `AGENTS.md`, a side-effect/mode table in `docs/playbooks/agent-workflow-scripts.md`, and agent-side-effect notes for run/debug/live commands in public/debug docs where practical. | Do not introduce new scripts, change script behavior, or add alternate manual bypasses around script guards. |
| Testing | Add concise test routing in `AGENTS.md`; add docs-only, test-tagging, and flaky/intermittent guidance to `docs/playbooks/test-selection.md`; centralize docs-only validation snippets in `docs/playbooks/docs-maintenance.md`. | Do not change test traits, add tests, or change build/test requirements beyond clarifying existing selection rules. |
| Project structure | Add a placement table and omitted top-level entries to `docs/architecture/repo-map.md`; link the placement route from `AGENTS.md` and docs indexes. | Do not reorganize projects or create/revive rejected paths. |
| Code style | Add a docs-only C#/.NET/Avalonia style playbook and route to it from `AGENTS.md`/`docs/README.md`. | Do not add `.editorconfig`, analyzers, or formatter enforcement in this pass; the RC plan recorded those as manual enforcement decisions. |
| Boundaries | Keep compact high-risk boundary rules in `AGENTS.md`; add a short boundary summary to `docs/reference/control-contract.md`; improve decision/index routing for boundary decisions; add narrow supersession labels to hazardous historical sample-orchestration docs if current text can mislead. | Do not change product/sample boundary semantics, add `SampleOrchestration`, or promote future/deferred items. |
| Workflow duplication | Make `docs/playbooks/codex-workflow.md` derivative of `AGENTS.md` plus the script playbook if it currently looks like competing authority. | Do not create a second workflow authority or remove necessary recovery details from the script playbook. |
| Validation and handoff | Run docs-only validation, targeted stale wording scans, review status/diff, update this plan's ledgers, and commit the task branch locally. | Product build/tests are not required unless a doc edit changes commands, workflow semantics, contracts, code, test files, or runtime behavior. |

## Policy-Gate Classification
This implementation is intended to be non-semantic documentation optimization: it should preserve existing obligations while making them easier to find and moving volatile implementation chronology behind current authority links. The six read-only `gpt-5.5`/`xhigh` lanes recorded in `plans/2026-05-08-agent-docs-optimization-rc-plan.md` are the required review evidence for the planned routing/slimming. If implementation discovers that a semantic workflow-policy change is required, this task must stop, record the blocker, and either run fresh required review lanes or ask the user to narrow the change.

## Review Lane Use For This Implementation
The prior six lanes are source evidence. This implementation will add bounded read-only verification lanes after this baseline is written:

| Lane | Mode | Scope | Expected output |
| --- | --- | --- | --- |
| Baseline guard lane | Read-only investigation | Check this frozen baseline against current `AGENTS.md` and the RC plan; identify any safety invariant that would be lost by the planned slimming. | `validated`, `incomplete`, or `blocked` with exact invariants to preserve. |
| Supporting-doc target lane | Read-only investigation | Check supporting docs for concrete command/testing/structure/boundary update targets under the frozen baseline only. | `validated`, `incomplete`, or `blocked` with file/path evidence and no scope expansion. |

## Done Ledger
| Item | Status | Evidence |
| --- | --- | --- |
| Read current agent workflow authority | Complete | `AGENTS.md` instructions were loaded before write work; current task worktree verification succeeded. |
| Create assigned task worktree | Complete | `ai/agent-docs-implementation` at `C:\Users\operator\source\repos\worktrees\OpenCodeAvalonia-agent-docs-implementation`. |
| Freeze implementation recommendation baseline before docs edits | Complete | Frozen baseline table above. |
| Run bounded read-only verification lanes | Complete | Baseline guard lane `session-id-1106` validated the non-semantic scope and listed safety invariants to keep in `AGENTS.md`; supporting-doc lane `session-id-1105` validated bounded target files and found no blockers. |
| Implement AGENTS quick-scan and slimming | Complete | `AGENTS.md` now has first-60-seconds, common commands, testing, boundary, structure, and where-code-goes quick references; the long volatile current-truth chronology is replaced by a compact dashboard linking to current authority docs. |
| Implement command/testing/docs-maintenance updates | Complete | Added workflow-script side-effect table, test-tagging/docs-only/flaky guidance, centralized docs-only validation snippets, and agent side-effect notes for sample/debug run paths. |
| Implement structure/style/boundary/index updates | Complete | Added repo-map top-level omissions and placement table, code-style playbook, control-contract boundary summary, decision boundary route, derivative Codex workflow quick reference, and narrow historical sample-orchestration supersession notes. |
| Run post-implementation read-only review lane | Complete | Review lane `session-id-1104` confirmed the implementation stayed within the frozen baseline and safety invariants remained in `AGENTS.md`; it found one stale `SampleHost` wording issue in an older decision, which was fixed before validation. |
| Validate docs-only changes | Complete | Validation results below: docs-only diff review, `git diff --check`, conflict-marker scan, targeted stale/supersession scans, and status/diff/stat review completed. |
| Commit local task branch | Complete | Local task-branch handoff commit created; final response records the latest task-branch commit hash because that hash is produced after this plan file is committed. |

## Manual Blocker And Bypass Ledger
| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Style enforcement config | Avoid imposing repo-wide formatting/analyzer churn while doing docs optimization | Explicit maintainer/user decision to add `.editorconfig`, analyzers, or `dotnet format` enforcement | Enforcement can alter future formatting behavior and may require repo-wide validation beyond docs-only work | Add a style playbook now; leave enforcement config for a later explicit task | Not requested in this implementation | Explicitly out of scope for this pass | Keep style guidance docs-only unless user promotes enforcement |

## Validation Plan
- Review changed file list and diff/stat to confirm docs-only scope.
- Run `git diff --check`.
- Search edited Markdown for conflict markers.
- Run targeted stale/supersession scans for `SampleOrchestration`, old sample paths, and agent workflow authority wording.
- Product build/tests: not applicable unless implementation changes code, commands, contracts, build/test files, runtime behavior, or workflow semantics.

## Validation Results
- `git diff --check`: passed with normal LF-to-CRLF working-tree warnings only.
- Initial `rg` conflict-marker command from the docs-maintenance snippet could not run because `rg` is not installed in this environment; fallback conflict-marker search with the repository grep tool returned no matches.
- Targeted `SampleOrchestration` / old `OpenCodeAvalonia.SampleHost` scans: reviewed; current-doc matches are rejection/not-present/supersession notes, and the post-review stale `SampleHost` wording in `docs/decisions/2026-04-22-component-first-host-owned-ade-philosophy.md` was corrected.
- Targeted workflow-authority and sidecar wording scans: reviewed; matches are current guardrails, current rejection/deferral wording, or historical plan evidence.
- `git status --short`, `git diff --name-only`, and `git diff --stat`: reviewed; changes are docs/plan/sample README only plus new `docs/playbooks/code-style.md` and this implementation plan.
- Product build/tests: not run; not applicable for this docs-only routing/clarity implementation because no code, build/test files, runtime behavior, public contracts, command behavior, or workflow semantics changed.
