# Durable Compaction Incident Trace Implementation

Date: 2026-07-21

Status: implementation and local validation complete; diagnostics-only behavior is implemented, product convergence/archive repair remains out of scope, and publication is deferred until explicitly authorized.

## Goal

Implement one durable, sanitized, end-to-end incident trace for every host-initiated Compact action so a single intermittent failure identifies the first divergent layer across sidecar production, global-event transport, shared-hub delivery, Runtime state/refresh convergence, control synchronization, and transcript projection. Verify the final candidate with deterministic tests and exact-sidecar Live Smoke within fifty provider prompt submissions.

## User Acceptance Contract

- No additional UI, panels, dialogs, controls, or visible chrome.
- The Zellij SampleHost automatically produces durable diagnostic log files.
- A trace is armed before `/summarize` and survives forced host-process termination without clipboard use.
- The same Compact action and actual product events are causally identifiable at each observed layer; timestamps alone are not treated as causal ordering.
- The trace identifies the exact Runtime false-active reason and every predicate that accepts, rejects, retries, or downgrades a transcript window.
- Archive-row removal/restoration is recorded as a transition, not inferred from a later snapshot.
- The affected pane has full detail; other started panes sharing the same hub contribute content-free subscriber/state summaries only.
- Logs exclude prompts, summaries, transcript/reasoning text, tool content, credentials, headers, endpoints, paths, provider/account/model/agent identifiers, raw payloads/status/error text, process arguments, and raw/stable identities.
- No Runtime convergence, archive projection, retry, timeout, polling, fallback, or sidecar product repair is included.

## Decisions For Review

### D1 — File-only diagnostics

- **State:** used.
- **Choice:** structured JSON Lines incident files plus a compact machine-readable manifest; no new UI.
- **Primary route:** automatic recording; the existing diagnostics hotkey may later seal/export but is not required for evidence capture in this work unit.
- **Visible semantics:** none.

### D2 — Correlation model

- **State:** used.
- **Choice:** one incident-local Compact action token, incident-local opaque event/subscriber/Runtime/control/pane tokens, actual hub connection epoch/event ordinal, and monotonic per-recorder sequences. Explicit cause-token lists join refresh, notification, sync, and projection records.
- **Rationale:** asynchronous observer timestamps and aggregate counts cannot prove actual product-path delivery.
- **Action-token boundary:** `ocac-` plus 24 lowercase hexadecimal digits (96 random bits). Tokens below, above, or outside that exact grammar are rejected before any file lookup or recorder activation; the token is causal identity, not authentication, inside the trusted local host/sidecar boundary.

### D3 — Persistence shape

- **State:** used.
- **Choice:** append-only sanitized sidecar producer fragment in the selected mutable sidecar state scope and append-only host fragment in the host-owned diagnostics root. The host incorporates the sidecar fragment snapshot into the final incident packet when available; independently persisted fragments remain valid recovery evidence when final assembly is interrupted.
- **Durability envelope:** forced process termination only; machine/power-loss durability is excluded.
- **Write behavior:** event-defined milestone records are flushed before advancing the recorder's `persistedThroughSequence`.

### D4 — Scope

- **State:** used.
- **Choice:** full trace for each host-initiated manual Compact action; lightweight lifecycle/queue/state/window summaries for all started panes on the same shared hub. Automatic provider-triggered compaction without a host action token is excluded from this MVP.

### D5 — Retention and limits

- **State:** used.
- **Choice:** no automatic deletion and no arbitrary incident record/report byte truncation in the MVP. The durable schema records only allowlisted causal milestones rather than raw/high-volume payloads. Existing transport/product safety limits remain unchanged and are recorded when they affect an incident.
- **Control ownership:** trusted local SampleHost/operator, one writer per incident fragment.
- **Impact:** diagnostics storage grows with Compact actions until operator/host cleanup; no silent evidence loss is accepted.
- **Promotion condition:** add bounded retention only when a host storage policy or release requirement defines units, ownership, and below/at/above behavior.

### D6 — Live Smoke prompt ceiling

- **State:** used.
- **Units:** provider prompt submissions.
- **Choice:** maximum 50 prompts for this implementation validation campaign. The existing repeated-compaction scenario consumes four prompts per run; no more than twelve complete invocations (48 prompts) are permitted, with two prompts left unusable for another complete run.
- **Breach behavior:** do not start a run that would exceed 50; operationally inconclusive runs still count if a provider prompt was submitted.

### D7 — Host root fallback and sidecar-fragment fetch boundary

- **State:** used.
- **Host root:** Zellij SampleHost uses the shell-state environment root when available, otherwise the platform local-app-data root, and only when that API returns no root uses the OS temp root. All resolved roots are fully qualified; diagnostics never fall back into the selected workspace.
- **Sidecar fetch limit:** fragment retrieval reuses Runtime's existing 80 MiB large-document byte/code-unit/normalized-memory and JSON-complexity boundary. Below the boundary, allowlisted records are imported; at or above it, host import records a categorized failure without truncation while the independently persisted sidecar fragment remains recovery evidence.
- **Control ownership:** host root is host-owned; the transport ceiling is an existing Runtime safety boundary applied to the new route.
- **Impact:** no silent partial packet is accepted and Compact behavior is unchanged.

## End-To-End Mechanism Map

1. **Compact admission:** `OpenCodeControl` invokes `IOpenCodeRuntimeActionSession.ExecuteRuntimeActionAsync(Compact)`; Runtime creates the incident/action token before `/summarize` and records command admission/request outcome.
2. **Sidecar producer:** summarize enters run-state busy, creates/processes compaction, completes the summary, publishes `session.compacted`, reconciles the transcript index, publishes `session.transcript.reconciled`, and transitions idle. The producer recorder captures these semantic milestones and passive index/window facts without invoking index work.
3. **Sidecar transport:** EventV2 publication, bridge/GlobalBus observation, global-event queue/write, and disconnect/failure records retain the action/event token.
4. **Shared hub:** parse assigns/retains actual event identity plus connection epoch/ordinal; routing records candidate/selected subscriber tokens, actual enqueue result, queue/dequeue/callback completion, subscriber generation/lifecycle, and applied watermark.
5. **Runtime acceptance/state:** Runtime records generation/session/directory checks, status parse/revision, terminal phase, idle acceptance/rejection, `_upstreamBusy`, exact state-reason predicate vector, and resulting public state/cancelability.
6. **Refresh/merge:** each causal trigger and coalesced cause set is retained; each transcript-window attempt records returned safe window facts; merge records every downgrade predicate and before/returned/after window state.
7. **Runtime notification/control sync:** Runtime state/window revisions and cause tokens flow through notification publication, observer dispatch, control sync queue/flush, and sampled post-sync state.
8. **Projection:** projection records complete/stale/ineligible path, prior/new descriptor and Compacted-row tokens, apply mode, and exact removed/restored rows.
9. **SampleHost coordination:** pane/control/Runtime/subscriber tokens are mapped without raw IDs; affected-pane detail and same-hub sibling summaries are written to the host incident file.
10. **Recovery/completeness:** every fragment records schema/build provenance, armed-before-action state, sequence range, persisted watermark, omitted/dropped ranges, finalization state, and classification coverage. Missing required ranges mark only the affected edge inconclusive.

## Root-Cause Classification Contract

| Class | Decisive evidence |
| --- | --- |
| A — sidecar producer/publication | producer does not reach terminal/index-complete state or an expected semantic publish fails |
| B — sidecar global route | publication succeeds but the same event token does not pass bridge/GlobalBus/global-route output |
| C — hub/subscriber | hub receives the event but the affected subscriber is not selected/enqueued/dequeued/applied |
| D — Runtime state | callback receives the event but Runtime rejects it or selects a false-active state reason |
| E — Runtime refresh/merge | sidecar returns a complete descriptor window but Runtime retries, discards, or downgrades it |
| F — Runtime/control sync | Runtime is correct but the same/newer revision is not applied by the control |
| G — projection/UI | control samples the relevant Runtime revision and projection removes the archive rows |

An incident may classify multiple mechanisms. A required recorder armed late, truncated, or not persisted yields `inconclusive:<edge>` rather than a guessed classification.

## Planned Code Surfaces

### Upstream custom sidecar

- `packages/opencode/src/diagnostic/`: add the narrow compaction incident recorder and sanitized fragment model.
- `packages/opencode/src/server/routes/instance/httpapi/handlers/session.ts`: bind Compact correlation at `/summarize` and expose passive diagnostic fragment retrieval through the existing diagnostics boundary.
- `packages/opencode/src/session/{run-state.ts,status.ts,compaction.ts,transcript-index.ts,prompt.ts,transcript-window.ts}`: record producer milestones/passive facts without changing product behavior.
- `packages/opencode/src/{event-v2-bridge.ts,bus/global.ts,server/routes/instance/httpapi/handlers/global.ts}`: retain action/event causal identity through publication and global transport.
- Matching upstream deterministic tests.

### Reusable parent product

- `src/OpenCodeAvalonia.Runtime/OpenCodeGlobalEventHub.cs`: actual-path event/subscriber lifecycle and enqueue/dequeue/application records.
- `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession*.cs`: Compact trace admission, sidecar fragment capture, exact state reason, refresh-attempt/merge predicate records, notification lineage, and structured export.
- `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeDiagnostics.cs`: sanitized immutable trace records/packet DTOs.
- `src/OpenCodeAvalonia.Controls/OpenCodeControl*.cs` and `OpenCodeControlViewModel*.cs`: control sync/projection transition lineage and structured export without visible changes.
- `samples/OpenCodeAvalonia.ZellijSampleHost/`: durable incident-file coordination and same-hub pane mapping; no new UI.
- `tools/OpenCodeAvalonia.LiveSmoke/`: configure a run-local diagnostics root and assert two Compact incident files contain healthy causal continuity plus the reproduced archive-row regression transition.
- Matching Runtime, Controls, SampleHost, and Live Smoke deterministic tests.

### Documentation

- Update `docs/architecture/current-state.md` with the implemented trace and its non-repair status.
- Update relevant diagnostics/test-selection playbook content when commands or artifact locations change.
- Route this implementation record from `plans/README.md`.

## Validation Plan

1. Upstream focused deterministic tests for action-token binding, producer milestones, passive snapshot behavior, redaction, persistence, and global-route continuity.
2. Parent focused Runtime tests for hub target enqueue/application, status reason, refresh attempt/merge predicates, notification lineage, and structured completeness.
3. Controls tests for projection row removal/restoration transitions and no visible UI changes.
4. SampleHost tests for run-local durable file creation, affected-pane plus sibling-summary scope, redaction, interrupted-finalization recovery, and no clipboard dependency.
5. Build appropriate changed projects.
6. `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1`.
7. Matching sidecar-aware slow risk group(s) through `bash scripts/run-slow-tests-with-sidecar.sh --filter "Risk=<area>"` when identified by `docs/playbooks/test-selection.md`.
8. Exact selected-sidecar repeated-compaction Live Smoke, serially, using no more than 50 provider prompts. Require both final two-region success and durable incident evidence proving the transient archive-row regression rather than masking it with eventual-count waits.
9. Final source/diff/secret/conflict/generated-artifact review and clean local upstream plus parent handoff commits.

## Live Smoke Prompt Ledger

Authorized ceiling: 50 provider prompt submissions.

| Attempt | Evidence | Prompts | Cumulative | Outcome |
| --- | --- | ---: | ---: | --- |
| 1 | `artifacts/live-smoke/20260721-220109799-7a4b59b8` | 0 | 0/50 | launch failed before provider startup because the exact sidecar root was not supplied; no prompt submitted |
| 2 | `artifacts/live-smoke/20260721-220123989-6950ad84` | 2 | 2/50 | first Compact completed and persisted host plus independent sidecar fragments, then the 180-second evidence gate timed out because the typed `/debug/compaction-incident` API and handler were not attached to the server route tree; host capture categorized the UI fallthrough response as invalid data |
| 3 | `artifacts/live-smoke/20260721-222100421-51556f8f` | 4 | 6/50 | passed against exact selected source `377fb565...`; both Compact incidents have complete A–G coverage, successful sidecar capture, no omitted/dropped ranges, and durable row removal/restoration evidence |

## Done Ledger

- [x] Preserve the user-authorized diagnostics-only scope, no-UI requirement, SampleHost requirement, and fifty-prompt ceiling.
- [x] Preserve the complete producer-to-projection mechanism map and A–G classification contract.
- [x] Adopt file-only, causal-token, forced-termination durability, cross-pane summary, no-auto-deletion, and no-arbitrary-truncation decisions.
- [x] Implement and locally commit the upstream sidecar fragment plus type correction at `5eea8c3f763f782a9e755fa6e3291b98766b5e2e`, then register its authenticated global diagnostics route at `377fb56542b65f1a0f16da53fd713e3c05148a94` after exact Live Smoke exposed the missing route-tree attachment.
- [x] Record the evolving exact upstream gitlink and operational pins in parent commits `c629055e`, `69dcccb7`, and final route-corrected candidate `190229f8`.
- [x] Implement parent Runtime/hub trace, sidecar import, structured JSONL, and coverage/classification manifest.
- [x] Implement control projection row transitions and automatic SampleHost durable root coordination without UI changes.
- [x] Extend repeated-compaction Live Smoke to require two complete A–G packets and the row removal/restoration transition.
- [x] Add focused Runtime, hub, Controls, SampleHost, and Live Smoke deterministic tests and current documentation.
- [x] Build and run focused/fast/required slow validation.
- [x] Run exact-sidecar Live Smoke within 50 prompts and update the ledger.
- [x] Inspect the final candidate and create clean local upstream and parent handoff commits.

Focused validation completed on the current parent source candidate:

- Runtime/Controls/Zellij SampleHost/Live Smoke project builds: passed with 0 warnings/errors.
- Runtime recorder/action/hub tests: 4 passed.
- Controls compaction projection tests: 2 passed.
- Zellij SampleHost root propagation test: 1 passed.
- Live Smoke incident gate test: 1 passed.
- Upstream `git diff --check`: passed before upstream commit.
- Upstream Bun unit test: 2 passed. Upstream typecheck reached only the three pre-existing unrelated failures in `src/mcp/index.ts`, `src/tool/task.ts`, and `test/session/compaction.test.ts`; the compaction incident source has no remaining typecheck error.
- Exact-sidecar Live Smoke attempt 2 persisted 952 host records and 109 independent sidecar records for `ocac-83d2bbee9413460d8cd9dbdb`; A/B alone were false in the host manifest because sidecar import failed, while C–G, `E-complete-to-stale`, and row restoration were present. Inspection proved the sidecar producer and global route completed and isolated the first divergence to the unregistered diagnostics retrieval route rather than compaction convergence.
- Upstream typed HTTP API coverage exercised both `debug.streamDiagnostics` and `debug.compactionIncident` successfully after route registration. The aggregate `--fail-on-missing` command remains failed only because pre-existing `/provider/runtime` and `/session/{sessionID}/transcript_window` scenarios are absent.
- Upstream typecheck after route registration has only the same pre-existing unrelated failures in `src/mcp/index.ts`, `src/tool/task.ts`, and `test/session/compaction.test.ts`.
- The strengthened parent fake-server capture test initially failed because its fixture exposed only `summarize.route`, then passed after the fixture represented A/B producer/global-route records and the assertion required an actual `sidecar.fragment/captured` record plus manifest A/B coverage.
- A first post-fix `Risk=RuntimeSidecar` invocation failed 14/64 immediately because the parent committed gitlink still selected `5eea8c3f...` while dirty source/pins selected `377fb565...`; this is the expected exact-provenance guard. Record the new gitlink in a parent candidate, rebuild, and rerun before treating artifact proof as current.
- Forced exact-selected-source SidecarEnsure build from committed parent gitlink `377fb56542b65f1a0f16da53fd713e3c05148a94`: passed with Bun 1.3.14.
- `Risk=RuntimeSidecar` after the exact gitlink commit and rebuild: 64/64 passed.
- Exact-sidecar repeated-compaction Live Smoke `20260721-222100421-51556f8f`: passed after four submissions, bringing the campaign to 6/50. It produced two sanitized host packets with persisted watermarks 1,255 and 2,139; both manifests report A–G true, no persistence failure, no omitted/dropped ranges, `E-complete-to-stale`, and `G-row-removed`. Both captured sidecar fragments successfully and retained row removal/restoration transitions.
- Final canonical fast suite initially had one connection-epoch race failure in `SharedGlobalActivityAfterDefinitiveDisqualificationIsNeverRetained(background)` after 2,397 passes. The exact theory rerun passed 4/4, and the complete fast suite rerun passed 2,398 with 12 expected skips and no failures.
- Windows-native interactive SampleHost validation: not run; operator-owned from WSL and not required to replace the completed WSL-native exact-sidecar headless proof.

## Post-Completion Source-Dev Finding

The completed diagnostics were subsequently exercised by a Windows Zellij SampleHost using the managed-WSL source-dev sidecar. The first matched packet proved archive-unaware broad preservation with zero pending state. A later complete A-G packet, `ocac-7b1b333cc211458a8fc3a23a`, proved committed repair `87a45b81` incomplete: an intermediate Runtime refresh ran while upstream remained busy and queued transcript events were unapplied, removed pending state, changed the complete descriptor window to stale, then faulted when a queued part update targeted the removed message. Exact incident evidence and the deterministic reproducer remain in `plans/2026-07-21-compaction-region-disappearance-root-cause-handoff.md`. The source-revision solution is preserved as Candidate A in `plans/2026-07-21-transcript-revision-fenced-convergence-replan.md`; current architecture selection, including the simpler paged-history/compact-region-index candidate, is routed through `plans/2026-07-21-transcript-history-architecture-investigation.md`.

## Manual Blocker And Bypass Ledger

| Item | State | Effect | Bypass |
| --- | --- | --- | --- |
| Product convergence/archive repair | explicitly out of scope | diagnostics may expose known stale deletion without correcting it | none |
| Windows-native interactive SampleHost smoke | operator-owned from WSL | this agent cannot launch the Windows UI | deterministic SampleHost tests plus WSL-native exact-sidecar Avalonia.Headless Live Smoke; report Windows manual route as not run |
| Automatic storage retention | intentionally absent in MVP | files accumulate until host/operator cleanup | none; do not add destructive cleanup without policy |
| Machine/power-loss durability | excluded | flush contract covers forced process termination, not storage-device durability | none |
| Persistent false-active stall | intermittent and not guaranteed in one-control Live Smoke | live proof may validate healthy causal continuity and known archive regression without reproducing the hour-long stall | accept only diagnostic readiness, not a product root-cause claim, until a real incident packet exists |
| Sidecar publication | not authorized | local upstream and parent commits may remain unpublished | retain assigned worktree; publication is not a local-completion blocker |

## Completion Rule

This diagnostics work unit is complete only when diagnostics are implemented end to end, deterministic validation passes, exact-sidecar Live Smoke produces recoverable sanitized incident files within the prompt ceiling, docs and ledgers are current, and clean local upstream plus parent commits preserve the candidate. This work unit did not itself repair the underlying compaction defect; the later repair is tracked separately in the root-cause handoff.
