# Cleanup Progress And Guarded-Fallback Observability Plan

Status: **QA complete; all required proof passed; the commit containing this terminal plan is the local task-branch handoff**

## Decisions for Review

- **Selected:** add concise stage-level progress output to the existing cleanup route; do not add per-file logging, retries, polling, new timeouts, or a second cleanup algorithm.
- **Selected:** capture the expected normal `git worktree remove` failure when an initialized-submodule worktree requires the already-authorized single force attempt, and replace the raw alarming `fatal` line with an explicit guarded-fallback transition.
- **Outstanding decisions:** none.

## Blockers

- **None.** Windows/PowerShell execution remains excluded and is not required for this WSL Bash workflow change.

## User Outcome

Make future cleanup runs understandable while they are active and make the expected normal-remove-to-guarded-force transition read as controlled behavior rather than an unexplained failure.

## Constraints And Exclusions

- Preserve complete artifact classification, owner collapse, all safety gates, one normal Git removal attempt, one authorized force attempt, protected-root repair, branch/provenance deletion order, and no-Internet behavior exactly.
- Do not skip the normal removal attempt or authorize force more broadly.
- Do not log artifact names, file contents, environment values, credentials, raw child output, or thousands of per-entry messages.
- Do not add a progress file, telemetry, spinner, background monitor, retry loop, timeout change, cleanup manifest, or public API.
- Do not invoke Windows executables or PowerShell.

## Applicable Authority

- `AGENTS.md`: WSL-only execution, local `dev_local`, guarded cleanup, validation wording, hard-risk workflow review, and retained task-state guarantees.
- `docs/decisions/2026-08-22-dev-local-only-agent-workflow.md`: complete classification, generated-owner deletion, guarded removal, and protected-root restoration invariants.
- `docs/playbooks/agent-workflow-scripts.md`: current cleanup route and blocked-output reporting.
- `plans/2026-08-23-local-upstream-integration-authority-plan.md`: completed timeout, owner-collapse, fallback, and root-restoration evidence motivating this follow-up.

## Mechanism Map

1. `scripts/agent-cleanup-task-worktree.sh` enters each existing long-running phase.
2. A narrow local reporting helper emits stable, non-sensitive stage/status lines to stderr using the existing agent-workflow prefix.
3. Classification reports start and completion with recognized-owner and unknown counts; it never prints the recognized path inventory.
4. Prevalidation and exact deletion report start/completion with owner count.
5. Submodule deinitialization and protected-root restoration report bounded lifecycle transitions.
6. Normal worktree removal captures its diagnostic. On success, report normal completion. On refusal along the already-authorized initialized-submodule route, suppress the raw Git `fatal`, report the guarded transition, run the existing single force attempt, and report its result.
7. Any non-authorized or final failure retains the existing fail-closed blocker and task state; observability never changes control flow.

## Implemented Shape

- The narrow stage reporter remains local to `agent-cleanup-task-worktree.sh`; the shared helper is unchanged because no second production script needs it.
- Use stable fields such as `stage=artifact-classification status=started`, `owners=<count> unknown=<count>`, `stage=worktree-remove mode=normal status=refused`, and `mode=guarded-force status=started|passed`.
- Capture only stderr from each Git removal attempt while preserving its inherited stdout destination. Never replay captured diagnostics; if final removal fails, retain the existing sanitized workflow blocker rather than dumping raw Git output.
- Update current workflow playbook/decision wording only as needed to document progress output and the expected fallback message; do not reopen cleanup policy.

## Acceptance And Proof

- A representative artifact fixture observes ordered classification, prevalidation, deletion, submodule/root-repair, removal, and completion stage lines.
- The initialized-submodule cleanup fixture proves normal removal refusal emits a controlled fallback line, emits no raw `fatal: working trees containing submodules`, performs exactly one force attempt, and still leaves the protected root ready.
- A failed guarded-force fixture proves the final blocker remains fail-closed and task state is retained without raw child-output replay.
- Existing artifact-category, unknown-content, owner-collapse, literal-path, symlink, nested-Git, operation-state, containment, and root-restoration behavior tests remain retained and passing.
- Run `bash -n`, ShellCheck, `bash tests/AgentLocalWorkflow.Tests.sh`, `git diff --check`, targeted docs scans, and the repository-required independent targeted destructive-workflow review.
- Product build, fast, slow, runtime, sidecar, and UI suites are `not applicable` if implementation remains limited to workflow shell/tests/docs; report rather than imply they passed.

## Resolved Investigation Questions

- Existing tests capture combined process output and provide both cleanup fixtures and a Git wrapper seam. The deterministic QA fixture now injects distinct removal stdout/stderr and records exact normal/force call cardinality.
- Git diagnostic injection uses stderr. The production route captures only that stream through a saved dynamic stdout file descriptor, preserves inherited stdout, and never replays the diagnostic.
- The minimum durable current-behavior surface is the cleanup section of `docs/playbooks/agent-workflow-scripts.md`; it now documents the progress prefix, safe counts, stream behavior, controlled single-force transition, and sanitized final blocker. The accepted decision remains unchanged because policy did not change.

## Review Reconciliation

- The inherited targeted destructive-workflow source review ran in two waves. Wave 1 found that the first capture expression discarded Git stdout; the implementation owner repaired it with a saved dynamic stdout file descriptor. Wave 2 cumulatively reviewed the complete cleanup lifecycle and classified the source acceptance set as present with no remaining production gap.
- QA changed only deterministic tests, the current workflow playbook, and this plan after that review. Production semantics therefore did not change after the cumulative review, so the repository-required targeted hard-risk review remains current.
- Same-mechanism closure remains complete: the cleanup entry script is the sole changed production route; shared-helper failed-allocation force removals are distinct rollback mechanisms and remain unchanged.

## Terminal Subtraction

- Remaining terminal subtraction set: **none**.
- No task-scoped source, test, documentation, configuration, generated artifact, registration, or compatibility surface is obsolete. The local reporter/removal capture, deterministic tests, current playbook text, and this execution record are all required by the terminal acceptance set; no retained surface depends on removed machinery.

## QA Proof Record

- `bash -n tests/AgentLocalWorkflow.Tests.sh && bash tests/AgentLocalWorkflow.Tests.sh --cleanup-observability-focused-only`: **passed** (2 cleanup cases/groups). It proves ordered progress/count fields, inherited stdout preservation, stderr/raw-fatal suppression, exact one-normal/one-force cardinality, guarded transition ordering, protected-root readiness, and task path/registration/branch/provenance retention on final force failure.
- `bash -n scripts/agent-cleanup-task-worktree.sh tests/AgentLocalWorkflow.Tests.sh`: **passed**.
- `shellcheck -x scripts/agent-cleanup-task-worktree.sh tests/AgentLocalWorkflow.Tests.sh`: **passed**.
- `bash tests/AgentLocalWorkflow.Tests.sh`: **passed** (66 cases/groups), including all retained artifact-category, unknown-content, owner-collapse, literal-path, symlink, nested-Git, operation-state, containment, and root-restoration behavior.
- `git diff --check`: **passed**.
- Conflict-marker scan across all four task paths: **passed** (no matches).
- Targeted stale-plan wording scan: **passed** (no unresolved implementation-era status/action wording).
- Targeted progress/count/stream documentation-agreement scans: **passed**.
- Product build, fast, slow, runtime, sidecar, UI, and Windows/PowerShell validation: **not applicable** because the candidate is limited to WSL workflow shell/tests/docs.

## Done Ledger

- [x] User outcome and no-Windows boundary captured.
- [x] Initial narrow implementation and proof shape recorded.
- [x] Existing output/test precedents inspected and coordinator-reconciled.
- [x] Final implementation packet reconciled from current source.
- [x] Source implementation completed in the assigned worktree and QA reconciliation completed without a later production-semantic change.
- [x] Canonical source review found stdout suppression in removal capture; direct repair now preserves the inherited stdout destination while capturing stderr only.
- [x] Deterministic focused cleanup proof passed for progress order/counts, stream handling, exact removal cardinality, controlled fallback, root readiness, and fail-closed retention.
- [x] Deterministic workflow proof and static checks passed.
- [x] Required targeted hard-risk review completed and findings resolved; QA did not alter production semantics after the cumulative source review.
- [x] The commit containing this terminal plan records the local task-branch handoff; its exact Git identity is reported in the QA receipt. No push, integration, protected-root synchronization, closeout, or cleanup is authorized or performed.

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Manual need | Bypass | Status | Next action |
| --- | --- | --- | --- | --- | --- |
| Windows/PowerShell validation | Historical operator-only script execution | Separate operator context only if later explicitly requested | None | Not required for planned WSL Bash change | Do not invoke; use Bash/static agreement proof. |
| Unexpected Git removal diagnostic shape | Controlled fallback classification | None | None | Resolved by deterministic focused QA proof | No action; distinct injected stderr is suppressed, distinct stdout remains visible, and call cardinality is exact. |

## Expansion Options

- A general multi-script structured event protocol is excluded. Promote only if multiple current production helpers need the same stable machine-readable stream.
- Timing metrics or phase deadlines are excluded. Promote only with a new demonstrated bounded-completion defect.

## Terminal Handoff State

No QA action remains. The local task-branch commit containing this plan is the durable candidate identity; later integration, protected-root synchronization, push/publication, and cleanup require separate explicit authority.
