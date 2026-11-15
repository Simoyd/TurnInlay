# Documentation Index

This index is the agent-facing entry point for repo docs. It keeps current authority separate from historical execution records and routes agents by operating mode before they read deep archive material.

Public evaluators should start with `README.md` and `docs/reference/alpha-status-and-known-limitations.md`. This index, `current-state.md`, plans, decisions, and playbooks are contributor/agent material and must not be used as product-readiness evidence.

## Start Here
| Need | Read |
| --- | --- |
| Public alpha status, known failures, and evidence tiers | `docs/reference/alpha-status-and-known-limitations.md` |
| Security reporting and unaudited posture | `SECURITY.md` |
| Best-effort/no-SLA support posture | `SUPPORT.md` |
| Compact agent/contributor operating contract | `AGENTS.md` |
| Reusable protected-root/task-worktree principles and current local integration | `worktree-flow` skill plus local-`dev_local` parameters in `AGENTS.md` and `docs/decisions/2026-08-22-dev-local-only-agent-workflow.md` |
| Repo helper-script caveats and command side effects | `docs/playbooks/agent-workflow-scripts.md` |
| Parallel workers and same-prompt consolidation/cleanup | `docs/decisions/2026-11-15-worker-worktree-consolidation.md`; worker-only `--into-task` route in the workflow-script playbook |
| Build, test, and sample run path | `README.md` |
| Test selection and timing | `docs/playbooks/test-selection.md` |
| UI snapshot vision workflow | `docs/playbooks/ui-snapshot-vision.md` |
| Manual real-provider headless smoke | `docs/playbooks/live-provider-smoke.md` |
| Docs-only validation and maintenance | `docs/playbooks/docs-maintenance.md` |
| C#/.NET/Avalonia code style guidance | `docs/playbooks/code-style.md` |
| Current repo truth | `docs/architecture/current-state.md` |
| Native V2 clean break and retained upgrade proof | `docs/decisions/2026-11-01-native-v2-clean-break.md`; `docs/architecture/2026-11-01-sidecar-validation-history.md` (historical receipts, not current policy) |
| Product boundary | `docs/architecture/product-boundary.md` |
| Public control/runtime contract | `docs/reference/control-contract.md` |
| Desktop parity seam decisions | `docs/reference/desktop-parity-seams.md` |
| Transcript and compaction projection rules | `docs/reference/transcript-projection.md` |
| Repo layout, path placement, and where-code-goes wayfinding | `docs/architecture/repo-map.md` |
| Release/RC posture | `docs/reference/release-readiness.md` |
| Compatibility posture | `docs/reference/compatibility-versioning.md` |
| Accessibility acceptance | `docs/reference/accessibility-acceptance.md` |
| Decision routing | `docs/decisions/README.md` |
| Current plan index | `plans/README.md` |
| Manual blocker/bypass workflow | `docs/decisions/2026-04-28-manual-blocker-and-bypass-ledger.md` |
| Accessibility validation policy | `docs/decisions/2026-04-28-accessibility-post-rc-validation-policy.md` |
| Windows-only historical worktree/submodule cleanup | `docs/decisions/2026-04-28-windows-submodule-worktree-cleanup.md` |
| Future-consideration promotion gate | `docs/decisions/2026-05-02-future-consideration-promotion-gate.md` and `docs/playbooks/future-consideration-promotion-gate.md` |

## Authority Hierarchy
When docs disagree, use this order:

1. `AGENTS.md` for the compact operating contract: mode choice, WSL repo parameters, write boundaries, branch/worktree authority, non-negotiable workflow gates, completion integrity, and final handoff rules. Use the `worktree-flow` skill for reusable Git procedure.
2. `docs/decisions/` for locked product, runtime, sidecar, and process policy.
3. `docs/architecture/product-boundary.md` for the normative product-vs-sample and host-vs-control split.
4. `docs/architecture/current-state.md` for contributor source/mechanism state and current engineering gaps, not public feature readiness.
5. `docs/reference/control-contract.md` for host-facing API and lifecycle contracts.
6. `plans/README.md` for current plan routing and historical-plan warnings.
7. Dated plans as engineering execution evidence only, unless a current authority routes to one; never use plan completion language as proof of product usability.

## Agent Mode Routes

| Mode | Read first | Then read | Mutation allowed |
| --- | --- | --- | --- |
| Read-only review or investigation | `AGENTS.md`, then this file | Area docs plus `plans/README.md` for historical cautions | No |
| Normal write task | `AGENTS.md`, load `worktree-flow`, `docs/architecture/current-state.md` | Relevant architecture/reference docs, any designated plan as scope evidence, and `docs/playbooks/docs-maintenance.md` for docs edits; ordinary implementation uses a lightweight checklist | Only in the assigned WSL task worktree, respecting the active role's plan-writing limits |
| Upstream OpenCode task | `AGENTS.md`, load `worktree-flow`, `docs/architecture/current-state.md` | `docs/decisions/2026-08-22-dev-local-only-agent-workflow.md`, upstream workspace policy, and runtime artifact intake gate; complete upstream plus parent work before authorized upstream-local then parent-local closeout | Only in the task worktree and initialized submodule; ordinary helpers mutate permanent filesystem `local`, never Internet `origin` |
| Local agent closeout | `AGENTS.md` and `docs/decisions/2026-08-22-dev-local-only-agent-workflow.md` | `docs/playbooks/agent-workflow-scripts.md`, preflight policy, and applicable recorded task proof | Guarded upstream-filesystem then parent `dev_local` integration; no Internet mutation |
| Finish parallel workers | `AGENTS.md` and the worker-consolidation decision | Workflow-script playbook and exact integration/ownership evidence | Guarded removal of terminal workers contained by the retained task; no `dev_local` advancement or publication |
| Remote publication or recovery | `AGENTS.md` and the explicit operator request | Operator-owned PowerShell route and its current preflight evidence | Operator only; never implicit agent authority |
| Product-boundary review | `docs/architecture/product-boundary.md` | `docs/reference/control-contract.md`, `docs/reference/transcript-projection.md`, and `docs/architecture/current-state.md` | No unless implementation was requested |
| Historical plan lookup | `plans/README.md` | The dated plan only after checking current route and hazard notes | No unless implementation was requested |

## Documentation Shape
The repo follows a lightweight docs-as-code model: docs live in Git, change with the code they describe, and should be reviewed as part of implementation work.

For agent-only use, optimize docs for exact routing, small authority surfaces, explicit state, and reusable checklists. Keep `AGENTS.md` compact; put detailed procedure, command side effects, validation command selection, and maintenance checklists in playbooks. Avoid duplicating long current-behavior paragraphs across multiple front-door docs; prefer one authoritative reference plus short links from dashboards and indexes.

Use the Diataxis split as the default organization guide:

- `docs/reference/` for precise contracts, release posture, compatibility, and acceptance criteria
- `docs/architecture/` for product boundaries, current truth, and explanatory architecture notes
- `docs/decisions/` for durable decisions and policy records
- `docs/playbooks/` for repeatable operating procedures
- `plans/` for dated execution records, gap ledgers, and historical work traces

## Current RC Guardrails
- First RC is single/current-RID only for runtime sidecar support.
- Desktop parity is runtime-seam parity, not native IPC, PTY terminal, editor/browser/viewer panes, or full desktop shell parity. PTY/editor/browser/viewer panes are locked out of repo-owned product and bundled sample work; first-release parity scope is the reusable operator control/runtime foundation, with other non-first-release items split into host-owned responsibilities or explicitly deferred OpenCodeAvalonia work.
- First RC does not publish, download, bundle, validate, or claim a complete multi-RID custom sidecar matrix.
- The landed `DebugHost` is the one-control debug/proof host; `samples/OpenCodeAvalonia.ZellijSampleHost` is the early richer public Zellij-style shell proof with sample-owned dynamic pane add, hold-to-close visible pane removal for layout testing, and default manual-smoke shell-state persistence/recovery with opt-out/reset/custom-state switches. Both Debug sample-host run paths ensure the repo-selected current-RID dev sidecar through the repo-owned .NET sidecar ensure tool; SampleHost tests opt out of that target. The Zellij sample stays host-owned sample scope and defers archive/retention, final parity/provider/live-validation claims to their owning work units.
- Current Zellij routing: after user Windows smoke on 2026-05-17, parallel agents may do bounded sample-only visual polish and minor layout-behavior fixes now. This is not the final post-parity Zellij pass: archive/reopen, recovery, provider/account, final composer/fork/tool parity, runtime delete/kill, host tool mediation, and WU11 evidence remain deferred to their owning RC units.
- Obvious accessibility improvements should be included when UI is touched, but formal accessibility validation is post-RC unless a later plan opts in.
- Historical plans are evidence, not current authority, unless the current-state doc or `plans/README.md` routes to them.

## Maintenance Rules
- Keep `current-state.md` short enough to answer what is true now; move chronology to an explicitly historical evidence record or an existing dated plan, without inventing a formal plan for documentation cleanup.
- Add supersession notes to hazardous historical plans instead of rewriting history.
- Prefer descriptive links and exact file paths.
- Do not pre-announce future features as shipped behavior.
- Keep release claims tied to recorded validation evidence.
- Keep `repo-map.md` as path wayfinding; do not duplicate the full plan archive outside `plans/README.md`.
- Follow the planning/evidence rule in `AGENTS.md`, not a copied category trigger. Ordinary implementation uses a lightweight acceptance checklist; actual blockers, decisions, and proof remain durable in owning docs or an existing plan when the active role may maintain it. Read-only reviews report recommendations without mutation.
- Do not promote future-looking, deferred, speculative, research-only, historical, external/upstream-owned, or transient conversational items into current scope, route, validation, API promises, or completion criteria without the explicit gate in `docs/playbooks/future-consideration-promotion-gate.md`.
- Keep historical plans readable as evidence, but make current authority discoverable before an agent reaches stale implementation text.
