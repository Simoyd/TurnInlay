# Task Secondary-Line Regression Plan

## Status

- Phase: planned; implementation has not started.
- Trigger: candidate `41c4ffdda6f773944b4b9b7bc3c5b657ffb55c2a` renders the exact primary `Scout Task — <description> — <status>` row but omits the prior secondary line during a fresh tool-using run and after completion.
- Current acceptance: reopened. The automated component proofs did not establish the observed live Runtime-to-Control behavior.
- Human decisions: none.
- Next action: after conversation compaction and an explicit implementation prompt, identify the first old-versus-new pipeline divergence before editing product code.

## Goal

Restore the previously working Task secondary line without using the operator as a repeated diagnostic loop:

- fresh running tool-using Task: `↳ <tool activity>` or an observed tool-call count;
- fresh completed tool-using Task: `↳ N toolcalls · duration`;
- fresh completed zero-tool Task: duration when authoritative;
- resumed `task_id` Task: intentionally summary-free under the current contract.

Preserve the candidate's known-tool grammar, non-trimming status slot, secure/private/off-UI-thread pagination, exact task binding, structural identities, expansion, focus, accessibility, and navigation unless source evidence proves one of those mechanisms is directly causal.

## User Acceptance

- Diagnose by comparing the last working implementation with the candidate before selecting a fix.
- Do not ask the operator to repeat a manual test/fix/debug loop.
- Automated proof must reproduce and close the live regression before requesting one final visual confirmation.
- If deterministic end-to-end proof cannot reproduce the regression, stop with the exact source/test blocker instead of requesting operator diagnostics.

## Scope

### In scope

- Runtime child event/activity state and completed-summary acquisition.
- Task input classification and exact lifecycle binding.
- `OpenCodeSessionBoundTask.ActivitySummary` creation and publication.
- Controls canonical binding, replacement context, activity selection, render fingerprints, `HasActivitySummary`, and AXAML visibility.
- Real-shaped selected-sidecar event/message/input fixtures and an end-to-end Runtime-to-Control regression.

### Out of scope

- Broad transcript redesign, new chrome, icons, or rows.
- Weakening child privacy, provenance, pagination bounds, or UI-thread isolation.
- Reintroducing child-session-keyed cross-task activity contamination.
- Using manual Windows testing as the diagnostic mechanism.

## Evidence-First Investigation

1. Identify the last pre-candidate commit where the Task secondary line worked.
2. Diff that implementation against `41c4ffd`, concentrating on:
   - `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.cs`
   - `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.ChildTaskAcquisition.cs`
   - `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.ProtocolParsing.cs`
   - `src/OpenCodeAvalonia.Controls/OpenCodeControl.SessionLifecycle.cs`
   - `src/OpenCodeAvalonia.Controls/OpenCodeTaskActivitySummaryProjection.cs`
   - `src/OpenCodeAvalonia.Controls/OpenCodeTranscriptToolReplacementContext.cs`
   - `src/OpenCodeAvalonia.Controls/OpenCodeTranscriptDetailViewItems.cs`
   - `src/OpenCodeAvalonia.Controls/OpenCodeMessageRenderState.cs`
   - `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml`
3. Trace both versions end to end:
   `child event/messages → Runtime activity summary → exact task binding → OpenCodeSessionBoundTask.ActivitySummary → replacement/fingerprint → HasActivitySummary → AXAML secondary row`.
4. Use deterministic selected-sidecar-shaped fixtures to inspect actual task input, child event, and message forms. Do not request operator logs, secrets, or repeated screenshots.
5. Name the first exact divergence or drop before changing implementation.

The stricter `Fresh` / `Supplied` / `Unknown` classification and task-key gating are hypotheses only. The investigation must not assume they are the root cause.

## Implementation Rule

Repair the narrow first divergence by restoring the old working behavior at the correct boundary. Do not replace the secure aggregation design, loosen provenance, or add fallback text that disguises missing Runtime facts.

## Acceptance IDs

- **R1 — Running line:** a fresh exact Task receiving a real-shaped child tool event visibly projects a secondary activity line.
- **R2 — Completed line:** the same fresh tool-using Task visibly projects final toolcalls and duration after completion.
- **R3 — Boundary behavior:** zero-tool and resumed-task behavior matches the current contract.
- **R4 — End-to-end proof:** tests assert the visible row/`HasActivitySummary`, not only Runtime DTOs.
- **R5 — No regression:** privacy, provenance, UI-thread, expansion, focus, navigation, and status behavior remain intact.
- **R6 — Operator burden:** manual Windows validation is one final confirmation only.

## Automated Proof Before Manual Validation

- Add a regression that fails on `41c4ffd` and drives a fresh running real-shaped child tool event through the complete Runtime-to-Control row path.
- Assert the running secondary line and the completed `N toolcalls · duration` line.
- Cover authoritative zero-tool completion and intentionally summary-free resumed tasks.
- Assert `OpenCodeSessionBoundTask.ActivitySummary`, `HasActivitySummary`, visible text, and row refresh/fingerprint behavior.
- Run selected-current-RID sidecar end-to-end proof for the same path.
- Regenerate and inspect `control-tool-projection` at `900x700` and `360x700` with representative running and completed Task rows.
- Run affected focused tests, the canonical fast suite, and every matching transcript/runtime risk group.

## Validation Strategy

Report every result as `passed`, `failed`, `timed out`, `blocked`, `not run`, or `not applicable`. Manual Windows smoke remains `not run` until the automated candidate is green and the operator chooses to perform the single final confirmation.

## Done Ledger

- [x] Recorded the observed live candidate regression.
- [x] Recorded the old-versus-new, evidence-first investigation route.
- [x] Recorded the no-manual-diagnostic-loop requirement.
- [x] Recorded end-to-end automated acceptance and final-only manual confirmation.
- [ ] Identify the last working implementation and first exact divergence.
- [ ] Add a failing end-to-end regression for the candidate behavior.
- [ ] Implement the narrow root-cause repair.
- [ ] Complete focused, fast, risk, selected-artifact, and snapshot proof.
- [ ] Request one final operator visual confirmation if desired.
- [ ] Commit and hand off the validated repair.

## Manual Blocker And Bypass Ledger

- Manual Windows GUI confirmation: operator-owned; not run; final confirmation only.
- Manual testing as diagnosis: explicitly rejected; no bypass allowed.
- Operator logs, secrets, or repeated screenshots: not required and not requested.
- No current implementation blocker or human decision is known.
