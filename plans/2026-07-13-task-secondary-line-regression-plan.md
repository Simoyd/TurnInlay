# Task Secondary-Line Regression — Max-Confidence Plan v4

> **Supersession note (2026-07-14):** repeated Windows QA rejected the implemented edge-only candidate because the previously visible Task secondary line remained absent. Task-line product work is paused. Current event-model truth and future direction live in `docs/architecture/task-activity-event-model.md`; the next active scope is the separate real-provider headless Live Smoke utility.

## Status

- Phase: product candidate rejected by repeated Windows QA; implementation paused pending Live Smoke evidence.
- Frozen plan: Plan v4, synthesized after two holistic challenges and a dedicated source-level root-cause investigation on 2026-07-13; execution evidence is recorded below without reopening plan scope.
- Planning confidence: `planning-saturated`; the later explicit implementation prompt was received and branch-B implementation is complete.
- Candidate lineage: provisional `67f3dc0`, cumulative-review repair `6094461`, lifecycle-race repair `3b93c6f`, and Undo/Redo acceptance repair `ef27438`; the final entry-stamp closure is included with this ledger update.
- Planning HEAD before this revision: `9a99e4569fe341f87d1d6344125a0974ea54beb2`.
- Historical comparison baseline: branch base `474eb7e39236648008096b8181cd01831fa1eb04`, which contains the pre-Plan-v6 child-summary pipeline. Treat it as the source-comparison baseline, not as independently re-proven operator acceptance.
- Trigger: operator smoke showed the exact `Scout Task — <description> — <status>` primary row but no running or completed secondary line for a fresh tool-using Task.
- Current acceptance: rejected. Automated evidence covered the modeled edge path but did not preserve the operator's live secondary-line behavior.
- Human decisions: none.

## Goal

Restore the original Plan v6 foreground-Task parity through one secure canonical path:

- fresh active Task: `↳ <latest safe child tool activity>`, retry, or observed unique tool-call count;
- fresh completed tool-using Task: `↳ N toolcalls · duration` when both facts are authoritative;
- fresh completed zero-tool Task: duration only when authoritative;
- fresh completed zero-tool/no-duration Task: no secondary line;
- supplied, resumed, malformed, ambiguous, unavailable, imported, inferred, background, contradictory, or otherwise non-authoritative Task: no child activity or totals.

The repair must reproduce and close the regression automatically before requesting one final operator-owned Windows confirmation. The operator is not a diagnostic loop.

## Authority And Evidence Inventory

Authority order:

1. `AGENTS.md` and active repo decisions.
2. `docs/reference/control-contract.md` and `docs/reference/transcript-projection.md`.
3. The current user outcome and original A1-A8 requirements in `plans/2026-07-13-tool-task-collapsed-parity-plan.md`.
4. This active repair plan for sequencing, evidence, and implementation constraints. It does not weaken or override A1-A8.

Current planning evidence:

- AXAML still binds the optional row-1 `TextBlock` to `Tool.HasActivitySummary` and `Tool.ActivitySummaryText`.
- Current Controls source can format valid running and final summaries and includes summary facts in replacement/presentation fingerprints.
- Current Runtime source publishes summaries by structural `OpenCodeSessionBoundTaskKey`, but active event acceptance, completed acquisition, and Controls selection each apply separate exact/fresh/provenance gates.
- Baseline `474eb7e` selected active summaries by child session and synthesized final details from parent tool data; Plan v6 intentionally replaced that weaker behavior with exact task-keyed activity and private verified child acquisition. The repair must restore visibility without restoring weak child-key joins or unverified parent-detail totals.
- Existing Controls tests inject lifecycle and summary state through fake sessions; Runtime tests assert summary DTOs without an attached Control; snapshots inject static summaries; the selected-artifact smoke asserts Runtime final receipt and resumed exclusion without asserting a live visible Control row.
- Existing positive activity tests establish exact binding before emitting child activity. Event-before-binding and real selected-artifact ordering are not proven.
- Canonical upstream `message.part.updated` carries the running child part. Current `message.updated` part-array test shapes are noncanonical and must be deauthorized for activity/count/order/clearing unless selected-artifact proof establishes a documented fork extension; canonical info-only `message.updated` behavior outside child activity remains unchanged.
- The current snapshot completed fixture uses `VerifiedCompletedReceipt` with a non-empty child id, which Controls rejects; existing screenshot preflight does not assert Task secondary-line semantics.
- Operator smoke is valid regression evidence but does not identify the failing stage.
- Source-level root-cause investigation found one high-explanatory-power shared gate: exact primary grammar can remain visible while an effective input classification other than `Fresh` suppresses running publication, completed acquisition, and Controls summary selection. If candidate-red evidence proves `Fresh`, running and completed failures must be diagnosed independently.
- Source also proves two conditional running-only mechanisms: canonical child activity can arrive before exact binding and be discarded, and a ToolActivity-only Controls synchronization can race fingerprint capture. Neither is accepted as the live cause without candidate-red stage evidence.

Evidence established during implementation:

- candidate-red executable composition proof localized running branch B to canonical activity arriving before exact binding;
- selected-artifact natural ordering reproduced the missing running summary and later passed through the attached Control after repair;
- the completed path retained its summary and required opening the intentionally collapsed Working disclosure for visual materialization;
- repaired candidate build, focused/full-fast, risk/slow, selected-artifact, and snapshot proof is recorded below; every final affected path passed after the last source mutation;
- Windows confirmation remains operator-owned and not run.

## Scope

### In scope

- Core Task summary, lifecycle, classification, authority, and structural-key contracts if the first divergence requires adjustment.
- Runtime task-input parsing, exact origin reconciliation, running activity observation/publication, completed acquisition/receipt, event/refresh ordering, notification, and lifecycle cleanup.
- Controls effective eligibility, canonical `SessionBoundTasks`, summary selection, replacement/fingerprint/application, actual bound visual state, nested projection, semantics, focus, expansion, viewport, and navigation preservation.
- A real `OpenCodeRuntimeSession` plus attached headless `OpenCodeControl` regression in `OpenCodeAvalonia.Runtime.Tests`, reusing the existing Runtime fake-server and selected-artifact helpers rather than creating a new test project or sample orchestration layer.
- Selected-current-RID custom-sidecar proof, snapshot fixture/preflight repair, current docs, validation ledgers, and task-branch handoff.

### Out of scope

- New rows, chrome, icons, focus targets, status design, or transcript redesign.
- Child-session-keyed authoritative joins, treating `Unknown` input as `Fresh`, or weakening exact origin/provenance/privacy/pagination/threading rules.
- Raw child content, raw identifiers, routes, headers, parser/transport details, or private acquisition-failure explanations in product UI, public state, errors, or persistence. Preserve existing bounded tokenized Task Truth eligibility/drop reason codes and fixed private failure classifications in the gated internal diagnostic surface.
- Sample-only Runtime workarounds, `SampleOrchestration`, provider credential work, broad paginator/scheduler redesign, or unrelated composer sync-over-async cleanup.
- Upstream changes unless source and selected-artifact evidence prove the required existing event/route seam is absent; if absent, stop for a decision rather than broadening silently.
- Repeated operator screenshots, logs, secrets, or manual test/fix loops.

## Frozen Behavior And Preservation Contract

- Keep the existing one disclosure Button, caret, `Auto,*,Auto` primary layout, row-1 muted secondary slot, complete literal `Pending|Running|Completed|Error` status, and bounded one-line grammar.
- Active precedence remains retry → latest titled tool among retained canonical observations → observed unique identified tool count. Ordering is deterministic only among observations actually received; never claim reconstruction of missed chronology or a total sequence shared with retry status events.
- Completed summaries remain private complete aggregates, never inferred from arbitrary parent details.
- Exact structural identity remains `{ parentSessionId, messageId, toolCallId }` across Runtime, Controls, fingerprints, events, receipts, and navigation.
- Never publish pre-authorization activity. Do not add pre-binding retention unless candidate-red selected-artifact stage evidence proves canonical activity is lost before exact binding and no later canonical event/backfill can satisfy the running row.
- Verified completed receipts remain immutable after child reuse, carry no child reference/navigation, and never seed a resumed call.
- Network, parsing, pagination, and aggregation remain off the Avalonia UI thread; event callbacks remain nonblocking; UI-bound state and public Control events publish on `Dispatcher.UIThread`.
- Activity and receipts remain ephemeral and absent from direct/JSON snapshots, autosave, and persisted presentation state.
- Preserve raw expanded input/output/error/details/actions, Todo behavior, row order, one disclosure target, pointer/Enter/Space, expansion, focus, viewport anchoring, copy/open, nested Working/compaction rendering, and current navigation split: active chips are active-only; expanded details navigate for any current `ExactLiveOrigin`, including terminal exact rows; verified receipts and non-exact rows never navigate.

## Root-Cause Decision Tree

The candidate-red stage evidence selects exactly one running branch and one completed branch. Do not implement speculative branches.

### Running branch A — effective classification is not `Fresh`

- Capture lifecycle classification, source presentation classification, and Controls effective classification.
- Repair parsing/merge/reconciliation only if canonical selected-artifact input truly omits `task_id` but is misclassified.
- Never reinterpret missing/unavailable input as `Fresh`; preserve supplied/malformed/ambiguous exclusion.

### Running branch B — canonical event is lost before exact binding

- Select only if the candidate-red artifact path proves: canonical activity arrived; no exact safe binding yet existed; exact fresh binding appeared later; no later usable event/backfill arrived; visible running summary stayed absent.
- Then design one bounded non-authoritative pending-observation mechanism before editing product code. Record its chosen limits in this plan and require: normalized facts only; bounded identity lengths and total retained memory; no truncation for identity equality; exact duplicate/conflict algebra; one replaceable retry slot where later retry replaces and busy/idle clears only retry state; `TimeProvider`-owned expiry with callback drain; unpublished retain/promote/terminal-drop states; exact fresh structural promotion; cross-parent/workspace isolation; reset/rebind/revert/dispose cleanup; no child-message fetch or public/persisted exposure.
- Retain missing/inferred/Unknown states unpublished until promotion, expiry, generation change, or affirmative disqualification. Drop only on proven supplied/malformed/ambiguous input, background/cross-workspace/conflicting provenance, terminal parent, reset/rebind/revert/dispose, or equivalent definitive failure.
- Derive capacity/expiry from observed selected-artifact ordering and explicit memory bounds; do not copy the acquisition scheduler's limits without evidence.

### Running branch C — Runtime publishes but Controls stays stale

- Add a deterministic barrier test around task projection, Runtime summary mutation, fingerprint capture, ToolActivity notification, and row synchronization.
- Repair only the no-op/fingerprint/synchronization boundary that loses the already-authorized summary.

### Completed branches

- Distinguish: no enqueue; acquisition/preflight/page/aggregate/postflight failure; receipt publication failure; Controls eligibility failure; replacement/visual invalidation failure.
- Repair the first divergent branch independently from running behavior.
- Preserve every exact/fresh/provenance/pagination/generation/revision/status gate unless the positive candidate proves authoritative facts satisfy it and negative siblings remain excluded.

### Adjacent protocol correction

- Deauthorize child-activity extraction from noncanonical `message.updated` part arrays while retaining ordinary canonical info-only message-update processing.
- This source correction is independently required but never counts as the regression repair by itself.

### Stop gates

- If neither fast nor selected-artifact attached-Control proof reproduces the visible regression, stop; do not implement buffering or ask the operator for diagnostics.
- If the selected artifact lacks a required canonical route/event, stop for an external-contract/upstream decision.
- If running and completed first divergences differ, repair them independently.

## Acceptance Traceability

| ID | Required outcome | Proof owner |
| --- | --- | --- |
| R1 / A2 | Fresh running Task shows retry, latest titled tool, or positive observed count | candidate-red/green Runtime-to-Control composition plus focused precedence tests |
| R2 / A2 | Fresh completed Task shows verified positive count/duration or authoritative zero-tool duration | same composition through completion plus acquisition/aggregate tests |
| R3 / A2/A7 | Zero/no-duration and every ineligible classification remain summary-free | focused negative matrix plus selected-artifact resumed case |
| R4 / A7 | One canonical exact binding drives header, summary, public task snapshot, exactly-once UI-thread events, active-chip navigation, and current-exact detail navigation | stage evidence ladder, real-Runtime Control API/event/navigation tests, caller review |
| R5 / A5 | Top-level and nested replacements preserve interaction, focus, viewport, raw detail, and status | headless transition tests and matching risk groups |
| R6 / A3/A4 | Only bounded allowlisted facts appear; no untyped or raw child content leaks | privacy sentinel, serialization/diagnostic/source review |
| R7 / A1/A6 | Original Task grammar and complete literal status remain unchanged | presentation tests, visual-tree assertions, snapshots |
| R8 / A8 | Source, focused, build, fast, risk, all-slow, selected artifact, snapshots, docs, and handoff are separately reported | validation ledger and exact candidate receipt |
| R9 | The same automated regression fails on `41c4ffd` before product repair and passes afterward | test-first implementation ledger |
| R10 | Windows GUI is one final confirmation, never diagnosis | Manual Blocker And Bypass Ledger |

## Stage Evidence Ladder

Before editing product behavior, capture the first divergent stage separately for running and completed paths:

| Stage | Running evidence | Completed evidence |
| --- | --- | --- |
| 1. Canonical source | canonical `message.part.updated` child part and selected-artifact task input/origin | complete canonical paginated child messages plus parent completion |
| 2. Parsed normalized facts | valid child/message/part/tool identity, title/status/count observation | fresh input classification, exact preflight, complete aggregate |
| 3. Runtime authorization | one current exact safe structural task binding; no publication before this | one fresh exact eligible completed task; generation/revision/status valid |
| 4. Runtime publication | structural-key entry in `ChildTaskActivitySummaries` and `ToolActivity` change | verified receipt and structural-key final summary publication |
| 5. Controls eligibility | effective `Fresh`, exact authority, matching transcript source/status/provenance | valid blank-child verified receipt or current exact completion |
| 6. Canonical public task | `OpenCodeSessionBoundTask.ActivitySummary` contains running fact | same contains final fact |
| 7. Replacement/invalidation | owning-row presentation fingerprint changes; unrelated rows do not | running text is replaced, not retained beside final text |
| 8. Presentation item | non-empty bounded `SecondaryText`; `HasActivitySummary=true` | exact final text; zero/no-duration remains false |
| 9. Actual Avalonia visual | identity-mapped row-1 `TextBlock` has current DataContext, text, effective visibility, and positive bounds | same after replacement; resumed row keeps the dormant bound control but has empty text, effective invisibility, and no visible layout gap |

The first stage that differs from the valid baseline/expected facts owns the repair. Running and completed paths may have different first divergences; do not force one root-cause story.

## Representative Behavior Matrix

### Activity and classification

| Case | Expected secondary behavior |
| --- | --- |
| Fresh + retry | retry text while Running |
| Fresh + latest titled tool | latest canonical titled tool while active |
| Fresh + titleless tools | positive unique observed count while active |
| Fresh completed + positive count + duration | `N toolcalls · duration` |
| Fresh completed + positive count only | count only |
| Fresh completed + zero count + duration | duration only |
| Fresh completed + zero count + no duration | absent |
| Supplied/resumed `task_id` | absent, including child reuse |
| Unknown/unavailable input | absent until authoritative classification resolves; never reinterpret Unknown as Fresh |
| Malformed/duplicate/ambiguous `task_id` | absent |
| Inferred/imported/background/cross-workspace/contradictory provenance | absent |
| Error/canceled or incomplete acquisition | absent final summary; no stale running text |

### Ordering, refresh, and lifecycle

- Input-before-origin and origin-before-input.
- Canonical child part and retry status before exact binding and after exact binding; never publish before authorization. Add retention/promotion cases only if running branch B is selected.
- Canonical-envelope-only duplicate, reorder, mutable same-identity update, identity conflict, titleless→titled update, equal ordering facts, and tie-break cases for retained observations. Ordering is observed-only and does not bridge missed events or retry status chronology.
- If branch B is selected: bounded identity/memory limits, replaceable retry and retry→busy/idle, expiry without another event, promotion/expiry barrier, two-parent same-workspace, cross-workspace, background, resumed, child-reuse, reset/rebind/revert/dispose, and callback-drain cases.
- Running event through SSE/global event and final reconciliation after disconnect/poll refresh.
- Parent completion before/after late child activity and before/during/postflight acquisition.
- Background transition, lifecycle removal, Error/cancel, reset, new conversation, rebind, revert/unrevert, and dispose during queued/active/pre-apply work.
- Scheduler overflow/deadline/failure and malformed/partial pagination omit summaries without outward error/detail leakage.
- Child reuse before apply and after verified receipt; old receipt remains immutable/non-navigable and resumed row remains summary-free.
- Top-level, nested Working, expanded local compaction, and collapsed-then-opened local compaction paths show current facts rather than stale captured values.

Use deterministic gates/barriers, not timing sleeps, for race cells. Reuse existing focused tests for already-covered preservation rows; add only missing behavior.

## Gate Decision Table

Intentional fail-closed omission remains required for:

- non-exact, non-unique, inferred, imported, cross-workspace, or background origins;
- malformed/conflicting origin or input-agent provenance;
- supplied, malformed, ambiguous, unknown/unavailable `task_id` classification;
- stale task key, generation, revision, status, child reuse, or incomplete acquisition;
- invalid event identity/ownership, transformed/partial pagination, scheduler failure, timeout, or cancellation.

Accidental over-gating exists only when all authoritative facts eventually satisfy the same protected invariant but order/merge/reconciliation discards them before structural publication. Any changed predicate requires:

1. a candidate-failing positive case;
2. negative siblings for every neighboring excluded state;
3. source proof that no host/inferred authority reaches built-in child HTTP;
4. no `Unknown → Fresh` shortcut and no child-id authoritative join.

## Implementation Plan

### Phase 0 — Test-first reproduction and historical localization

1. Compare baseline `474eb7e`, initial Plan v6 product commit `09a5e526e4a685a8e3caad0afaf2a1943d216f1f`, subsequent repair commits, and candidate `41c4ffd` at every stage in the evidence ladder.
2. Add Controls and Avalonia.Headless test support to `OpenCodeAvalonia.Runtime.Tests`; link the existing shared headless test session and reuse Runtime fake-server/provider helpers.
3. Add one real `OpenCodeRuntimeSession` + attached `OpenCodeControl` deterministic test that drives canonical `message.part.updated`, exact origin/input reconciliation, running activity, parent completion/acquisition, final receipt, and resumed exclusion.
4. Extend the existing selected-current-RID deterministic Task scenario with an attached headless Control before product repair. Use its existing child-work gate to assert the running row before release and the final/resumed behavior afterward.
5. Assert stage values, public `SessionBoundTasks`, exactly one UI-thread `TaskStarted` and `TaskFinished`, active exact navigation, current terminal-exact detail navigation when that state is present, blank-child receipt non-navigation, actual identity-mapped visual text/visibility/bounds, running→final replacement, immutable prior receipt, and resumed exclusion.
6. Record candidate-red evidence on unmodified `41c4ffd` for the selected-artifact composition and, when its ordering reproduces the fault, the fast fake-server composition. If the fake path is green, continue to the stronger selected-artifact path before declaring reproduction failure.
7. If neither deterministic path reproduces the regression, stop with the exact source/test discrepancy. Do not ask the operator for diagnostics.

### Phase 1 — Name the first divergence and choose the narrow repair

1. Diagnose running and completed branches independently using the stage table and ordering matrix.
2. Confirm canonical event envelopes against selected upstream/fork source. Use `message.part.updated` for child part activity and deauthorize `message.updated` part arrays for activity/count/order/clearing unless selected-artifact evidence proves an explicit fork contract.
3. Select exactly one running branch A/B/C and one completed first-divergence branch from the decision tree. A pre-binding buffer is not the default.
4. If branch B is selected, record the evidence-derived capacity, per-identity inspection/retention bounds, aggregate memory budget, expiry, retain/promote/drop state machine, retry replacement/clearing, timer owner/drain order, and every negative sibling in this plan before product edits.
5. Prefer preserving/reconciling already-normalized facts after exact authorization over weakening classification/provenance or adding presentation fallbacks.
6. Record the exact predicate/state transition changed and every negative sibling it could affect.

### Phase 2 — Implement the root-cause repair

1. Change only the first divergent producer, reconciliation, publication, or projection boundary and tightly coupled callers, plus the confirmed adjacent noncanonical `message.updated` activity-authority correction.
2. Implement only the selected decision-tree branch. If branch B was not proven, add no pre-binding buffer. If it was proven, implement the evidence-derived bounded design recorded in Phase 1 and keep every authoritative map/publication structural-task-keyed.
3. Preserve completion receipt immutability, acquisition revalidation, cancellation/drain, non-persistence, and fixed private failure behavior.
4. Add no new public API unless the existing repo-owned preview contract cannot represent the proven state; if changed, update all current callers/docs in the same candidate.

### Phase 3 — Close the complete matrix

1. Make the candidate-red composition test green without changing its acceptance assertions.
2. Add/rerun focused positive, negative, observed-ordering, selected-branch race, reuse, threading, privacy, nested projection, and invalidation tests from this plan.
3. Prove source-versus-presentation fingerprints independently:
   - no-summary → running → final changes only the owning presentation row;
   - raw source detail changes still repaint with unchanged summary;
   - visibly equal/timestamp-only summaries do not churn.
4. Prove background Runtime work and nonblocking callbacks, UI-thread Control publication/events, and no repair-path `.Result`, `.Wait()`, or `GetAwaiter().GetResult()`.

### Phase 4 — Selected artifact and visual semantics

1. Rerun the Phase 0 selected-current-RID attached-Control scenario unchanged against the repaired product candidate.
2. Before releasing the child work gate, assert selected-sidecar normalized Task input has no `task_id`, exact origin exists, Runtime has authorized running activity, exactly one UI-thread `TaskStarted` occurred, active navigation is available, and the actual Control row shows the summary.
3. After completion, assert verified visible count/duration, exactly one UI-thread `TaskFinished`, receipt navigation removal, then run the resumed call and assert no inherited secondary line while the prior receipt remains immutable.
4. If raw event shape/order cannot be observed through an existing safe test-owned route, mark only that raw-shape assertion blocked; do not substitute mocks for the selected-artifact visible-row claim.
5. Repair `control-tool-projection` completed fixture to a valid blank-child verified receipt or valid current exact completion.
6. Add snapshot preflight for active/final exact text, `HasActivitySummary`, effective visibility/positive bounds, resumed empty/effectively-hidden secondary with no visible gap, one disclosure target, complete status at 360 DIP, and no standalone activity row.
7. Generate and inspect `900x700` and `360x700`; snapshots remain fixture/layout proof, not Runtime composition proof.

### Phase 5 — Preservation, docs, and handoff

1. Preserve focused expansion/focus/no-steal, off-bottom anchor, bottom-follow, pointer/Enter/Space, raw detail, Todo, copy/open, tooltip/help/automation, exact navigation, events, and sample consumers.
2. Ensure each tool row still has exactly one disclosure Button and no new focus target; preserve existing expanded copy/open/navigation action focusability. Automation name retains complete primary/status/expanded state; help/tooltip contains only the current bounded secondary and removes stale running text at completion.
3. Review/update `docs/architecture/current-state.md`, `docs/reference/control-contract.md`, and `docs/reference/transcript-projection.md`; update other docs only if actual behavior/contracts change.
4. Reconcile this plan, automated validation ledger, pending Manual Blocker row, and final product diff/caller scan.
5. Commit the automated-green product candidate as `C`, record exact tree `T`, and prove the checkout-scoped Windows artifact and selected sidecar identities correspond to `C/T`.
6. Run the one operator checkpoint against `C/T` only if the operator chooses to perform it.
7. Record the explicit acceptance or `not run` status in this plan, then create one strictly docs-only closeout commit `D`. Prove `C..D` changes no product/test/build/runtime content and state that automated/manual product evidence remains anchored to `C/T` and its artifact.
8. Report both `C/T` and `D`, final clean state, and open manual status if applicable. Do not push, merge, clean up, or launch GUI applications without separate authorization.

## Privacy, Persistence, And Threading Proof

- Data classification is explicit:
  - allowed existing public facts: structural task key, current exact child reference needed for navigation, parent Task row input/output/error/details/actions, and their existing task events/workspace-private snapshot behavior;
  - allowed new presentation facts: bounded retry/tool title/observed count/verified duration;
  - forbidden new exposure: privately fetched child-page prompt/output/error/body, pre-binding routing hints, private acquisition identities/failures, transport/parser data, headers, routes, and cursors.
- Place a forbidden sentinel only in child-page data that is not already represented in the parent Task row; assert absence from secondary text, public lifecycle/task objects beyond existing allowed identities, `LastError`, exceptions, Runtime/Control diagnostic values, snapshots, autosave, and persisted presentation state.
- Place a separate preservation sentinel in existing parent Task raw fields and assert it remains unchanged through expanded projection, copy, task events, and workspace-private snapshots.
- Existing bounded tokenized eligibility/drop reason codes may remain, but their values must not contain forbidden sentinels, pending hints, raw private identities, transport/parser details, or acquisition data.
- Permit only normalized bounded retry/tool-title/count/duration facts already allowed by the contract.
- Acquisition/scheduler/transport failure remains omitted/fixed-classification behavior and never explains absence in product UI.
- Assert Runtime transport/parser/acquisition work is not executed on the UI thread, no I/O occurs while holding Runtime state locks, event callbacks do not await acquisition, Control synchronization/public events occur on `Dispatcher.UIThread`, and reset/dispose prevents late publication.
- Keep this proof path-scoped; do not broaden into unrelated existing composer helpers.

## Final Manual Acceptance Checkpoint

After every automated tier is green and product candidate `C/T` is committed, request exactly one operator-owned Windows run against that immutable commit/tree and checkout-scoped artifact. Freeze this checklist before asking:

- fresh active foreground Task shows the expected bounded running activity/count secondary line;
- the same fresh Task shows the verified completed count/duration secondary line;
- a resumed `task_id` Task shows no visible secondary content or layout gap;
- primary `<Agent> Task — <description> — <Status>` grammar and complete literal status remain unchanged;
- ordinary disclosure, expansion, keyboard/pointer behavior, and any exercised existing detail/navigation actions remain usable.

The acceptance request must use this scoped wording:

```text
I am taking this single Windows manual QA run as proof of:
- the live running, completed, and resumed Task secondary-line behavior listed above;
- unchanged visible primary/status grammar for those exercised rows.
Scope covered: exact commit <sha>, tree <tree>, checkout-scoped artifact <identity/path>, Windows <version>, selected current-RID custom sidecar <identity>, and the scenarios actually exercised.
Scope not covered: formal accessibility certification, unexercised providers/models/task shapes, non-Windows platforms, and any interaction not listed above.

Do you accept this as validation evidence for this implementation?
```

Record the operator's explicit answer and exact identities in the docs-only closeout commit `D`. A casual “looks good,” silence, or ambiguous response is not acceptance. If the run or checkpoint is not performed, record `not run` in `D` and keep visual acceptance open without requesting diagnostic logs or entering a test/fix loop. The handoff must state that manual evidence targets `C/T`, while `D` changes documentation only.

## Validation Strategy

Run only after implementation authorization, from the assigned task worktree, and report every tier separately as `passed`, `failed`, `timed out`, `blocked`, `not run`, or `not applicable`:

1. Candidate-red integrated regression on unmodified `41c4ffd`, then exact green rerun after repair.
2. Focused Core/Runtime/Controls composition, lifecycle, privacy, threading, nested projection, interaction, and snapshot-preflight tests by exact name.
3. `dotnet build OpenCodeAvalonia.sln -m:1`.
4. `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1`.
5. `bash scripts/run-slow-tests-with-sidecar.sh --filter "Risk=TranscriptRendering"`.
6. `bash scripts/run-slow-tests-with-sidecar.sh --filter "Risk=TranscriptScroll"`.
7. `bash scripts/run-slow-tests-with-sidecar.sh --filter "Risk=RuntimePolling"`.
8. `bash scripts/run-slow-tests-with-sidecar.sh --filter "Risk=RuntimeSidecar"`.
9. `bash scripts/run-slow-tests-with-sidecar.sh --filter "Risk=ControlRichSurface"` when capability/toggle surfaces or shared Control synchronization change; otherwise record `not applicable` with reason.
10. `bash scripts/run-slow-tests-with-sidecar.sh` because the repair crosses Runtime, Control, transcript rendering, and live artifact seams.
11. `dotnet run --project tools/OpenCodeAvalonia.UiSnapshots -- --out .ui-snapshots --only control-tool-projection --sizes 900x700,360x700` plus semantic preflight, manifest sanitation, and owner inspection.
12. `git diff --check`, conflict-marker scan, targeted stale-wording scan, complete task diff/outgoing-range/secret/private-artifact/gitlink review, staged diff, product candidate `C/T` commit, and checkout-scoped artifact identity proof.
13. One final operator-owned Windows smoke and explicit acceptance checkpoint against `C/T`. No diagnostic loop. If not performed or not explicitly accepted, report `not run`/open and keep visual acceptance open.
14. Docs-only closeout `D`: record manual status and final ledgers, prove `C..D` touches no product/test/build/runtime content, and verify final clean committed state.

If the selected current-RID artifact cannot exercise the existing required route/event/control path, record `blocked` and stop. Do not weaken the claim, substitute fake transport as artifact proof, or edit upstream without a new explicit decision.

## Accepted Review Findings And Dispositions

| ID | Finding | Disposition in Plan v4 |
| --- | --- | --- |
| F1 | Plan lacked the complete A2 classification/activity matrix and assumed one divergence | Accepted: full matrix and separate running/completed stage ladders added |
| F2 | Existing proof skipped real lifecycle ordering and canonical event forms | Accepted: canonical envelope and deterministic ordering/lifecycle matrix added |
| F3 | No concrete real-Runtime/attached-Control test home or selected-artifact Control proof | Accepted: `Runtime.Tests` integration seam and artifact composition frozen |
| F4 | A1-A8 preservation/caller obligations were catch-all wording | Accepted: R1-R10 traceability and preservation phase added |
| F5 | Actual Avalonia DataContext/binding, invalidation, nested, interaction, and accessibility proof was missing | Accepted: visual-stage, fingerprint, nested, semantics, focus/viewport gates added |
| F6 | Snapshot completed fixture was invalid and preflight could pass without a secondary line | Accepted: fixture correction and fail-fast semantic preflight required |
| F7 | Gate changes, privacy/persistence, races, and threading were not evidence-closed | Accepted: gate table and explicit safety proof added |
| F8 | Build/risk/docs/manual/handoff tiers were incomplete | Accepted: named validation, docs, blocker, and exact-candidate handoff gates added |
| F9 | Plan v2 reversed original A1-A8 and active-plan authority | Accepted: current user/A1-A8 now precede this repair plan and cannot be weakened by it |
| F10 | Noncanonical `message.updated` part arrays remained authorized | Accepted: deauthorize for activity/count/order/clearing absent explicit selected-artifact fork proof |
| F11 | Pre-binding retention lacked bounded ownership semantics | Superseded by root-cause strategy: buffer is conditional and must receive evidence-derived bounds/state/timer ownership before edits |
| F12 | Candidate-red artifact proof and R4 public lifecycle outputs were deferred | Accepted: selected-artifact attached-Control red proof and events/navigation moved to Phase 0 |
| F13 | UI wording required removing the dormant control and existing action focusability | Accepted: require effective invisibility/no gap and no new focus target while preserving action focus |
| F14 | Final manual run lacked a durable acceptance checkpoint | Accepted: one exact-identity checklist and explicit acceptance question frozen |
| F15 | Diagnostic prohibition conflicted with bounded tokenized Task Truth reasons | Accepted: preserve reason codes while prohibiting raw/private values and acquisition detail |
| F16 | Plan v3 prematurely froze speculative pre-binding architecture | Accepted: candidate-red decision tree selects classification, pre-binding, Controls race, or no running repair |
| F17 | “Canonical latest” overstated chronology available from received events | Accepted: ordering is deterministic only among retained canonical observations and never bridges retry/missed chronology |
| F18 | ToolActivity-only Controls synchronization race remained unisolated | Accepted: deterministic barrier branch added and repaired only if candidate-red |
| F19 | Retry, memory, expiry, and timer semantics were under-evidenced | Accepted: required only if branch B is selected, with explicit bounded identity/memory, replaceable retry, `TimeProvider`, and drain contract |
| F20 | Active-only navigation contradicted current exact terminal detail navigation | Accepted: preserve active-only chips, current-exact details including terminal rows, and receipt non-navigation |
| F21 | Privacy assertions conflated child acquisition data with public parent Task data | Accepted: allowed/forbidden data classes and separate forbidden/preservation sentinels added |
| F22 | Manual recording changed the candidate identity it purported to validate | Accepted: automated-green product `C/T`, manual artifact checkpoint, then docs-only closeout `D` with carry-forward proof |
| F23 | Static root-cause evidence identifies non-Fresh as strongest shared gate but cannot prove live cause | Accepted: classification captured first; running/completed repair branches remain candidate-evidence-driven |

No P2 expansion was accepted. No finding requires a product decision.

## Parent Coverage Register

| Obligation | Authority | Owner / challenger | Evidence boundary | State | Result / remaining proof |
| --- | --- | --- | --- | --- | --- |
| Complete R1-R10 and A1-A8 coherence | user + Plan v6 | comprehensive lead / parent | plan, docs, source, tests | covered | F1, F4, F8-F9, F13-F14, F20, F22 incorporated; executable proof deferred |
| Runtime-to-Control provenance and lifecycle | A2/A7 | provenance specialist / privacy specialist | Core/Runtime/Controls source and tests | covered | F1-F3, F7, F10-F12, F16-F20, F23 incorporated; root cause implementation-proof-required |
| Representative fixture/artifact fidelity | A8 | proof specialist / comprehensive lead | tests, selected source schemas, tooling | covered | F2, F3, F6, F8, F10, F12 incorporated; live artifact proof deferred |
| Avalonia visual/invalidation/interaction/accessibility | A1/A5/A6 | Avalonia specialist / comprehensive lead | Controls source, AXAML, headless tests/tool | covered | F5-F6, F13 incorporated; snapshots/manual deferred |
| Privacy/security/threading/races/lifecycle | Plan v6 boundaries | privacy specialist / provenance specialist | Runtime/Controls source/tests | covered | F7, F10-F11, F15-F19, F21 incorporated; executable race/privacy proof deferred |
| Product/sample/upstream boundaries | AGENTS + decisions | comprehensive lead | current docs and callers | covered | no material finding; no upstream/sample workaround planned |
| Docs, manual checkpoint, commit/handoff | AGENTS + A8 | comprehensive lead / proof specialist | docs/playbooks/plans | covered | F8, F14, F22 incorporated; final candidate evidence deferred |

No planning-critical row is partial or blocked. Runtime, selected-artifact, snapshot, and manual claims remain explicitly deferred proof, not planning evidence.

## Material Assumptions And Proof Routes

| Assumption | Planning state | Consequence if wrong | Proof route |
| --- | --- | --- | --- |
| The existing selected artifact exposes the required current Task/origin/message routes | implementation proof required | block rather than edit upstream or weaken claim | selected-artifact integrated test |
| The live failure is within the mapped Runtime-to-Control stages | implementation proof required | stop with exact unreproduced seam; no operator diagnostics | candidate-red composition test |
| Running and completed omissions may be independent | conservatively defaulted | diagnose and repair each first divergence separately | dual stage ladder |
| Non-Fresh effective classification is the strongest source-supported shared suppressor | implementation proof required | if Fresh is confirmed, reject a one-cause assumption and use separate branches | Phase 0 stage capture |
| A pre-binding buffer may be unnecessary | conservatively defaulted to no buffer | add it only if artifact evidence proves event-before-binding loss and no backfill | running branch B decision gate |
| `message.part.updated` is the canonical running part envelope | proven from selected source; artifact confirmation required | do not authorize `message.updated` arrays without proof | source plus selected-artifact observer if available |
| Existing UI slot and precedent remain correct | proven from AXAML and current authority | no visual redesign needed | source/headless/manual final confirmation |
| Existing public preview contracts can represent the repaired state | implementation proof required | update all current callers/docs if a narrow repo-owned API change is necessary | caller/source review and build/tests |

## Human Decisions

None. Test placement, sequencing, matrix coverage, validation selection, and conservative fail-closed behavior are evidence-driven implementation-owner decisions.

Stop for a human decision only if evidence shows the repair requires weakening a locked privacy/provenance/classification boundary, changing an external/upstream protocol contract, or adding an upstream seam not present in the selected artifact.

## Blockers And Residual Risks

- **Superseding pause — 2026-07-14:** repeated operator-owned Windows runs against the current checkout reported that the previously visible Task secondary line remained absent. Commit review confirmed that aggregate `message.updated` child activity extraction existed through `67f3dc0` and was removed at `6094461`; all later product candidates inherited the removal. Automated edge-event proof therefore did not represent the operator's working live route. This product repair is not accepted and is paused. Current understanding and the required edge-first plus bounded aggregate/reconciliation direction live in `docs/architecture/task-activity-event-model.md`. Build the real-provider headless Live Smoke utility before resuming this bug; do not request more Windows diagnostic iterations.
- Running branch B was selected after two complete-slow-suite runs proved that the canonical child tool event can arrive before exact binding, remain permanently unpublished for 30/90 seconds, and leave the session held in `WaitingForTool`. Root-cause investigation `session-id-0270` traced the one-shot drop to the pre-binding activity gates and absence of replay. The bounded product repair is implemented and awaits final cumulative validation/review.
- The completed path did not reproduce a product projection defect: the completed canonical/public/projected row retained its final summary, and opening the existing completed Working disclosure materialized the identity-matched visual row with visible positive bounds. The initial completed visual failure inspected a deliberately collapsed/non-materialized nested row and was not a product divergence.
- The proven defect was representative-proof integrity: `control-tool-projection` used an invalid non-empty-child verified receipt and its preflight did not require Task summary semantics. The fixture now uses a blank-child receipt and preflight requires active/final summaries plus resumed exclusion.
- Selected-artifact raw event ordering is runtime-only evidence and may remain unavailable; the visible selected-artifact Control path is still mandatory.
- Final Windows confirmation is operator-owned and cannot be claimed until performed once against the exact checkout-scoped final candidate artifact.

## Implementation Evidence — 2026-07-14

- Candidate stage proof: selected-current-RID Runtime plus attached headless Control passed under natural ordering for exact-fresh running summary, exactly-once UI-thread events, completed public/projected/expanded-visual final summary, blank-child receipt non-navigation, pagination, immutable final aggregate, and supplied/resumed exclusion. The completed line requires the verified positive count and includes duration only when the selected artifact supplies an authoritative duration.
- Natural-order branch-B reproduction: complete slow-suite runs failed twice on unmodified product behavior after 30 seconds and 90 seconds respectively, with the parent held in `WaitingForTool`, exact lifecycle later present, and no running summary. Timeout tuning was rejected; `session-id-0270` localized the event-before-binding drop. `SharedGlobalChildActivityBeforeExactBindingPromotesAfterReconciliation` then deterministically failed after event receipt and exact reconciliation but before summary promotion; the unchanged acceptance turned green after the Runtime repair. The selected-current-RID harness again uses natural event ordering rather than a binding-first provider barrier.
- Branch-B bounded design: pending state is session/workspace-local and keyed only by bounded child identity; capacity is 64 children × 64 normalized tool identities, each identity is at most 512 UTF-16 code units, and expiry is ten monotonic seconds through the injected `TimeProvider`. Pending state is non-public/non-persisted, stores no raw child payload/transcript, promotes only through one active exact/fresh/foreground binding, and drops supplied/malformed/ambiguous/background/terminal or expired state. One replaceable retry slot is retained per child; ordinary tool observations do not clear it, while idle/busy status replacement may. Reset clears pending state, and disposal cancels then drains timer callbacks before synchronization primitives are released.
- Completed-path finding: canonical/public/projected final summary was present; the missing visual was inside the intentional collapsed Working disclosure. Opening that existing disclosure produced identity-matched visible text with positive bounds.
- Snapshot proof: `control-tool-projection` now uses a valid blank-child verified receipt; semantic preflight requires `↳ Glob: Scanning fixture files`, `↳ 12 toolcalls · 1m 5s`, and no resumed summary. Headless 900x700 and 360x700 generation, exact dimensions, sanitized manifest, and owner inspection passed.
- Final repair validation passed for every affected path: solution build with zero warnings; focused child-activity/lifecycle matrix (27); exact selected-current-RID natural-order attached-Control proof; and a clean full fast suite immediately before the final two-line event-stamp/non-cancellable-revert change (2,203 passed, 4 Windows-only skipped). The final broad-fast attempt hit unrelated acquisition-order and Zellij headless-cleanup flakes; exact reruns passed. The previously clean `Risk=RuntimePolling` (2), `Risk=RuntimeSidecar` (54), and complete slow suite (35) remain applicable outside the later narrow lifecycle delta; all affected Task proof and review tests were rerun on final source. Later broad sidecar attempts encountered intermittent unrelated fake-provider max-step/request-routing failures in reasoning, active-run, staged-context, and create/stream/cancel tests; each exact rerun passed, including the selected Task proof. The sanitized 900x700/360x700 snapshots remain applicable because no post-provisional Controls, snapshot-fixture, or visual code changed. `Risk=ControlRichSurface` is not applicable because product Control synchronization/capability code did not change. Manual Windows smoke is not run.

## Review Record

First-wave frozen Plan v1 reviewers:

| Session | Coverage | Verdict |
| --- | --- | --- |
| `session-id-0279` | comprehensive plan coherence and A1-A8 trace | comprehensive-complete with five P1 gaps |
| `session-id-0278` | Runtime-to-Control provenance and exact lifecycle | specialist-incomplete with five P1 gaps |
| `session-id-0277` | fixtures, selected artifact, and proof quality | specialist-incomplete with four P1 gaps |
| `session-id-0276` | Avalonia presentation/invalidation/interaction/accessibility | specialist-complete with six P1 gaps |
| `session-id-0275` | privacy/security/threading/races/lifecycle | specialist-complete with four P1 gaps |
| `session-id-0274` | frozen Plan v2 holistic comprehensive challenge | comprehensive-incomplete with seven P1 gaps |
| `session-id-0273` | frozen Plan v3 holistic comprehensive challenge | comprehensive-incomplete with eight P1 gaps |
| `session-id-0272` | post-two-failure source-level root-cause investigation and architecture reset | comprehensive-complete; live first divergence remains executable-proof-required |
| `session-id-0271` | targeted Plan v4 review of F11/F16-F23 and material adjacency | targeted-verified; no material findings found under the stated coverage |

Duplicate mechanisms were consolidated into F1-F23. All material P1 findings are accepted and incorporated. There were no P0 findings, genuine human decisions, reviewer mutations, or accepted P2 scope expansions.

Implementation cumulative review:

| Session | Candidate | Coverage | Verdict and disposition |
| --- | --- | --- | --- |
| `session-id-0269` | commit `67f3dc027a849f0eb872b1517c03517da79cf2a8`, tree `b9a3780060a73ebdb6a5df121bb24b77050e5acf`, base `14bca04` | concurrency, expiry, reset/dispose, authority/privacy, bounds, event authority, tests, and live-truth docs | six P1 findings; exact/Unknown retention, timer invalidation/clear/drain, elapsed-time wrap safety, noncanonical `message.updated` deauthorization, pending-only child-id gating, and docs/test gaps were repaired. The requested 513-unit exact-child positive was not added because the pre-existing structural parser normalizes task child identities to 160 text elements before exact binding; the candidate's additional pre-match 512 check was nevertheless removed from the exact path. |
| `session-id-0269` | commit `609446165bbcbd6047b2028aaa02d90ea2473fca`, tree `554c8dc7a0d55d2f4b2ceca0794be5e88b0bed41` | targeted R-01–R-06 remediation review | R-01/R-03/R-04/R-05 verified; R-02/R-06 remained open through three P1 adjacencies: an in-flight event writer after clear, event-after-definitive-disqualification retention, and missing Undo/Redo invalidation. All three are repaired in the next candidate through post-lock event/activity-generation revalidation, a shared pre-retention disqualification predicate, and accepted-revert invalidation/drain. |
| `session-id-0269` | commit `3b93c6f64fae171c23bf904236ed802f81afa73f`, tree `dac35f970675b80caf90ff20a3104f7583438aad` | targeted N-01/N-02/N-03/R-06 verification | N-01 and N-02 verified. N-03 remained open because accepted revert invalidation still honored caller cancellation and activity generation was stamped after event receipt. Both are repaired in the next candidate by making post-acceptance invalidation non-cancellable and stamping generation at event receipt; timer-count and FIFO barriers prove stale writers never retain. |
| `session-id-0269` | commit `ef27438d5129249fad408c81ea581d079c2a12cb`, tree `fd86951ec32deae6d1409980b64e7ed8b5496403` | targeted N-03/R-06 closure verification | Non-cancellable accepted invalidation verified. One instruction-window P1 remained because generation was stamped after JSON parsing; the final closure moves the stamp to handler entry before parsing or event-type extraction. |
| `session-id-0269` | commit `78571920c4d09ac1310c6744d69cb14a66c86218`, tree `b4f203d148b0ad740f5fb558434229349ad1ac9c` | final targeted N-03/R-06 closure confirmation | `targeted-verified`; handler-entry receipt stamping, post-lock revalidation, non-cancellable accepted Undo/Redo invalidation, drain order, tests, and plan truth verified with no new P0/P1 findings. All targeted hard risks are closed. |

Accepted review repair proof covers Unknown→Fresh promotion; supplied/malformed/ambiguous/background/terminal/conflicting pre-retention rejection and later drop; 64×64 capacity and every retained identity component; retry replacement/tool preservation/idle clearing; bounded oversized title/retry normalization; near-`long.MaxValue` timestamp wrap and exact expiry boundary; noncanonical message-array rejection; queued late-callback and in-flight-writer reset/disposal barriers; and Undo/Redo invalidation/drain with empty private/public state.

## Plan v1 → Plan v2 Delta

- Added complete authority/evidence inventory and identified the historical baseline without claiming runtime proof.
- Replaced one generic pipeline trace with separate running/completed stage ladders.
- Added exact activity/classification, temporal/lifecycle, gate, privacy, threading, nested, interaction, and accessibility matrices.
- Chose the concrete real-Runtime/headless-Control test home and selected-artifact composition route.
- Required a candidate-red test before product edits and exact stage evidence rather than final-text-only failure.
- Corrected canonical event-fixture and snapshot-fixture/preflight requirements.
- Added A1-A8 traceability, named validation tiers, docs, manual checkpoint, exact-candidate handoff, findings, assumptions, and coverage register.

Plan v2 received its required holistic challenge. That challenge identified F9-F15.

## Plan v2 → Plan v3 Delta

- Corrected authority so the current user outcome and original A1-A8 requirements precede this repair plan.
- Deauthorized noncanonical `message.updated` part-array activity authority absent explicit selected-artifact fork proof.
- Froze one implementable bounded pre-binding observation contract: 64 pending child keys, 64 identified observations per key, one retry, ten-second monotonic expiry, normalized facts only, and exact fresh structural promotion.
- Moved selected-artifact attached-Control candidate-red proof into Phase 0 and added exactly-once UI-thread Task events plus active/receipt navigation assertions.
- Corrected UI acceptance to preserve the dormant bound secondary control and existing expanded action focusability while requiring effective invisibility/no gap and no new focus target.
- Added the exact-identity single-run manual checklist and explicit acceptance checkpoint.
- Preserved existing bounded tokenized Task Truth reason codes while continuing to forbid raw/private acquisition and child data.

Plan v3 received its required holistic challenge. Because it was the second plan-changing holistic failure against the same speculative buffer architecture, the parent stopped routine challenge waves and changed strategy through the recorded root-cause investigation.

## Plan v3 → Plan v4 Delta

- Removed mandatory pre-binding retention and replaced it with candidate-red running/completed decision branches.
- Recorded non-Fresh effective classification as the strongest source-supported shared suppressor without claiming it is the live cause.
- Added a separate deterministic Controls ToolActivity/fingerprint race branch.
- Limited activity ordering claims to retained canonical observations and separated retry chronology.
- Made buffer capacity, identity/memory budgets, retry transitions, expiry timer, and callback-drain semantics conditional on branch-B proof.
- Restored the current navigation split: active chips active-only, current exact detail navigation including terminal exact rows, verified receipts non-navigable.
- Added allowed/forbidden privacy data classes with separate child-private and parent-preservation sentinels.
- Split future handoff into automated-green product candidate `C/T`, exact-artifact manual checkpoint, and docs-only closeout `D`.

The root-cause strategy preserves first-wave baseline coverage and narrows changed rows to F11 and F16-F23 plus adjacent traceability. One targeted read-only re-review of those rows and material adjacency is required; do not run another routine holistic wave.

The targeted Plan v4 review was clean. No later plan mutation changed architecture, scope, contracts, representative evidence classes, lifecycle/provenance, or proof routes. First-wave baseline coverage plus fresh changed-row coverage therefore remains applicable, and Plan v4 is planning-saturated.

## Flat Done Ledger

- [x] Reopened acceptance from operator candidate smoke.
- [x] Preserved the no-manual-diagnostic-loop requirement.
- [x] Read current authority, contracts, transcript reference, test selection, current plan, and original Plan v6.
- [x] Loaded `worktree-flow`, `max-confidence`, and Avalonia guidance.
- [x] Verified the assigned worktree, branch, clean planning baseline, and commit identity.
- [x] Froze Plan v1 and completed five required read-only first-wave reviews.
- [x] Consolidated every material finding into F1-F8.
- [x] Revised the active artifact to Plan v2 with complete traceability, evidence, implementation, validation, and blocker routes.
- [x] Completed the required holistic Plan v2 challenge.
- [x] Consolidated and dispositioned challenge findings F9-F15.
- [x] Revised the active artifact to frozen Plan v3 with explicit event authority, bounded pending ownership, selected-artifact candidate-red sequencing, corrected UI/diagnostic semantics, and manual checkpoint.
- [x] Completed the required holistic Plan v3 challenge.
- [x] Stopped repeated holistic waves after two plan-changing failures and completed a dedicated root-cause investigation.
- [x] Consolidated and dispositioned findings F16-F23.
- [x] Revised the active artifact to frozen Plan v4 with a test-first decision tree and no speculative default buffer.
- [x] Completed targeted re-review of F11 and F16-F23 plus material adjacency with no material findings.
- [x] Reconciled all findings, assumptions, coverage, proof routes, blockers, and human decisions; Plan v4 is planning-saturated.
- [x] Docs-only validation passed for the final Plan v4 artifact; the coordinator reports the repo-required local plan-commit identity in the external handoff.
- [x] Received the later explicit user prompt authorizing implementation.
- [x] Built the selected-current-RID Runtime-to-headless-Control composition harness with bounded dispatcher ownership and candidate-stage evidence.
- [x] Identified the completed apparent red state as the intentional collapsed Working disclosure, not a missing summary application.
- [x] Reproduced and localized running branch B: canonical activity can precede exact binding and is dropped without replay.
- [x] Completed read-only root-cause investigation `session-id-0270`; rejected timeout tuning and a blocking in-handler wait as non-solutions.
- [x] Repaired the invalid completed snapshot fixture and made semantic preflight fail unless active/final summaries and resumed exclusion are present.
- [x] Implemented bounded normalized pre-binding retention, exact-fresh promotion, elapsed monotonic expiry, complete disqualification/conflict handling, capacity/identity bounds, noncanonical message-array deauthorization, reset cleanup, and queued-callback disposal drain for running branch B.
- [x] Created provisional candidate commit `67f3dc0` and completed cumulative hard-risk review `session-id-0269`.
- [x] Repaired the first cumulative review findings and passed the expanded focused and Runtime-fast validation.
- [x] Completed targeted remediation review on `6094461`; repaired its three remaining P1 lifecycle adjacencies and expanded the focused matrix to 26 passing cases.
- [x] Completed targeted verification on `3b93c6f`; repaired its two remaining Undo/Redo acceptance gaps and expanded the focused matrix to 27 passing cases.
- [x] Completed post-review final-tree fast, focused, risk, selected-artifact, and complete-slow validation.
- [x] Created automated-green candidate commits and completed targeted re-review through `ef27438`.
- [x] Completed targeted closure verification of the final handler-entry generation stamp at `7857192`; all targeted hard risks are closed.
- [x] Received repeated Windows rejection evidence: the previously visible secondary line remained absent; current product candidate is not accepted.
- [x] Paused Task-line implementation and recorded aggregate-state versus edge-event chronology and future direction in `docs/architecture/task-activity-event-model.md`.
- [ ] Resume Task-line implementation only after real-provider headless Live Smoke exists and proves the exercised live event provenance/UI path.
- [x] Preserved the validated automated product repair in durable task-branch commits.

## Manual Blocker And Bypass Ledger

| Item | Owner | Status | Allowed bypass | Completion effect |
| --- | --- | --- | --- | --- |
| Repeated manual diagnosis/screenshots/logs | none | explicitly rejected | none | automated proof must reproduce the regression |
| Operator logs, secrets, runtime config, or personal data | operator | not requested | sanitized deterministic fixtures only | no effect; product proof must not depend on them |
| Selected current-RID artifact path | implementation owner | exact affected Task proof passed on final source; prior broad risk/slow passes remain applicable and unrelated later broad flakes passed exact reruns | no fake/source-only substitution | satisfied for automated acceptance |
| Windows GUI confirmation | operator | failed/rejected after repeated runs | none | candidate is not accepted; no more Windows diagnostic iteration before Live Smoke evidence |
| Interactive GUI launch by agent | operator authorization | unauthorized | none | agent reports `not run`; never launches implicitly |
| Upstream change | human decision if required | not planned | none | stop if selected artifact lacks the required seam |

## Next Action

Build and prove the opt-in real-provider headless Live Smoke utility. Do not modify the paused Task secondary-line product path in that scope.
