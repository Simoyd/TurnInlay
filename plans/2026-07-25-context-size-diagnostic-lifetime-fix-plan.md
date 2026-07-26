# Context Size Diagnostic Lifetime Fix Plan

Date: 2026-07-25

Status: **QA complete; the local task-branch handoff is the commit containing this ledger**

Worktree: `/home/operator/source/repos/worktrees/OpenCodeAvalonia-context-size-diagnostics`

Branch: `ai/context-size-diagnostics`

## Decisions for Review

None. Current upstream event contracts, Runtime ownership, and the existing control contract select one narrow direct repair.

## Blockers

None. Windows-native visual confirmation remains an operator-owned proof checkpoint and is not a local implementation or validation blocker.

## Reported Outcome And Root Cause

The top-right context-size readout may briefly show a token value after a response, then return to `--`. The header binding and control refresh path are correct; Runtime destroys the normalized token fact between two canonical terminal events.

The selected upstream source at `fd6c4532ff4e4400ccf4aa2f2cd9a360cc095745` emits terminal usage in a fixed order:

1. `message.part.updated` for a `step-finish` part carrying cost and tokens;
2. `message.updated` for the same assistant message's final info.

Runtime's step-finish reducer adds the cost/token facts to `OpenCodeMessage.Diagnostics` and publishes the live message. The following info-only message update uses the shared `MessageUpdated` lifecycle transition, reparses the message while retaining its parts, but replaces its diagnostics with a fresh info-derived collection. That removes the part-owned cost/token facts. Controls then performs its normal transcript sync, finds no recognized total/input token diagnostic, and sets `ContextSizeText` back to `--`.

Independent read-only root-cause review `session-id-0034` confirmed the producer order, FIFO delivery, Runtime replacement, current-seam and selected-region sibling reach, control consumer behavior, and the existing test gap. Source-level confidence is very high; a different operator artifact remains the only material live-environment uncertainty.

## Required Outcome

1. Once a canonical step-finish event publishes cost/token diagnostics for a message, a later info-only update for that same message must not erase those part-owned diagnostics.
2. The later message update must still refresh message metadata and info-owned diagnostics such as the finish reason.
3. The same lifetime rule must hold for current-seam messages and selected-region resident/predecessor messages because they share the lifecycle reducer.
4. After a completed provider response, `OpenCodeControl` must retain the latest supported total/input token readout instead of reverting to `--`; percentage formatting remains unchanged when model context-window metadata is available.
5. Initial hydration, reconnect, full-baseline parsing, baseline convergence, message/part removal, and malformed-event fail-closed behavior must remain intact.
6. No upstream sidecar change, public API, snapshot or persistence migration, control-local sticky cache, polling, refresh fallback, sample-host workaround, or visible UI change is introduced.

## Locked Ownership And Compatibility

- `message.updated` owns the message-info projection: role, model/agent metadata, completion information, and info-derived diagnostics.
- `message.part.updated` owns complete part facts; a `step-finish` part owns its normalized cost/token diagnostics.
- The Runtime-owned `OpenCodeMessage` remains the single normalized handoff to Controls. Controls must not reconstruct, cache, or recover raw sidecar usage independently.
- The current control contract in `docs/reference/control-contract.md` already requires the header readout to derive from the latest total/input diagnostic. This repair restores that behavior and does not change the host-facing contract.
- Repo-owned preview API compatibility is not implicated; no public shape change is planned.

## Implementation Plan

### 1. Establish the failing canonical-order proof

In `tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeRuntimeSessionTests.cs`, add a behavior-focused regression that drives the exact selected-upstream order without allowing fake-server transcript projection to hide the event reducer:

1. create or publish the assistant message shell;
2. publish a complete `message.part.updated` step-finish with cost and recognizable total/input token values;
3. prove the live normalized message contains those diagnostics;
4. publish the subsequent complete info-only `message.updated` with its final finish/completion metadata;
5. prove the same message still contains the token/cost diagnostics and now contains the final info-owned facts;
6. capture the relevant changed-state observations, or assert after each synchronized event, so a transient pass followed by deletion cannot satisfy the test.

This is the earliest representative executable proof. It must fail on the current source for the diagnosed reason before the production repair is accepted. Do not use sleeps, route polling, a full refresh, transcript wording, or LLM judgment as the assertion mechanism.

### 2. Repair the shared message-update reducer

In `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.Windowing.cs`, change the existing-message `MessageUpdated` transition so that it combines the newly parsed message-info state with the existing part-derived diagnostic state instead of replacing the entire diagnostic collection.

The implementation must:

- retain canonical step-finish cost/token diagnostics already attached to the message;
- apply the newest info-owned diagnostic value when the update supplies the same info-owned key, avoiding duplicate or stale finish entries;
- preserve deterministic bounded ordering and existing immutable/read-only message collections;
- leave new-message `MessageUpdated`, part update/removal, message removal, and full-message parsing behavior unchanged;
- avoid a second usage cache, new synchronization primitive, parser fallback, or special case in `OpenCodeControlViewModel`.

Use the narrowest local realization that expresses diagnostic ownership. Do not broaden the change into a generic diagnostic framework unless the failing proof establishes a real additional requirement.

### 3. Close directly reached Runtime siblings

Add focused proof that a selected-region resident or predecessor message using the same lifecycle transition also retains loaded/step-finish diagnostics after an info-only message update. Keep this at the shared reducer boundary; do not change selected-region classification or presentation semantics.

Rerun the existing `FullRefreshPreservesTokenDiagnosticsAfterLiveMessageUpdate` regression to retain the complementary message-update-then-baseline/step-finish direction. Inspect baseline-overlap behavior during implementation; add a new overlap regression only if the direct repair changes or exposes convergence behavior not already proven by the exact-order and existing refresh tests.

### 4. Prove the observable control and selected artifact path

- Rerun the focused Controls context-header tests, especially `ContextHeaderUpdatesFromInputTokenDiagnosticOnTranscriptChange`, to preserve extraction, formatting, notification, and binding behavior without changing Controls source.
- Extend the narrowest existing selected-sidecar fake-provider smoke in `OpenCodeRuntimeSmokeTests.cs` to assert that, after the session reaches `Ready`, the final assistant message still carries the positive terminal input/total diagnostic emitted by the current provider fixture. This proves the supported artifact's actual canonical part-then-message sequence, not response meaning.
- Do not contact an external provider or ask an LLM to judge output. The repo-local deterministic fake provider and selected current-RID custom sidecar are sufficient artifact proof.

## Documentation Reconciliation

- Update `docs/architecture/current-state.md` with the narrow Runtime truth that part-derived terminal usage diagnostics survive subsequent info-only message updates.
- Update `plans/README.md` so this plan is the current context-header diagnostic-lifetime repair and the May context-header plans remain historical evidence for earlier key-recognition and refresh-merge defects.
- Do not change `docs/reference/control-contract.md` unless implementation discovers an actual host-visible contract change; its current context-size requirement already describes the intended behavior.
- No transcript-projection, product-boundary, API-compatibility, or decision document change is expected.

## Validation Plan

Run from the assigned implementation worktree in this order:

```bash
bash scripts/run-fast-tests.sh --filter "FullyQualifiedName~FinalMessageInfoUpdatePreservesStepFinishDiagnosticsAndRefreshesMetadata"
bash scripts/run-fast-tests.sh --filter "FullyQualifiedName~SelectedRegionMessageUpdateRetainsLoadedStepFinishDiagnostics"
bash scripts/run-fast-tests.sh --filter "FullyQualifiedName~FullRefreshPreservesTokenDiagnosticsAfterLiveMessageUpdate"
bash scripts/run-fast-tests.sh --filter "FullyQualifiedName~ContextHeader"
dotnet build OpenCodeAvalonia.sln -m:1
bash scripts/run-fast-tests.sh
bash scripts/run-slow-tests-with-sidecar.sh --filter "FullyQualifiedName~CustomSidecarArtifactSourceCutConvergesInSelectedEventTopology"
bash scripts/run-slow-tests-with-sidecar.sh --filter "Risk=RuntimeSidecar"
```

If a test fails, fix the defect, rerun that exact test by fully qualified name, then rerun its owning required route. The selected-sidecar exact smoke is the strategy-falsification gate: if the supported artifact does not deliver or retain the diagnosed terminal usage sequence, stop contingent expansion and reassess the artifact/event evidence rather than adding fallback machinery.

Complete final hygiene with:

```bash
git diff --check
rg "^(<<<<<<<|=======|>>>>>>>)" src tests docs plans -g "*.cs" -g "*.md"
git status --short
git diff --name-only
git diff --stat
```

Windows-native Zellij visual confirmation should verify that the top-right value remains after a simple completed response, but report it as `not run` until an operator performs it from a separate Windows-native context. Never invoke Windows interop from WSL.

## QA Validation Results

Completed 2026-07-26 from the assigned WSL task worktree:

| Proof | Result | Evidence |
| --- | --- | --- |
| Pre-fix canonical-order falsifier | **failed as expected** | With only the inherited production hunk reversed, `FinalMessageInfoUpdatePreservesStepFinishDiagnosticsAndRefreshesMetadata` failed 0/1 because the final diagnostics collection contained only `finish=stop`; the usage assertion failed. The production file was then restored to the inherited candidate exactly. |
| Post-fix canonical-order regression | **passed** | 1/1; synchronized transcript observations prove cost/input/output after `step-finish`, retention after final info, current singular `finish=stop`, stale `finish=tool-calls` removal, metadata refresh, and read-only diagnostics. |
| Selected-region shared reducer regression | **passed** | `SelectedRegionMessageUpdateRetainsLoadedStepFinishDiagnostics` passed 1/1; loaded part-owned cost/input/output survive an info-only update while omitted finish clears and metadata refreshes. |
| Complementary full-refresh direction | **passed** | `FullRefreshPreservesTokenDiagnosticsAfterLiveMessageUpdate` passed 1/1. |
| Controls ContextHeader coverage | **passed** | All 3 `ContextHeader` tests passed; Controls source remained unchanged. |
| Solution build | **passed** | `dotnet build OpenCodeAvalonia.sln -m:1`: 0 warnings, 0 errors. |
| Canonical fast suite | **passed** | Final rerun: 2,441 passed, 8 existing platform/fixture skips, 0 failed. The first broad run had one unrelated Avalonia.Headless thread-ownership failure in `WorkspaceHeaderSelectHoverIsNeutralizedWhileCloseHoverStaysDistinct`; its exact unchanged rerun passed 1/1 before the complete broad rerun passed. |
| Exact selected-sidecar topology smoke | **passed** | `CustomSidecarArtifactSourceCutConvergesInSelectedEventTopology`: 2/2 for advanced and managed topology, including a positive final input/total diagnostic after `Ready`. |
| Full `Risk=RuntimeSidecar` | **passed** | 66/66. |
| Windows-native visual confirmation | **not run** | Operator-owned separate Windows-native checkpoint; no Windows interop was invoked. |
| External provider / LLM proof | **not applicable** | The selected custom sidecar used the deterministic local fake OpenAI-compatible provider; no provider/LLM response evaluation occurred. |

Selected artifact provenance: app-local `linux-x64` custom sidecar `1.16.2-avalonia.dev`, stamp identity `6B1729BEDB981753D0E67E481EC0CDA1B2817A0A285203DFD5C2D7178D218A50`, parent gitlink and initialized upstream commit both `fd6c4532ff4e4400ccf4aa2f2cd9a360cc095745`. Validation introduced no gitlink change.

Artifact evidence manifest (ignored validation output, not intended for commit): the regular executable at `samples/OpenCodeAvalonia.DebugHost/bin/Debug/net10.0/runtimes/linux-x64/native/opencode` was 150,489,216 bytes, mode `0755`, SHA-256 `8b5a4c3d9b1f5b12a8a056fe29461808f11707e56d6ecd948ab833d5e2447f7a`; its regular provenance stamp at `samples/OpenCodeAvalonia.DebugHost/bin/Debug/net10.0/runtimes/linux-x64/native/opencode-dev-sidecar.stamp.json` was 6,850 bytes, mode `0600`, SHA-256 `a1c7679e971f280b5a2ba83e9a363a7d523ac5b65bd7b4f8a83a8536076fd08e`. The stamp records the selected version/RID/gitlink/upstream/identity above; this committed plan is the immutable manifest snapshot location. Any later byte or stamp change stales this artifact-dependent proof.

## Acceptance And Completion

- The exact upstream-order Runtime regression fails before the fix and passes afterward.
- Every Runtime notification after the first terminal token fact retains that fact unless the owning message/part is canonically removed or replaced by newer authoritative part data.
- Final message metadata and finish diagnostics still update normally.
- Current-seam and selected-region shared-reducer paths are covered.
- The existing refresh-direction regression and context-header extraction/formatting tests remain green.
- Selected current-RID sidecar proof reaches `Ready` with terminal token diagnostics still present.
- No new state owner, fallback, polling, public API, persistence shape, upstream/gitlink change, sample workaround, or visible affordance is added.
- Current docs and plan routing match the final implementation.
- Solution build, canonical fast suite, matching selected-sidecar exact smoke, and full `Risk=RuntimeSidecar` group are honestly recorded.
- Final scope/security/hygiene review passes and QA creates the required local task-branch handoff commit; publication, merge, and cleanup require separate authorization.

## Done Ledger

- [x] Read repository authority, current implementation truth, control contract, historical context-header plans, and validation policy.
- [x] Trace the selected upstream producer through Runtime reduction, normalized diagnostics, control extraction, and the displayed `--` outcome.
- [x] Obtain independent read-only root-cause and sibling/test-gap review.
- [x] Allocate the exclusive planning worktree from fetched `origin/dev` and create this implementation-ready plan.
- [x] Add and demonstrate the failing exact canonical-order Runtime regression.
- [x] Repair diagnostic ownership in the shared existing-message update transition.
- [x] Add selected-region sibling proof and retain existing refresh/convergence proof.
- [x] Add selected-sidecar terminal diagnostic proof and rerun focused Controls context tests.
- [x] Reconcile current-state and plan-routing documentation.
- [x] Run focused, build, canonical fast, and matching selected-sidecar validation.
- [x] Perform final diff/security/hygiene review and create the local task-branch handoff commit containing this ledger.
- [x] Record Windows-native visual confirmation as `not run` without substituting WSL evidence.

## Manual Blocker And Bypass Ledger

| Item | State | Completion effect | Bypass |
| --- | --- | --- | --- |
| Windows-native Zellij visual confirmation | operator-owned; **not run** | No Windows UI claim; local implementation completion remains available | none; deterministic Runtime/Controls plus selected-sidecar proof are not labeled Windows visual proof |
| External provider / LLM response | **not applicable** | No claim about model response quality or external-provider behavior | repo-local deterministic fake provider through the selected sidecar; no model-response evaluation |
| Selected current-RID custom sidecar | **passed** for exact smoke and full `Risk=RuntimeSidecar` | Matching artifact/event proof is complete for WSL `linux-x64` | none |
| Publication, merge, protected-root sync, and cleanup | not authorized and not attempted | Local validated task commit is the implementation handoff; remote closeout remains separate | none |

## Expansion Options

None currently. A public context-usage API, control-local usage cache, raw diagnostic export, extra refresh route, provider-specific parser, or context estimator would be unsupported expansion unless new evidence disproves the direct Runtime lifetime repair.

## Handoff

Implementation, tests, documentation, selected-artifact proof, full required validation, and final hygiene are complete in the retained task worktree. The task-branch commit containing this ledger is the durable local handoff. Publication, merge, protected-root synchronization, and cleanup were not authorized and were not attempted.
