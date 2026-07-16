# WSL-Native Agent Execution Boundary Plan

Date: 2026-07-16
Status: Completed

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
| Done | Targeted re-review of all accepted findings | `WSLBOUNDARY-RR-7338BEEA-R2` verified WSL-P1-01 through WSL-P1-04 resolved with no remaining P0/P1 hard risk |
| Done | Final docs validation and local handoff | Whitespace, conflict-marker, stale authorization/interop wording, plan-routing, review-receipt, changed-file, and unresolved-conflict checks passed; the commit containing this ledger is the durable local handoff |

## Review Ledger

| Scope | Reviewer | Status | Synthesis |
| --- | --- | --- | --- |
| Cross-document WSL execution authority, Windows operator handoff, native-launch authorization preservation, and stale contradictory current guidance | `WSLBOUNDARY-IR-D4C77068-R1` (`session-id-0228`) | Four P1 findings accepted | Conditional CI/tool-install wording, diagnostics actor crossing, missed release/visual front doors, and missing plan routing required correction; no P0/P2 findings |
| Targeted remediation review of WSL-P1-01 through WSL-P1-04 and native-launch authorization | `WSLBOUNDARY-RR-7338BEEA-R2` (`session-id-0228`) | Verified | All four findings resolved; native WSL exact-launch authorization preserved; no remaining P0/P1 hard risk |

## Validation Results

- Docs hygiene: `passed` — working-tree and committed base-to-candidate `git diff --check` reported no errors.
- Conflict-marker scan across Markdown: `passed` — no matches.
- Targeted current-doc scans for Windows-from-WSL, conditional Windows CI/tool-install wording, and authorization exceptions: `passed` — no current-authority matches.
- Active-plan routing and both review receipts: `passed`.
- Final status, changed-file, task diff, staged diff, and unresolved-conflict review: `passed` for the final task commit scope.
- Product build/tests: `not applicable` because this task changes documentation policy only and does not alter product code, contracts, build/test files, runtime behavior, or sidecar expectations.

## Manual Blocker And Bypass Ledger

Clear. Windows execution is intentionally outside the WSL-agent boundary, not a bypass or missing proof requirement for this docs-only policy task. No Windows command, Windows-hosted CI route, dependency installation, or fallback validation is authorized or needed.
