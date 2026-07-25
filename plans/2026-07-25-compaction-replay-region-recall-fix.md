# Compaction Replay Region Recall Fix Plan

Date: 2026-07-25

Status: **complete; implementation, QA, validation, and local task-branch handoff recorded**

Authority: Candidate B in `plans/2026-07-21-transcript-history-architecture-plan-final.md` remains the sole transcript-history behavioral authority. This plan repairs one verified selected-region convergence gap and its directly reached ownership siblings. It does not create C7, add another body authority, change the compact-region protocol, alter visible UI, or authorize replay/polling/fallback machinery.

## Decisions for Review

None. The current contracts and persisted evidence select one narrow direct repair.

## Blockers

None. Windows-native confirmation remains an operator-owned proof checkpoint rather than an implementation or local-completion blocker.

## Verified Incident And Root Cause

Read-only structural inspection of the affected managed-WSL SQLite state established that persisted data is coherent:

- exactly two completed compact-region catalog rows exist for the affected session;
- the failing replay is physical row 2 of the second region, after the first summary and before the second marker;
- that replay correctly names the first marker as owner and references an existing same-session source message;
- the second region's catalog count is 114 physical / 113 semantic, and its body contains exactly one replay, no continuation, and no compaction marker part;
- no transcript text, summary preview, session title/path, auth, provider data, or logs were inspected.

The failure occurs only after the operator expands the second `Compacted` disclosure. `RunSelectedRegionAcquisitionAsync(...)` loads the correct body, then calls `ConvergeBaselineWithLiveState(...)` in exact-scope mode before the selected-region classifier runs. Exact-scope snapshots carry no current-seam catalog, and compact-region bodies exclude their boundary marker. The shared convergence helper nevertheless unconditionally constructs and semantically classifies `Baseline.CurrentRows`; owner resolution therefore yields no marker and rejects the valid replay's first-marker ownership. The later selected-region classification already computes the correct owner from the preceding descriptor, but the premature classification throws before execution reaches it. Runtime catches that exception as selected-region `Error`, and Controls displays its message inline as seen in the report.

## Required Outcome

1. Expanding any later completed region containing canonical replay rows loads `Complete` and projects each valid replay with the preceding descriptor marker as owner.
2. Canonical synthetic continuation rows in the same position remain hidden without causing recall failure.
3. Exact selected-region and predecessor convergence merge physical message/part/event state only; they do not synthesize or validate current-seam semantic rows.
4. Current-seam convergence retains its existing visibility cut, strict coherent-summary validation, replay/continuation ownership checks, and fail-closed malformed-data behavior.
5. A compaction marker's semantic identity is always its containing message ID, never its distinct part ID, including the no-catalog live current-seam fallback.
6. No database migration, persisted-conversation repair, upstream sidecar change, public API change, compatibility shim, retry, polling path, alternate body loader, or visible UI change is introduced.

## Implementation Shape

### 1. Separate exact-scope merge from current-seam projection

In `OpenCodeRuntimeSession.Windowing.cs`, keep `ConvergeBaselineWithLiveState(...)` as the one physical convergence mechanism, but make its semantic publication conditional on scope:

- when `exactScopeMessageIds` is `null`, retain the current catalog visibility cut and `Baseline.CurrentRows` classification unchanged;
- when `exactScopeMessageIds` is present, return the converged messages, part IDs, replay-source existence, revisions, and staged convergence mutations without calling `ResolveCurrentSemanticOwnerMarkerId(...)` or `OpenCodeTranscriptSemanticClassifier.Classify(...)` and without replacing `Baseline.CurrentRows`;
- do not add an owner-guessing fallback, second classifier, retry, or separate selected-region merge implementation.

`RunSelectedRegionAcquisitionAsync(...)` must remain the sole semantic owner of selected-body classification after convergence. It already resolves the selected descriptor's preceding catalog marker and validates the body count and semantic count. The separately loaded predecessor-summary convergence remains physical-only and continues through its existing dedicated summary validation/projection path.

### 2. Correct the reached marker-identity sibling

In protocol parsing and current-seam fallback ownership:

- represent a compaction marker by the containing message identity supplied to `TryParseMessagePart(...)`, not the compaction part's `id`;
- preserve the part ID only in the existing part-ID inventory used for lifecycle/revert mechanics;
- keep catalog descriptor marker identity authoritative whenever a visible completed descriptor exists;
- retain strict rejection when replay/continuation metadata is missing, contradictory, or points at the wrong settled marker.

Audit controlled fake-server fixtures that currently align marker part IDs with replay owner IDs. Update only the reached compaction protocol fixtures so marker message and part identities are realistically distinct; do not sweep unrelated fixtures.

## Proof Plan

### Focused Runtime regressions

Add a behavior-focused selected-region test using two completed descriptors:

- region 1 contains the canonical replay source and ends at marker message `C1`, whose compaction part ID is deliberately different;
- region 2 starts with summary `S1`, contains replay `R` owned by `C1`, contains a synthetic continuation also owned by `C1`, and ends before marker message `C2`;
- selecting region 2 must publish `Complete`, preserve descriptor physical/semantic counts, project `R` with its source stable identity, suppress the continuation, retain predecessor summary continuity once, and publish no recall error;
- collapse/reselect must reproduce the same result without duplicate rows or stale residency.

Add or extend a focused live/current-seam test where a compaction message ID differs from its compaction part ID and a canonical replay arrives before catalog authority is resident. The fallback must use the message marker identity and must not fault. Preserve the existing contradictory-owner classifier test to prove settled malformed metadata still fails closed.

Exercise the continuation sibling either in the same selected-region regression or a narrowly separate case if one test would obscure which invariant failed. Do not use transcript wording, model output, sleeps, retries, or LLM judgment as assertions.

### Existing proof surfaces to rerun

- the exact new Runtime regressions;
- existing two-compaction summary/predecessor selection, catalog invalidation, selection retirement/reselection, replay classification, and continuation suppression tests;
- focused Controls compaction-disclosure projection tests to prove `Loading` → `Complete` still renders through the existing nested template and existing explicit `Error` projection remains available for genuine failures;
- a solution build and the canonical fast suite;
- the helper-driven `Risk=RuntimeSidecar` group because the corrected Runtime path consumes the supported selected-sidecar message/catalog routes, while fake-server proof remains the deterministic race/identity proof.

Use repository-owned routes from the implementation worktree:

```bash
bash scripts/run-fast-tests.sh --filter "FullyQualifiedName~<new exact regression>"
dotnet build OpenCodeAvalonia.sln -m:1
bash scripts/run-fast-tests.sh
bash scripts/run-slow-tests-with-sidecar.sh --filter "Risk=RuntimeSidecar"
```

If any test fails, repair the defect, rerun that exact test by name, then rerun its owning required route. Report Windows managed-WSL visual confirmation as `not run` until the operator re-expands the affected second region from a Windows-native host build; never invoke Windows interop from WSL.

## Documentation And Contract Reconciliation

- Update `docs/architecture/current-state.md` to record that exact selected-region convergence is physical-only and replay/continuation ownership is classified once with the preceding descriptor marker.
- Update `docs/reference/transcript-projection.md` to make the selected-region ownership rule and automatic-overflow replay recall behavior explicit.
- Update `plans/README.md` to route this verified recall repair as the current narrow follow-up to the Candidate B and 2026-07-24 summary ledger.
- Update `docs/reference/control-contract.md` only if implementation changes a host-visible contract; the expected direct repair should require no public-contract edit.
- Record any discovered broader behavior change rather than silently expanding this plan.

Final reconciliation updated `docs/architecture/current-state.md`, `docs/reference/transcript-projection.md`, and `plans/README.md`. `docs/reference/control-contract.md` was not changed because no host-visible API or lifecycle contract changed. Controls retained the existing nested selected-region `Loading`/`Complete`/`Error` projection without source or visible-UI changes.

## Final Validation Evidence

All commands ran from the retained WSL task worktree on the final product/test candidate. Product proof remained deterministic and did not contact a provider or LLM.

| Proof | Result |
| --- | --- |
| `bash scripts/run-fast-tests.sh --filter "FullyQualifiedName~OpenCodeAvalonia.Runtime.Tests.OpenCodeRuntimeSessionTests.CompletedCompactionsProjectNewestSummaryTopLevelAndPredecessorOnceInSelectedRegion"` | passed 1/1; Runtime test duration 574 ms |
| `bash scripts/run-fast-tests.sh --filter "FullyQualifiedName~OpenCodeAvalonia.Runtime.Tests.OpenCodeRuntimeSessionTests.NoCatalogLiveCompactionUsesContainingMessageIdentityForReplayOwnership"` | passed 1/1; Runtime test duration 406 ms |
| Focused reached Runtime classifier/current-seam/coherent-summary/catalog/selected-residency filter | passed 28/28; Runtime test duration 986 ms |
| Focused reached Controls selected loading/complete/error projection filter | passed 3/3; Controls test duration 2 s |
| `dotnet build OpenCodeAvalonia.sln -m:1` | passed; 0 warnings, 0 errors; 45.44 s build / 45.689 s wall |
| `bash scripts/run-fast-tests.sh` | passed; Core 34, Runtime 1,372 with 8 expected platform skips, Controls 547, DebugHost 85, Zellij 327, LSP Broker 13, LiveSmoke 24; 2,402 passed total; 3m36.965s wall |
| `bash scripts/run-slow-tests-with-sidecar.sh --filter "Risk=RuntimeSidecar"` | passed 66/66 against the verified current portable artifact-RID app-local sidecar; 63 s test phase / 1m16.196s wall |
| Windows managed-WSL visual re-expansion | not run; operator-owned Windows-native checkpoint, not a blocker |
| External provider / LLM proof | not applicable and not run; no provider/model-output claim is part of this deterministic repair |

## Acceptance And Completion

- The affected valid second-region shape is deterministic in tests and no longer enters selected-region `Error`.
- Replay and continuation siblings are covered with realistic distinct marker message/part identities.
- Exact-scope convergence performs no current-seam semantic classification.
- Current-seam strict authority and malformed-data rejection remain covered.
- Runtime and Controls require no new public API, visible affordance, or persistence shape.
- Required docs match the final source behavior.
- Focused tests, solution build, canonical fast, and matching slow risk proof are honestly recorded.
- Final diff/hygiene review finds no transcript content, local database material, credentials, generated noise, or unrelated changes.
- Normal implementation closeout creates the required local task-branch commit; publication, merge, and cleanup occur only after separate authorization.

## Done Ledger

- [x] Verify the affected database structure read-only without inspecting transcript or secret-bearing content.
- [x] Trace the exact selected-region producer-to-inline-error path and close the replay/continuation and marker-identity sibling inventory.
- [x] Create this implementation-ready plan in an exclusive planning worktree from current `origin/dev`.
- [x] Transfer the retained planning worktree sequentially through terminal, quiescent source and QA owners.
- [x] Add deterministic selected-region replay/continuation/reselection and distinct marker-message/part-ID regressions.
- [x] Repair exact-scope convergence and marker-message identity without alternate machinery.
- [x] Run focused Runtime and Controls proof; no additional production defect was exposed.
- [x] Update current truth, transcript projection, and plan routing; public contract docs were not reached.
- [x] Run solution build, canonical fast, and helper-driven `Risk=RuntimeSidecar` validation.
- [x] Perform final scope/security/hygiene review and create the local task-branch handoff commit.
- [x] Record Windows managed-WSL re-expansion as operator-owned and not run from WSL.

## Manual Blocker And Bypass Ledger

| Item | State | Completion effect | Bypass |
| --- | --- | --- | --- |
| Affected persisted conversation | inspected structurally read-only; no mutation needed | Establishes exact incident shape but is not committed test data | deterministic synthetic structural regression; no raw-database fixture |
| Windows managed-WSL visual confirmation | not run from WSL; operator-owned | No Windows UI claim until separately performed; local completion is unaffected | none; WSL tests are not a Windows substitute |
| External provider / forced automatic overflow | not applicable and not run for this deterministic code repair | No claim about provider/model output; selected-sidecar route proof passed | structural replay/continuation fixtures plus supported sidecar risk tests, not LLM evaluation |
| Publication, merge, and cleanup | not authorized and not run | Local validated task commit is complete; remote closeout remains outside this packet | none |

## Expansion Options

None currently. Database backfill/repair, a new diagnostic surface, additional replay transport, or compatibility behavior would be unsupported expansion because the persisted incident data is already valid and the defect is local to Runtime recall projection.

## Handoff

Implementation and QA are closed for the reported incident: exact-scope convergence is physical-only, marker semantics use containing message identity, selected replay/continuation ownership is classified once, reached Controls behavior is unchanged, deterministic and selected-sidecar proof passed, and the normal local task-branch commit is the durable handoff. Publication, merge, integration, and cleanup were not authorized or performed.
