# WSL-Native Agent Execution Boundary Plan

Date: 2026-07-16
Status: Active

## Outcome

Make the repository's supplied WSL execution context an explicit, fail-closed agent boundary. WSL agents use native Linux processes only, do not probe or invoke Windows interoperability, and hand Windows-only checkpoints to an operator in a separate Windows-native context.

## Acceptance

- Supplied runtime metadata and the declared `/home/operator/source/repos/...` paths establish WSL context without detection commands.
- WSL agents never invoke Windows `.exe` tools, Windows PowerShell/CMD, Windows Git/.NET, Windows-hosted CI, UNC/drive mapping, environment workarounds, probes, or wrappers.
- An already-installed WSL-native `pwsh` remains usable when a current route requires it; missing tooling is reported as `blocked` or `not run`, not installed or replaced with Windows tooling.
- Windows launch, lifecycle, packaging, and UI routes remain documented for operators but never become WSL-agent routes, even after a Windows-validation request.
- Existing exact-authorization behavior for genuinely WSL-native app launches remains intact.
- Current operating, validation, diagnostics, front-door, and sample documentation agrees with the boundary; historical plans remain historical.

## Flat Done Ledger

| Status | Item | Evidence |
| --- | --- | --- |
| Done | Add the authoritative WSL-native boundary | `AGENTS.md` |
| Done | Record current workflow truth | `docs/architecture/current-state.md` |
| Done | Align helper, validation, diagnostics, visual-validation, and docs-maintenance playbooks | `docs/playbooks/agent-workflow-scripts.md`, `test-selection.md`, `debug-host-live-diagnostics.md`, `ui-snapshot-vision.md`, `docs-maintenance.md` |
| Done | Align front-door, release, sample, and active-plan routing guidance | `README.md`, `docs/reference/release-readiness.md`, `samples/OpenCodeAvalonia.ZellijSampleHost/README.md`, `plans/README.md` |
| Done | Preserve exact authorization only for native WSL app launches | `AGENTS.md`, `README.md`, `test-selection.md`, `debug-host-live-diagnostics.md` |
| Done | Run initial docs hygiene and agreement scans | `git diff --check` passed; changed-file scope and stale authorization wording reviewed |
| Done | Freeze and independently review the coherent candidate | Provisional commit `d4c77068`; comprehensive review `WSLBOUNDARY-IR-D4C77068-R1` found four P1 consistency gaps and no P0/P2 findings |
| Done | Reconcile the four accepted P1 findings | Removed CI/tool-install exceptions, split diagnostics discovery by actor/context, aligned release/visual front doors, and added active-plan routing |
| Pending | Targeted re-review and final local handoff | Re-review WSL-P1-01 through WSL-P1-04, rerun affected docs checks, and commit review evidence plus any accepted corrections |

## Review Ledger

| Scope | Reviewer | Status | Synthesis |
| --- | --- | --- | --- |
| Cross-document WSL execution authority, Windows operator handoff, native-launch authorization preservation, and stale contradictory current guidance | `WSLBOUNDARY-IR-D4C77068-R1` | Four P1 findings accepted | Conditional CI/tool-install wording, diagnostics actor crossing, missed release/visual front doors, and missing plan routing required correction; no P0/P2 findings |

## Validation

- Docs hygiene: `git diff --check`.
- Conflict-marker scan across Markdown.
- Targeted current-doc scans for Windows-from-WSL and authorization-exception wording.
- Final status, changed-file, task diff, staged diff, and unresolved-conflict review.
- Product build/tests: `not applicable` because this task changes documentation policy only and does not alter product code, contracts, build/test files, runtime behavior, or sidecar expectations.

## Manual Blocker And Bypass Ledger

Clear. Windows execution is intentionally outside the WSL-agent boundary, not a bypass or missing proof requirement for this docs-only policy task. No Windows command, Windows-hosted CI route, dependency installation, or fallback validation is authorized or needed.
