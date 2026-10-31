# Event Handler Live Diagnostics Plan

**Status:** Paused — diagnostics proposal saved for later; implementation not started.

**Date:** 2026-08-27

**Outcome:** Make one sanitized Zellij SampleHost diagnostics capture identify every currently active or retiring Runtime product-event handler, including a handler whose control/session shutdown is waiting for that handler, without adding supervision, changing event delivery, or repairing the incident that motivated the capture.

**Planning evidence:** Source/current-caller/test inspection completed at the recorded baseline; implementation validation not run.

## Decisions for Review

- none

## Blockers

- none

## User-Locked Constraints

- Instrument the existing synchronous event-processing ownership path. Do not introduce another thread, timer, watchdog loop, manager, polling mechanism, independent scheduler, or second event-processing owner.
- Preserve ordered, lossless product-event delivery. Do not cap the product queue, drop product events, skip a timed-out event, retry, reconnect differently, replay, or introduce snapshot recovery as part of this diagnostics task.
- Keep diagnostics passive: the existing producer/worker/lifecycle paths update primitive counters and one immutable current-state record; diagnostics capture only reads those facts.
- One capture must show whether a handler has remained active without progress for an anomalous duration. A second capture may corroborate progress but is not required for the basic diagnosis.
- Never export raw session IDs, paths, filenames, prompts, attachments, event payloads, provider/account/model identifiers, status/error text, endpoints, credentials, environment values, or secrets.
- Do not add Avalonia Developer Tools or a public diagnostics API.

## Current Acceptance Scope

- Cover the lossless manager-owned `/global/event` `Subscriber` worker used by built-in current-RID and managed-WSL sessions.
- Cover the advanced host-supplied external-endpoint per-session selected-event application worker because it reaches the same Runtime reducer and is the same product-event mechanism sibling.
- Show every current active/retiring handler reachable from the controls retained by the Zellij SampleHost during pane/reset/window shutdown, including the interval after `OpenCodeControl` clears its active binding but before owned Runtime disposal settles.
- Export allowlisted current-handler, queue, in-flight, lifecycle, and terminal facts through the existing Runtime → Controls friend projection → SampleHost clipboard-report route.
- Preserve the existing 256 KiB hard report cap and existing per-hub 64-entry terminal queue; active/retiring rows are higher priority than terminal history and all unrelated rolling sections.
- Add deterministic Runtime, Controls, and Zellij SampleHost tests plus exact selected-sidecar proof. No provider/LLM call or subjective report-wording evaluator is required.

## Explicit Exclusions

- Catalog invalidation subscribers and diagnostic observers are not lossless product-payload handlers: they use separate bounded/coalescing observer lanes and cannot retain the attachment event batch at issue. Do not generalize this work into `BoundedSemanticObserverLane<T>` instrumentation.
- No queue capacity, byte limit, event dropping, replay, snapshot fallback, retry policy, timeout, watchdog, deadlock breaker, or automatic subscription replacement.
- No root-cause production repair for the CSV attachment incident. The implemented capture is the evidence source for a later narrowly scoped repair.
- No transcript virtualization, compaction, rendering, shell persistence, or host-workflow redesign.
- No raw payload capture, stack/heap dump integration, file logging, telemetry upload, diagnostics server, or background diagnostics service.
- No DebugHost general-snapshot expansion unless implementation proves the friend-only Control projection cannot remain shared without it.

## Applicable Repository Authority

- `AGENTS.md` owns workflow, product boundaries, validation wording, custom-sidecar proof, and the prohibition on Avalonia Developer Tools.
- `docs/architecture/current-state.md` owns current Runtime/event/diagnostics truth.
- `docs/reference/control-contract.md` owns the friend-only diagnostics and shared fanout descriptions; this task adds no stable public host contract.
- `plans/README.md` establishes that historical diagnostics and lossless-event plans are evidence only and designates no prior current plan for this exact handler-lifecycle instrumentation.
- `docs/playbooks/test-selection.md` requires the canonical fast route, matching Runtime risk proof, and exact selected-sidecar evidence for changed event seams.
- Repository validation policy forbids LLM-judged agent/prompt/workflow tests; deterministic application tests are allowed and required here.

## Evidence-Locked Baseline

1. `OpenCodeGlobalEventHub.Subscriber` owns one unbounded FIFO and one worker per product subscriber. `RunAsync` drains all currently available deliveries into a local application batch before awaiting the Runtime handler.
2. `AddToApplicationBatch` decrements existing pending-item/byte counters as each delivery leaves the channel. A blocked handler can therefore retain the whole local batch while current diagnostics show those deliveries as neither queued nor in flight.
3. `UnsubscribeAsync` removes a subscriber from `_subscribersBySessionId` before stopping and awaiting its worker. A non-cooperative or genuinely stuck handler can therefore disappear from active snapshots before `OnSubscriberTerminated` adds its bounded terminal snapshot.
4. `HandleGlobalEventDeliveryAsync` and `HandleServerSentEventAsync` perform ownership validation, envelope parse/classification, optional permission/question aggregate loading, `_eventApplicationLock` admission, reducer/state/publication work, optional post-application drains, and terminal latching.
5. `ApplyAdvancedSelectedEventsAsync` independently batches/coalesces per-session events and invokes the same `HandleServerSentEventAsync` reducer; it is not backed by an `OpenCodeGlobalEventHub.Subscriber` snapshot.
6. `OpenCodeControl.ShutdownAsync` clears the bound active session before awaiting owned Runtime disposal. The Zellij pane remains in its `Closing` operation until shutdown returns, but `ExportLiveEventDiagnosticSummary` currently sees only `_activeSession`, so it loses the Runtime diagnostics source during the exact retirement interval of interest.
7. The current Zellij report aggregates only allowlisted event/acquisition/outcome/terminal presence and logical/physical maxima. It explicitly says subscriber/fanout internals are omitted and applies a 128 KiB target plus 256 KiB hard cap.

## Stable Diagnostic Contract

The types and file split are implementation details, but the following semantics are locked for this task.

### Identity and redaction

- Assign each product-event processor a process-local monotonic source ordinal. The ordinal is internal correlation input, not displayed directly.
- The SampleHost's existing process-local token map renders ordinals as opaque `handler:N` tokens and associates a row with an existing opaque `pane:N` token when a retained control owns the source.
- Shared-hub rows exported through more than one control are deduplicated by their internal source ordinal before tokenization.
- Event type uses the existing global-event allowlist and maps unknown values to `other`. Phase, lifecycle, processor kind, and terminal reason are closed allowlists.
- Runtime and Controls friend DTOs contain no raw session/directory/path/payload/provider/account/model/status/error/endpoint/auth/environment values. The hub may use its existing raw session ID only internally to select the owning session's rows before building the redacted DTO.

### Current handler state

Publish one immutable current-handler record from the existing application worker. Capture reads it atomically and computes ages from the injected/current `TimeProvider`; no timer updates elapsed time.

Each active record contains:

- processor kind: `shared-global` or `advanced-session`;
- source ordinal and lifecycle: `active` or `retiring`;
- allowlisted event type, connection epoch, and latest represented event ordinal;
- source delivery count and accepted logical bytes represented by the currently applied/coalesced delivery;
- handler start UTC, handler age, phase-entered UTC, and phase/last-progress age;
- current stable phase;
- queued items/logical bytes, retained in-flight batch items/logical bytes, and last applied connection/event watermark.

`last-progress` means the latest real phase transition by the existing worker. It is not a heartbeat and must remain unchanged while an await is stuck.

The report does not invent a “stuck” threshold or health verdict. It exposes the current phase and ages so one capture identifies the long-running owner without adding a watchdog policy.

### Stable phase vocabulary

Advance only at existing boundaries immediately before reached work or awaits:

1. `handler-entry` — the subscriber/application worker selected a delivery and entered the Runtime handler.
2. `ownership-check` — Runtime is validating session/generation/connection ownership and diagnostic-only/retraction routing.
3. `envelope-parse` — strict JSON/duplicate/type/ownership parse and classification is running.
4. `operator-aggregate-load` — permission/question canonical aggregate I/O is awaited; absent for other event types.
5. `application-lock-wait` — Runtime is awaiting `_eventApplicationLock`.
6. `reduce-and-publish` — the lock is owned and the event-specific reducer, state mutations, refresh admission, and synchronous publication calls are running.
7. `post-application-drain` — the application lock has been released and an event-owned drain is awaited.
8. `terminal-latch` — a terminal event is being committed/notified after reducer failure.

Do not add finer per-event phases unless implementation reaches an existing common await boundary that cannot be distinguished by this vocabulary. A phase name must never include event data, exception text, IDs, or route values.

### Queue and retained-batch accounting

- Keep existing queued counters and product ordering unchanged.
- Represent each drained/coalesced batch entry with its delivery plus the number and sum of accepted logical bytes of source deliveries it represents. Coalescing aggregates those metadata values but does not change the existing payload merge or delivery order.
- The worker-owned immutable diagnostic record carries the total source item/byte counts retained by the full local batch. Decrement those in-flight totals only when each represented batch entry is applied, skipped by existing retirement rules, or discarded by existing terminal rules.
- A blocked first entry therefore reports the full retained batch plus any later channel-queued deliveries. “Logical bytes” is the sum of accepted delivery logical-byte facts, not a heap-size claim.
- Apply equivalent source-count/logical-byte metadata to `AdvancedSelectedEventDelivery` when its payload is materialized, and use the same coalescing/accounting semantics in `ApplyAdvancedSelectedEventsAsync`.
- Assign advanced deliveries a local monotonic accepted-event ordinal at materialization so shared and advanced rows both expose a real connection/event position; do not infer ordinals from payload contents.
- Counters must remain nonnegative on success, cancellation, handler failure, epoch retirement, unsubscribe, and hub/session disposal. No accounting update may decide whether an event is accepted, coalesced, delivered, or retired.

### Lifecycle visibility

- Add a simple `_sync`-owned retiring-subscriber collection to `OpenCodeGlobalEventHub`. Active → retiring occurs atomically under the existing hub lock before the active registry removal becomes observable.
- `Get...DiagnosticSnapshot` copies active, retiring, and existing bounded terminal snapshots under that same lock. `OnSubscriberTerminated` atomically replaces a retiring row with its terminal snapshot, preventing a missing or duplicate lifecycle interval.
- Hub disposal performs the same active → retiring transition before stopping workers.
- The existing 64 terminal snapshots per hub remain the only global terminal history. A terminal row contains only processor/source identity, terminal classification, final queue/in-flight/watermark facts, and unread count; it never retains event content or exception text.
- The advanced per-session processor retains at most its current row and one latest terminal row on its owning Runtime instance.
- The advanced application task moves its current row to `retiring` on the existing connection/session cancellation path before that task is awaited, then clears or terminalizes it when the application worker settles.
- `OpenCodeControl` installs an internal retiring diagnostics source before clearing an active Runtime binding and retains it only while `ShutdownAsync`/`ResetAsync` awaits that owned session's disposal. Export reads active and retiring sources; `finally` removes the retiring source. This uses the existing lifecycle/UI-thread boundary and must not create a global registry or extend the Runtime lifetime beyond the disposal already in progress.

## Producer-to-Report Mechanism

1. **Receive/queue:** existing SSE readers produce deliveries and existing subscriber/application workers own ordering. Only diagnostic metadata is added at current enqueue/drain/coalesce transitions.
2. **Apply/progress:** the shared subscriber passes a narrow internal progress sink with the delivery to `HandleGlobalEventDeliveryAsync`; the advanced processor uses the same sink shape. Runtime advances it at the stable phase boundaries above.
3. **Retire/settle:** existing unsubscribe/session/control disposal remains authoritative. Hub and Control lifecycle code preserve a read-only diagnostics reference during the already-awaited retirement interval.
4. **Runtime export:** `OpenCodeRuntimeSession` returns a redacted current-state snapshot: its own advanced processor plus shared-hub rows filtered to the session owner, with no raw session identity in the returned DTO.
5. **Control projection:** `OpenCodeControl.ExportLiveEventDiagnosticSummary` returns the existing aggregate live-event facts plus active/retiring/terminal handler rows from active and retiring Runtime sources.
6. **Sample aggregation:** `MainWindow.CaptureDiagnosticsSnapshot` associates retained controls with pane tokens, deduplicates shared rows, tokenizes handler identity, and creates one process-local snapshot without I/O or waiting for worker progress.
7. **Clipboard format:** schema becomes `opencodeavalonia-zellij-samplehost-live-diagnostics.v2`. A `Runtime Event Handlers` section appears before rolling counters/dispatcher/process/slow-event sections and lists all active/retiring rows before bounded terminal rows. The obsolete subscriber/fanout omission is removed; the polling/watchdog and sensitive-content omissions remain.

## Report Budget Rules

- Keep metadata, privacy footer, active/retiring handler rows, and their total counts ahead of terminal and unrelated rolling sections.
- Render handler rows from fixed allowlisted scalar fields only; no arbitrary strings enter the section.
- Include all active/retiring rows for the current SampleHost population. Terminal rows use the existing 64-per-hub source history and are omitted before any active/retiring row when the target or hard budget is approached.
- Emit `activeRetiringTotal`, `terminalTotal`, `terminalIncluded`, and `terminalOmitted` so report-budget behavior is explicit.
- Format complete sections against the hard cap instead of slicing through a handler row. If the entire fixed mandatory envelope plus active/retiring rows alone exceeds the existing hard cap, emit the mandatory metadata/privacy envelope, total counts, as many complete active rows as fit, and an explicit `activeRetiringOmitted` count. This is an honest output-boundary limitation, not authority to drop product events or diagnostic state.

## Implementation Sequence

### Phase 1 — Earliest falsifier: worker ownership and retirement

1. Add the internal tracker/DTO vocabulary and source ordinal without connecting Controls or SampleHost.
2. Extend the shared subscriber batch representation and publish current/in-flight state from the existing worker only.
3. Add the hub retiring collection and terminal transition under `_sync`.
4. Add one focused test, tentatively `GlobalHubHandlerDiagnosticsKeepBlockedBatchVisibleThroughRetirement`, that:
   - blocks an applied delivery without observing cancellation;
   - queues and then drains a following batch, blocking its first represented entry;
   - advances an adjustable `TimeProvider` without any timer;
   - proves one capture shows event/phase age, queued versus full retained in-flight counts/bytes, and last applied watermark;
   - starts unsubscribe, proves the same source becomes `retiring` without disappearing, then releases it and proves one terminal transition and unchanged delivery order.

This is the earliest executable proof. If it cannot prove sole-worker progress, retained-batch accounting, and gap-free active → retiring → terminal ownership without another supervisor, stop and replan before adding Runtime phase detail, Control retention, report formatting, or broad tests.

### Phase 2 — Runtime phase and mechanism-sibling coverage

1. Thread the narrow progress sink through `HandleGlobalEventDeliveryAsync` and `HandleServerSentEventAsync`; advance only at the stable boundaries.
2. Add equivalent current/batch tracking to `ApplyAdvancedSelectedEventsAsync` and export one unified redacted Runtime snapshot.
3. Prove each phase that contains a real await by blocking the existing test seam or dependency, advancing fake time, and taking one snapshot.
4. Prove cancellation, stale connection ownership, parse failure, handler failure, and normal completion cannot leave a false-active row or negative in-flight counts.
5. Preserve existing event coalescing, watermarks, sibling isolation, and terminal failure behavior exactly.

### Phase 3 — Control retirement handoff

1. Extend the friend-only live-event summary DTO with handler rows; do not alter public `OpenCodeControl` properties/events/contracts.
2. Install the retiring Runtime diagnostics source before `ResetBoundSession` makes the active source unavailable; remove it in disposal `finally`.
3. Add a deterministic lifecycle test with an owned session disposal held incomplete: after active binding reset, one export still returns the retiring handler; after disposal settles, it no longer does.
4. Prove a normal shutdown with no active handler leaves no stale retiring row.

### Phase 4 — Sample snapshot, redaction, and budget

1. Extend the v2 snapshot DTO, aggregation, deduplication, opaque tokenization, and formatter section.
2. Remove only the obsolete subscriber/fanout omission. Continue explicitly stating that polling/watchdog internals and sensitive content are omitted.
3. Add deterministic tests for active/retiring/terminal formatting, duplicate shared-source collapse, opaque stable tokens, unknown-value allowlisting, canary redaction, complete-row hard-cap behavior, terminal-first omission, and explicit omission counts.
4. Extend the headless hotkey test to prove the v2 report includes the new section and still writes only to the clipboard.

### Phase 5 — Current docs and integrated proof

1. Update current truth and friend-only diagnostic wording; do not rewrite historical plans.
2. Run focused tests after each mechanism, then build, canonical fast, exact matching slow risks, and final all-slow validation because both shared selected-sidecar and advanced external-endpoint event workers change.
3. Create the implementation/QA task-branch handoff commit only after docs, ledgers, validation results, and diff hygiene are reconciled.

## Required Proof Matrix

| Predicate | Focused proof | Broader proof |
| --- | --- | --- |
| One capture shows a blocked shared handler, stable phase age, queue, retained batch, and watermark | New `GlobalHubHandlerDiagnosticsKeepBlockedBatchVisibleThroughRetirement` test with adjustable time | Existing shared-hub blocked-subscriber, coalescing, failure, and unsubscribe tests plus fast suite |
| Active → retiring → terminal has no visibility gap or duplicate | Same earliest-falsifier test plus hub-disposal sibling | `Risk=RuntimeLifecycle`/all-slow |
| Runtime phase updates identify pre-load, lock wait, reducer/publication, drain, and terminal latch without a timer | Focused Runtime tests blocking existing hooks/dependencies and advancing `TimeProvider` | `Risk=RuntimeSidecar` against the repo-selected current-RID custom sidecar |
| Advanced per-session worker has equivalent truthful state | Focused advanced SSE block/cancel/reconnect tests | `Risk=RuntimeReconnect` |
| Normal/cancel/failure/retired paths clear current state and never underflow | Focused state-table tests | Canonical fast and all-slow |
| Control keeps diagnostics while owned Runtime disposal is pending, then clears it | Controls lifecycle test with held disposal | Canonical fast |
| Report deduplicates shared rows, tokenizes identity, and exports no sensitive values | Zellij formatter canary and hotkey tests | Canonical fast |
| Existing hard cap never slices a handler row and omits terminal/low-priority sections first | Formatter budget tests with representative large active and terminal sets | Canonical fast |
| Product ordering, delivery, coalescing, reconnect, and sidecar behavior are unchanged | Existing focused sibling tests | Build, canonical fast, `Risk=RuntimeSidecar`, `Risk=RuntimeReconnect`, all-slow |

## Validation Commands

Run from the eventual implementation task worktree. Record each result exactly as `passed`, `failed`, `timed out`, `not run`, `blocked`, or `not applicable`.

```bash
bash scripts/run-fast-tests.sh --filter "FullyQualifiedName~GlobalHubHandlerDiagnostics"
bash scripts/run-fast-tests.sh --filter "FullyQualifiedName~EventHandlerDiagnostic"
bash scripts/run-fast-tests.sh --filter "FullyQualifiedName~ZellijSampleLiveDiagnostics"
dotnet build OpenCodeAvalonia.sln -m:1
bash scripts/run-fast-tests.sh
bash scripts/run-slow-tests-with-sidecar.sh --filter "Risk=RuntimeSidecar"
bash scripts/run-slow-tests-with-sidecar.sh --filter "Risk=RuntimeReconnect"
bash scripts/run-slow-tests-with-sidecar.sh
git diff --check
rg "^(<<<<<<<|=======|>>>>>>>)" AGENTS.md README.md docs plans samples src tests -g "*.md" -g "*.cs"
```

- Rerun an exact failing test after repair before repeating a broad route.
- Do not launch Zellij SampleHost interactively for routine validation. Windows-native UI/manual proof is `not applicable` to this metadata-only clipboard-report change unless a later user explicitly requests it from a Windows context.
- The exact sidecar route proves the selected artifact reaches and survives the instrumented worker; it does not prove the CSV/provider incident root cause or evaluate model output.

## Documentation Reconciliation

- `docs/architecture/current-state.md`: replace the statement that subscriber/fanout internals are omitted with the exact new current-handler/queue/in-flight/lifecycle export and retained exclusions.
- `docs/reference/control-contract.md`: update only the friend-only diagnostics and shared-fanout implementation-detail bullets; explicitly retain no-public-API status and unchanged lossless FIFO behavior.
- `samples/OpenCodeAvalonia.ZellijSampleHost/README.md`: describe schema v2, the `Runtime Event Handlers` section, tokenization/redaction, lifecycle visibility, and unchanged clipboard/hard-cap behavior.
- `plans/README.md`: add this dated plan as the current event-handler live-diagnostics implementation/QA ledger when implementation starts; do not promote historical incident or streaming plans.
- No decision record is required: this is passive internal instrumentation under existing diagnostics, privacy, runtime-ownership, and sample boundaries.

## Likely Work Areas

These paths are implementation guidance, not locked file-count or helper-name requirements.

- `src/OpenCodeAvalonia.Runtime/OpenCodeGlobalEventHub.cs` — source identity, batch/in-flight accounting, progress sink, active/retiring/terminal snapshots.
- `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.cs` and `OpenCodeRuntimeDiagnostics.cs` — phase updates, advanced-path sibling, redacted Runtime export.
- A small new Runtime diagnostics file if needed to keep immutable tracker/DTO vocabulary out of the already-large session/hub files.
- `src/OpenCodeAvalonia.Controls/OpenCodeControl.Diagnostics.cs`, `OpenCodeControlDiagnostics.cs`, and lifecycle code in `OpenCodeControl.axaml.cs` — friend projection and retiring-source handoff.
- `samples/OpenCodeAvalonia.ZellijSampleHost/ZellijSampleLiveDiagnostics.cs` and `MainWindow.cs` — v2 snapshot, deduplication/tokenization, priority-aware formatting.
- `tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeRuntimeSessionSharedSidecarTests.cs`, advanced Runtime event tests, Controls lifecycle tests, and `tests/OpenCodeAvalonia.ZellijSampleHost.Tests/ZellijSampleLiveDiagnosticsTests.cs` — focused and end-to-end deterministic proof.

## Acceptance Criteria

- One v2 clipboard capture identifies every active or retiring product-event handler included by the current SampleHost hard-cap boundary with opaque handler/pane identity, allowlisted event type/position, start age, current phase, last-progress age, queued versus retained in-flight items/bytes, and last applied watermark.
- A handler remains visible while unsubscribe/session/control shutdown waits for its worker and transitions atomically to the bounded terminal view only when that worker settles.
- A handler that is stuck after its queue was drained still reports the full retained in-flight batch; moving deliveries into application never makes retained logical items/bytes disappear.
- Normal completion leaves no active record; exception, cancellation, stale epoch, hub disposal, session disposal, and control reset/shutdown paths cannot leave a false-active record or negative counters.
- Shared-hub and advanced per-session application use the same phase meanings and reach the same Runtime reducer without adding another application owner.
- Report and friend DTOs contain no raw IDs, paths, filenames, prompts, attachment data, payloads, provider/account/model identifiers, status/error text, endpoints, auth, environment values, or secrets; unknown labels map to allowlisted `other` values.
- The instrumentation adds no thread, timer, polling loop, watchdog, manager, queue limit, dropped-event behavior, retry, replay, fallback, or product-state mutation, and existing ordering/coalescing/watermark/terminal behavior remains proven.
- The report preserves complete active rows ahead of terminal and unrelated sections, never slices a handler row, and explicitly counts any rows omitted only by the pre-existing hard output boundary.
- Current docs describe the source-present diagnostic truth without claiming the CSV/provider incident is repaired, public diagnostics support exists, or manual Windows/provider proof ran.
- Required focused, build, fast, matching risk, all-slow, and hygiene validation is recorded in this ledger by implementation/QA before clean completion is claimed.

## Expansion Options

- Instrument catalog/observer lanes only if a later incident proves a stall there; that would require a separate semantic-coalescing diagnostics design and is not justified by the current product-event batch failure.
- Add the same redacted handler section to DebugHost's general diagnostic snapshot only if a later user requests that surface.
- Use a captured stuck event/phase to plan the actual CSV attachment repair; do not preselect parser, reducer, rendering, compaction, or provider changes before that evidence exists.

## Flat Done Ledger

| Item | Status | Evidence / next action |
| --- | --- | --- |
| Establish protected planning worktree and task branch | done | `ai/event-handler-diagnostics-plan` at `$HOME/source/repos/worktrees/OpenCodeAvalonia-event-handler-diagnostics-plan`, based on local `dev_local` `579853694cd5dbad86ebb25040cb42bdd8fb7711`. |
| Create and maintain the active plan artifact | done | This saved diagnostics proposal; investigation and implementation are paused at the user's request. |
| Reconcile subscriber, batch, Runtime reducer, retirement, Control shutdown, and report mechanisms | done | Evidence-locked baseline and producer-to-report mechanism above. |
| Resolve same-mechanism siblings | done | Shared product subscriber and advanced per-session product processor included; bounded catalog/diagnostic observer lanes explicitly excluded with rationale. |
| Define earliest falsifier, deterministic proof, live artifact proof, and docs surfaces | done | Implementation sequence, proof matrix, validation commands, and documentation reconciliation above. |
| Complete final owner reconciliation | done | User constraints, producer-to-report ownership, shared/advanced sibling coverage, retirement visibility, redaction, output limits, proof routes, exclusions, and blockers reconciled on 2026-08-27. |
| Implement Runtime tracker, accounting, phases, and lifecycle | pending | Implementation phase 1–2. |
| Implement Controls retirement projection and SampleHost v2 report | pending | Implementation phase 3–4. |
| Reconcile tests/docs and run canonical proof | pending | Implementation/QA phase 5. |
| Create validated local task-branch handoff commit | pending | Required after implementation/QA, not during ordinary planning. |

## Manual Blocker And Bypass Ledger

| Blocker | Effect | Bypass used | Status |
| --- | --- | --- | --- |
| Windows freeze capture not available | Incident root-cause attribution remains unproven; does not block saving this proposal. | none | pending investigation; Windows reproduction not run |

## Resume Checkpoint

- No diagnostics implementation, production repair, or Windows reproduction has been completed by this task. The earlier CSV-to-binary/base64 source finding is a causal hypothesis, not proof of the reported freeze.
- Resume with the attachment byte count and a Windows-native thread/async-task stack capture while frozen; use a private process dump only if deeper wait/heap inspection is needed. Raw dumps may contain prompts, file contents, and credentials and should not be shared without sanitization. An identical-content `.csv` versus `.txt` comparison in fresh sessions can help distinguish MIME-dependent behavior.
- The selected sidecar and integration branch have advanced since the recorded baseline. Reconcile this proposal with current source and captured evidence before implementation. In particular, review visibility of pre-handler batch/coalescing work, which happens before the existing handler-active flag; the phase vocabulary above does not yet distinguish that work.
- Do not make this entire diagnostics proposal a prerequisite to a direct freeze capture. A later explicit implementation request should select the evidence-backed next step; if proceeding with diagnostics, start with Phase 1's earliest falsifier before Control/SampleHost expansion.
