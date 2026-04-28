# Upstream Submodule Process Lock Plan

Date: 2026-04-28

## Goal
Lock the `upstream/opencode` submodule workflow so agents can cross the parent/submodule boundary smoothly, make required upstream OpenCode changes without fear, publish fetchable submodule task branches when needed, and report process failures with enough detail to improve the workflow.

## Done Ledger
| Status | Owner | Scope | Deliverable | Verification | Blocker | Done When |
| --- | --- | --- | --- | --- | --- | --- |
| completed | coordinator | `docs/decisions/2026-04-28-upstream-submodule-task-branch-publication.md` | Standing authorization, anti-stall rules, and failure-reporting ledger for upstream submodule task-branch publication | Doc reviewed after patch | none | Agents have a concrete path and failure report shape. |
| completed | coordinator | `docs/decisions/2026-04-24-upstream-opencode-update-workspace-policy.md` | Cross-link the older two-workspace policy to the new publication workflow | Doc reviewed after patch | none | Older policy no longer implies extra permission is needed for safe submodule branch publication. |
| completed | coordinator | `AGENTS.md` | Make the process first-class in current repo truth and upstream task rules | Doc reviewed after patch | none | Fresh agents see the submodule path before implementation. |
| completed | coordinator | `docs/architecture/current-state.md` | Record live repo truth that upstream source edits include task-scoped publication to `Simoyd/opencode` | Doc reviewed after patch | none | Current-state summary matches the locked process. |
| completed | coordinator | `docs/architecture/repo-map.md` | Add wayfinding entries for the decision and this process-lock plan | Doc reviewed after patch | none | Fresh readers can find the locked submodule process from the repo map. |

## Acceptance
- Agents are explicitly told not to avoid upstream OpenCode changes because of the submodule boundary.
- Agents have standing authorization for the narrow safe `Simoyd/opencode` task-branch push used only for gitlink fetchability.
- Parent OpenCodeAvalonia task branch pushes remain disallowed unless explicitly requested or performed through the normal merge-to-`origin/dev` closeout.
- Runtime-consuming upstream changes still require custom sidecar artifact proof or capability-gated fail-closed behavior.
- Process failures require exact stage, command, branch/commit, remote, reachability, sidecar-proof, and next-action details.

## Validation
- Docs-only change.
- Reviewed relevant docs by direct read/search.
- No build or test run is required because no product code changed.
