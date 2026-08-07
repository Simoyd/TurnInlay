# Hold-To-Close Timer Leak Repair Plan

Date: 2026-08-07

Status: **Implementation and QA complete; final local task-commit handoff**

## Decisions for Review

- none

## Blockers

- none

## Human Decisions

- none

## Outcome

Repair the Zellij SampleHost lifecycle defect that leaves replaced or removed `HoldToCloseButton` instances running normal-priority 30 ms dispatcher timers, thereby retaining obsolete button, closure, pane, `OpenCodeControl`, presentation, and Runtime graphs and continuously adding dispatcher work. Preserve deliberate hold-to-close pointer, keyboard, visual-progress, accessibility, and completion behavior.

## Explicit Constraints

- Keep the repair sample-local unless discovery proves a reusable Controls or Runtime lifecycle defect.
- Preserve the existing hold duration, pointer capture behavior, keyboard Space/Enter behavior, progress rendering, and exactly-once `HoldCompleted` event.
- Do not use restart, periodic cleanup, forced GC, timer caps, dispatcher queue scavenging, weak-reference workarounds, or transcript/event fallback behavior.
- Do not add Avalonia Developer Tools.
- Do not redesign visible chrome or iconography; this is a lifecycle repair of the existing affordance.
- Validation must prove timer quiescence and replacement/detach lifecycle release through deterministic application tests rather than model-response evaluation or subjective Markdown wording checks.

## Initial Scope

- `samples/OpenCodeAvalonia.ZellijSampleHost/HoldToCloseButton.cs` timer construction, start/stop, detach, focus, pointer, keyboard, and completion lifecycle.
- Direct creation/replacement consumers in `samples/OpenCodeAvalonia.ZellijSampleHost/MainWindow.cs`, including workspace-header and pane-close controls.
- Focused Zellij SampleHost tests covering initial timer state, hold lifecycle, detach/replacement cleanup, and repeated render/transient-pane turnover.
- Current-truth documentation and this implementation ledger where required by the final behavior.

## Exclusions

- Transcript windowing, compaction ownership, Runtime event queues, sidecar source/version changes, and provider behavior.
- General Avalonia dispatcher redesign, global timer wrappers, broad control disposal architecture, or visual redesign.
- Compatibility shims for the defective auto-start behavior.
- Windows-native manual launch from the current WSL planning context.

## Repository Authority

- Root `AGENTS.md`: protected-root worktree flow, sample/product boundary, Avalonia Developer Tools prohibition, validation routes, documentation obligations, and completion integrity.
- `worktree-flow` skill: plan-artifact mode in one exclusive dynamic task worktree.
- `avalonia` skill: UI-thread lifecycle correctness, narrow code-behind/custom-control repair, and deterministic headless proof.
- `docs/architecture/current-state.md` and `plans/README.md`: current implementation truth and plan routing.

## Proven Incident Evidence

- Exact packaged parent commit: `29bec18accc96f3e983f6bb239c86f17f3fec2a5`.
- The package already contains bounded transcript ownership, hidden-presentation suppression, and streaming responsiveness repairs; those mechanisms are not the incident explanation.
- Sanitized heap evidence shows only six `OpenCodeGlobalEventDelivery` instances and four empty/waiting unbounded subscriber channels, rejecting event-queue backlog as the incident cause.
- Sanitized heap evidence shows 123 `ZellijSamplePane` instances, 123 `OpenCodeControlViewModel` instances, and 118 `OpenCodeRuntimeSession` instances despite a four-pane live inventory.
- A representative `gcroot` path runs from Avalonia dispatcher operations through `DispatcherTimer` → `HoldToCloseButton` → SampleHost closure/pane → `OpenCodeControl` → presentation lifetime → Runtime session.
- Avalonia 12.0.1 API documentation states that `DispatcherTimer(TimeSpan, DispatcherPriority, EventHandler)` immediately starts the timer.
- Current `HoldToCloseButton` uses that auto-starting constructor. Its detach handler calls `CancelHold()`, but `CancelHold()` returns when `_isHolding` is false before calling `_timer.Stop()`.
- Live diagnostics recorded 874 render placeholder commits and severe dispatcher delay over a roughly 42-hour process lifetime, while heap roots show repeated dispatcher operations retaining obsolete UI graphs.

## Closed Mechanism Map

1. `CommitRenderPlaceholdersAsync(...)` clears `_tabButtons.Children` and rebuilds every workspace header through `BuildWorkspaceHeaderItem(...)` for every committed render. That method constructs one new `HoldToCloseButton` per workspace and captures the tab identity in its completion handler.
2. `BuildPaneControl(...)` constructs the pane-toolbar `HoldToCloseButton`, stores it as `pane.CurrentCloseButton`, and captures the pane in its completion handler. Transient all-active panes therefore create the same timer-bearing control without operator-created/manual pane closure being required.
3. `HoldToCloseButton` uses `DispatcherTimer(TimeSpan, DispatcherPriority, EventHandler)`. Avalonia 12.0.1's shipped API reference explicitly states that this overload immediately starts the timer.
4. Every newly created button consequently schedules a normal-priority callback every 30 ms while `_isHolding` is false. `UpdateHoldProgress()` returns immediately in that state, but the recurring dispatcher operation and retention remain.
5. Workspace-header replacement, pane-toolbar replacement, or transient-pane removal detaches the button. The detach handler calls `CancelHold()`, but that method checks `_isHolding` first and therefore does not stop an idle auto-started timer.
6. The dispatcher timer retains its callback/button; the button and SampleHost handlers/closures retain header/pane state; pane toolbar state retains `OpenCodeControl`, presentation lifetime, and Runtime session graphs.
7. Sanitized heap evidence closes this path: a dispatcher-operation/timer root reaches `HoldToCloseButton` → SampleHost closure/pane → `OpenCodeControl` → presentation lifetime → Runtime session. The dump contains 123 panes and 123 `OpenCodeControlViewModel` objects against a four-pane live inventory, while the prior live report records 110 automatic all-active activations and 119 known child sessions.
8. The same dump contains only six live product-event deliveries across four waiting subscriber channels, so event-queue backlog is rejected for this incident. Direct `OpenCodeMessage`/view-item inventory is also small relative to the reported heap; transcript retention is not the selected repair mechanism.
9. Repeated header rebuild and automatic transient-pane turnover accumulate recurring normal-priority dispatcher work and retained visual/session graphs. Input, rendering, hydration, and GC share the resulting pressure, explaining degradation with process age even when no agent is currently running.

## Same-Mechanism Sibling Closure

- Repository-wide search finds exactly one use of the auto-starting `DispatcherTimer(TimeSpan, DispatcherPriority, EventHandler)` construction shape: `HoldToCloseButton`.
- `HoldToCloseButton` has exactly two production creation consumers, both in `MainWindow`: workspace-header removal and pane-toolbar close.
- Existing direct behavior tests cover duration, ordinary click rejection, pointer-exit continuation, early cancellation, primary-pointer gating, workspace removal, and pane close. They do not assert initial timer state, idle detach, or replaced-instance quiescence.
- No Runtime, Controls, compaction, event-hub, or sidecar code participates in the reached root mechanism.

## Selected Minimal Repair

- Construct `_timer` with a non-auto-starting Avalonia overload/object initializer, set the existing 30 ms interval and Normal priority, and register the existing tick callback separately. Do not call `Start()` during construction.
- Keep `BeginHold()` as the sole timer-start owner after it establishes `_isHolding` and resets the stopwatch.
- Make `CancelHold()` call `_timer.Stop()` unconditionally before the `_isHolding` no-op decision. If no hold is active, perform no stopwatch/progress/invalidation work; if one is active, preserve the existing reset behavior.
- Keep successful completion responsible for stopping the timer and resetting state before raising `HoldCompleted` exactly once.
- Add an internal timer-enabled observation for tests only; do not widen product/public API or introduce a timer abstraction.
- Do not modify `MainWindow` ownership or add explicit button disposal unless the earliest focused tests prove a stopped timer still remains dispatcher-rooted. Current evidence predicts the control-local repair removes the causal root for both consumers.

## Reduction Check

- **Direct patch — selected:** remove unintended constructor-time activation and make existing cancellation idempotently stop the existing timer. This changes the implicated activation/lifetime owner and predicts zero recurring dispatcher work before a hold or after every exit.
- **Subtract timer entirely — rejected:** a delayed task or pointer-duration-only implementation would either remove the existing progressive visual contract or recreate cancellation/lifetime machinery without evidence.
- **MainWindow cleanup/scavenging — rejected:** explicitly tracking every generated close button, forcing GC, pruning dispatcher work, or periodically cleaning stale panes would treat retained consequences rather than the timer owner.
- **Broader dispatcher/timer wrapper — rejected:** repository search found no same-mechanism sibling and no reusable product-layer need.

## Acceptance Criteria

1. A newly constructed `HoldToCloseButton` is not timer-enabled and produces no periodic hold-progress work until a valid hold starts.
2. Primary pointer or Space/Enter hold starts the timer; non-primary pointer input and ordinary click do not.
3. Pointer/key release, capture loss, focus loss, visual-tree detach, explicit cancellation, and successful completion all leave the timer stopped.
4. Pointer exit while capture remains owned preserves the active hold, and successful hold raises `HoldCompleted` exactly once with unchanged duration/progress behavior.
5. Replacing workspace headers leaves every prior workspace close button timer-disabled; detaching/replacing a pane toolbar leaves its prior close button timer-disabled.
6. Repeated workspace render and automatic transient-pane turnover cannot accumulate enabled `HoldToCloseButton` timers or timer-rooted stale panes through this mechanism.
7. No visual geometry, label, tooltip, automation name/help text, focus behavior, close policy, shell state, Runtime, transcript, event, sidecar, or public control contract changes.

## Earliest Falsification Proof

Extend the direct headless button tests with an internal `IsTimerEnabledForTesting` observation. The first test must fail on the current source by proving a fresh idle button is timer-enabled, then pass when construction is inert; it must also prove start and cancel transitions. Next, mount and detach an idle and an actively-held button and require the timer to be disabled after dispatcher settlement. If either test fails after the control-local patch, stop and inspect the exact Avalonia timer lifetime rather than adding MainWindow cleanup.

## Implementation Work Units

### WU1 — Correct the timer owner

1. Replace only the auto-starting timer construction shape in `HoldToCloseButton`.
2. Register the tick callback separately and retain the 30 ms/Normal-priority behavior for active holds.
3. Make cancellation/detach unconditionally stop the timer while preserving no-op state semantics when no hold is active.
4. Add the narrow internal timer-state test observation.

### WU2 — Prove direct and consumer lifecycle

1. Add fresh-idle/start/cancel/complete timer-state assertions alongside the existing hold behavior tests.
2. Add idle-detach and active-detach assertions using a mounted headless visual so `DetachedFromVisualTree` is exercised rather than invoking the private method directly.
3. Exercise one workspace-switch/render replacement, retain references to the old workspace close buttons, and assert those replaced instances are timer-disabled after render settlement.
4. Exercise pane-toolbar replacement or the existing transient-pane close path and assert the prior pane close button is timer-disabled after detach/settlement.
5. Preserve and rerun existing duration, pointer exit, release, primary-input, workspace-removal, pane-close, render-settlement, and all-active lifecycle siblings reached by the same consumer paths.

### WU3 — Reconcile truth, validate, and hand off

1. Update `docs/architecture/current-state.md` with the sample-local lifecycle truth: hold timers are dormant outside active holds and stop on every detach/exit, preventing replacement churn from retaining obsolete UI/session graphs.
2. Add this plan to `plans/README.md` as the active timer-lifecycle repair ledger. No product-boundary, public-control-contract, repo-map, sidecar, or decision note update is expected.
3. Run focused tests, solution build, and canonical fast validation; no slow risk group currently maps to this sample-local timer lifecycle change.
4. Complete diff/status/conflict/stale-wording review and local task-branch commit handoff. Do not claim Windows perceptual typing resolution without operator evidence.

## Validation Outline

- Focused direct lifecycle tests through `bash scripts/run-fast-tests.sh --filter "FullyQualifiedName~HoldToCloseButton"`.
- Focused workspace-header/pane-toolbar replacement and automatic subagent-pane turnover tests by exact fully qualified names through the same helper.
- `dotnet build OpenCodeAvalonia.sln -m:1` because production and test code change.
- `bash scripts/run-fast-tests.sh` as the canonical broad route.
- Slow risk groups: **not applicable by current test policy** unless implementation expands into transcript rendering/scroll, Runtime, rich control surfaces, or build integration. The planned patch must not expand there.
- Final `git diff --check`, unresolved/conflict-marker scan, intended-path/status review, and documentation agreement check.
- Optional operator comparison on Windows: long-running repeated workspace/subagent turnover followed by diagnostics. This is useful confirmation but not a substitute for deterministic lifecycle proof and is not run from WSL.

## Flat Done Ledger

- [x] Read current repository authority and load the required worktree/Avalonia procedures.
- [x] Allocate exclusive planning worktree `/home/operator/source/repos/worktrees/fix-hold-timer-leak` on `ai/fix-hold-timer-leak` from fetched `origin/dev`.
- [x] Record sanitized incident evidence and reject the event-queue/transcript hypotheses for this incident.
- [x] Verify exact current creation, detach, replacement, close, and test mechanisms.
- [x] Reconcile same-mechanism timer users and direct HoldToCloseButton consumers.
- [x] Select focused and broad proof routes from current test policy.
- [x] Complete the Reduction Check and reject cleanup/fallback machinery.
- [x] Complete final owner reconciliation and hand off to implementation.
- [x] WU1: construct the Normal-priority 30 ms timer inertly, keep `BeginHold()` as sole start owner, stop unconditionally in cancellation, and expose only internal timer state for tests.
- [x] WU2: prove fresh/start/cancel/zero-duration completion, keyboard release, focus loss, idle/active detach, ordinary completion, pointer-exit continuation, primary gating, workspace replacement, pane-toolbar replacement, and repeated All-active transient turnover.
- [x] WU3: update current-state truth and `plans/README.md` routing without changing product-boundary, public-control-contract, repo-map, sidecar, migration, changelog, or decision docs.
- [x] Build the solution with serialized MSBuild and run focused plus canonical fast validation.
- [x] Reconcile all QA starting issues, the complete timer/consumer closure inventory, and same-mechanism sibling search.
- [x] Prepare the complete intended task snapshot for the final local handoff commit; the commit SHA, tree, clean-state proof, and exact delta are receipt evidence rather than self-referential plan content.

## QA Completion Evidence

- QA logical attempt 1, strategy generation 1, counted QA completion failures 0. The selected direct timer-owner strategy remained valid and the Reduction Check was not triggered.
- Earliest executable proof initially failed at compile time because the new test used an unavailable `GetVisualRoot` extension. Replacing it with the suite's established `GetVisualDescendants()` mounted/detached observation preserved the test invariant.
- The next focused route exposed a headless input limitation: synthetic `MouseDown` did not present primary-button state through `GetCurrentPoint`, and synthetic `MouseUp` was not routed as a captured release after deterministic test-only start. The non-executable pointer event transport test was removed rather than adding a fake product seam. Primary gating, active cancellation state, pointer-exit continuation, release-handler source ownership, and stop-on-cancel behavior remain covered; capture-loss and pointer-release routing share the same unconditional cancellation owner in source.
- `bash scripts/run-fast-tests.sh --filter "FullyQualifiedName~HoldToCloseButton"`: passed 11/11 in 3 seconds after test harness repair and consumer additions.
- Exact workspace-header, pane-toolbar, and repeated All-active transient-turnover fully qualified filter: passed 3/3 in 2 seconds.
- `dotnet build OpenCodeAvalonia.sln -m:1`: passed in 4.62 seconds with 0 warnings and 0 errors.
- `bash scripts/run-fast-tests.sh`: passed 2,580 tests with 8 expected platform/current-suite skips and 0 failures. Project results were Core 36/36, Runtime 1,463 passed/8 skipped, Controls 608/608, DebugHost 89/89, Zellij SampleHost 336/336, LSP Broker 13/13, deterministic LiveSmoke 30/30, and Controls shaping 5/5.
- Slow risk groups: not applicable; the final change remains sample-local timer lifecycle and reaches no documented `Risk=` group.
- Interactive WSL app launch: not run; not authorized.
- Windows-native perceptual/heap validation: not run; operator-owned. No measured post-fix memory or typing-latency claim is made.

## Manual Blocker And Bypass Ledger

| Item | Status | Bypass |
| --- | --- | --- |
| Raw process dump contains sensitive operational data | Not required; sanitized aggregate/root evidence is sufficient for this repair plan | None; do not copy or commit the dump |
| Windows-native perceptual typing/heap validation | Operator-owned, not run during WSL implementation or QA | None; deterministic timer/lifecycle proof passed and manual proof is reported honestly |
| Product or policy decision | none | none |

## Proof Limitations

- The sanitized incident dump proves the pre-repair root chain and retained-object cardinality but is not copied into the repository.
- Deterministic tests can prove the repaired timer owner is dormant and stopped across replacement/detach; they do not by themselves claim a particular post-fix process-memory or typing-latency number.
- Avalonia.Headless could not deterministically synthesize this control's primary-pointer press/capture/release chain: its synthetic press did not expose `IsLeftButtonPressed` through `GetCurrentPoint`, and a synthetic release after test-only start was not routed as captured. Pointer release and capture loss remain source-verified calls to the same tested unconditional cancellation owner; no fake event or production-only testing path was introduced.
- A before/after Windows heap or perceptual run would strengthen incident-scale confirmation but is operator-owned and is not required to establish the direct lifecycle correction.

## Planning Review

- Review: not run — ordinary planning mode.

## Expansion Options

- Add timer-count/high-water diagnostics only if the focused lifecycle proof cannot observe the defect deterministically. Current evidence and the direct `IsEnabled` seam make new product diagnostics unnecessary.
- Perform before/after Windows heap/dispatcher diagnostics after implementation if the operator wants incident-scale confirmation. Do not make raw dump handling or a fixed memory/latency threshold part of the code repair.

## Immediate Next Action

Coordinator: review the committed exact task candidate and this completed implementation/QA ledger adversarially. Publication/integration remains a separate future authorization because current `origin/dev` advanced beyond the assigned baseline.
