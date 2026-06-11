# Subagent Parent-Routed Permissions And Questions Max-Confidence Plan

## Status

- Phase: targeted review-blocker repair implemented; final non-GUI validation evidence recorded for local handoff
- Last updated: 2026-06-11
- Current confidence: high for targeted source-level review-blocker repair; branch is ready for local handoff commit and no live current-RID sidecar or manual GUI proof has been run
- Next action: commit locally on `ai/subagent-parent-routing`; no push, merge-to-dev, cleanup, GUI launch, or live sidecar parity proof was performed in this lane

## Goal

Match OpenCode CLI behavior for controlled foreground subagents:

- controlled subagent/child panes are monitor-only output surfaces
- the parent control owns operator interactions for child permissions and questions
- replies still target the original child session/request
- child approval history remains child-session scoped
- hosts do not manually find or respond through child sessions

## Scope

- Runtime/control support for parent-routed child approval and question requests.
- `OpenCodeControl` built-in UI and `HostBridge` behavior through the parent control only.
- Zellij SampleHost manual controlled-subagent navigation becoming monitor-only after parent routing exists.
- Minimal non-action waiting status for controlled subagent panes, preferably reusing existing status/badge surfaces.
- Safe reconstruction on resume only when exact parent/child/task binding is available.
- Focused tests for runtime, control, HostBridge, approval history, and SampleHost routing/status.

## Out Of Scope

- Host-managed child-session reply plumbing.
- Sample-only approval/question routing workarounds.
- Broad global same-directory permission/question fanout.
- Arbitrary sidecar negotiation or official/ambient sidecar behavior.
- New prompt/editor affordances inside controlled subagent panes.
- Treating orphan, background, ambiguous, or standalone sessions as controlled subagents.

## Authority Inputs

- `AGENTS.md`
- `docs/architecture/current-state.md`
- `docs/reference/control-contract.md`
- `docs/architecture/product-boundary.md`
- Prior read-only investigation in this conversation for CLI parity and current behavior.
- Max-confidence read-only lanes:
  - Core contract/API lens: `session-id-0396`
  - Runtime flow/recovery lens: `session-id-0395`
  - Control UI/HostBridge lens: `session-id-0394`
  - Zellij SampleHost routing lens: `session-id-0393`
  - Validation/proof lens: `session-id-0392`
  - UX/accessibility/precedent lens: `session-id-0391`
- 2026-06-11 finish-plan read-only max-confidence lanes:
  - Branch-delta redundancy/latest-origin truth lens: `session-id-0373`
  - Runtime architecture/stale-state lens: `session-id-0372`
  - Control/Core API and HostBridge lens: `session-id-0371`
  - Zellij SampleHost lifecycle lens: `session-id-0370`
  - Validation/sequencing/docs lens: `session-id-0369`

## Current Plan

1. **Define the controlled-child boundary.**
   - Use deterministic foreground `SessionBoundTasks` / `OpenCodeChildTaskLifecycle` identity as the safe parent-child source.
   - Require active parent session, exact child id, parent id, source message id, tool call id, foreground/non-background task, same compatible workspace/directory, and no duplicate/ambiguous mapping.
   - Fail closed for background, orphan, stale, ambiguous, sibling/cross-workspace, or catalog-only children.

2. **Add reusable runtime parent-routed pending state.**
   - Keep normal `PendingApproval` and `PendingQuestion` scoped to the active session.
   - Add a separate internal/projection path for pending child approval/question requests matched to safe active child tasks.
   - Key routed requests by `{ kind, childSessionId, requestId }`, not request id alone.
   - Extend SSE/refresh handling narrowly for child `permission.*` and `question.*` events only when they match a safe active child task.
   - Avoid custom retry loops unless implementation proves a real route-order gap; prefer existing immediate operator-safety refresh plus targeted repair/revision protection.

3. **Reply through the parent façade but post to the child request.**
   - Parent control built-in UI and parent `HostBridge` return decisions to the parent control/session façade.
   - Runtime rechecks that the child request is still pending and still safely matched before POSTing reply/reject to the original child route.
   - Failed or stale replies preserve pending state and fail closed like current active-session behavior.

4. **Preserve child-scoped approval history.**
   - Parent-routed child approvals must persist/reuse history under the child `request.SessionId`, not the parent runtime `SessionId`.
   - If child-scoped history cannot be implemented safely in the first implementation slice, child-routed `Always`/auto-reuse must be disabled rather than stored under the parent.
   - Questions remain unrecorded unless a later current contract explicitly changes that.

5. **Update `OpenCodeControl` interaction semantics.**
   - The parent control surfaces one actionable pending approval/question at a time from parent plus safe children.
   - Parent-own pending requests take precedence over child requests; child requests follow deterministic foreground task order.
   - `ApprovalRequested` and question routing/`HostBridge` semantics mean "actionable request surfaced by this interactive control," not "originating session owns the control."
   - Add/clarify a question counterpart if needed so approval and question events are not conflated.
   - Monitor controls continue to suppress composer, approval/question action cards, cancellation, runtime actions, and HostBridge auto-response.

6. **Update controlled subagent pane behavior.**
   - Fixed Recent, All Active, and manually opened controlled subagent panes use monitor mode and no user input.
   - Manual child-session navigation only becomes controlled-subagent monitor routing when it is safely bound to the source parent/task.
   - Forks, independent session opens, orphan/restored ambiguous children, and standalone sessions remain normal interactive panes when opened independently.
   - Manual controlled-subagent panes should not pollute fixed-recent rotation, all-active transient cleanup, or source-owned slot registries unless intentionally routed through those modes.

7. **Add passive waiting indication.**
   - Prefer existing status/badge surfaces for `Approval` and `Question` waiting state.
   - If adding a new always-visible child-pane indicator/card/chip/text surface, stop for a UI Affordance Precedent Brief first.
   - The indicator must be non-actionable and accessible, e.g. text/tooltip/automation text that action is handled in the parent pane.

8. **Support safe resume/recovery.**
   - Reconstruct routed child pending interactions only from exact parent session, active deterministic `SessionBoundTasks`, and current `/permission`/`/question` rows.
   - Do not persist parent-owned copies of child pending requests.
   - If exact binding is missing after restart or source-pane close/reset, clear controlled-subagent classification or leave the session independent rather than stranding it monitor-only.

9. **Update docs/contracts after implementation.**
   - `docs/reference/control-contract.md` for parent-routed child interactions, monitor-only controlled subagents, HostBridge semantics, child-scoped history, and safe failure rules.
   - `docs/architecture/current-state.md` when implementation changes live truth.
   - Add a decision note only if the implementation creates durable policy beyond the control contract.

## Defaults And Decisions Made

- Human decision: permissions and questions both participate in parity.
- Human decision: controlled subagent panes are monitor-only.
- Human decision: parent control owns routing and child replies are internal to runtime/control.
- Human decision: orphan/background/ambiguous sessions are not forced into controlled-subagent behavior.
- Human decision: minimal non-action waiting status is acceptable.
- Human decision: safe recovery is desirable but must not invent speculative fallbacks.
- Parent/default decision: use `SessionBoundTasks` as the safe relation boundary.
- Parent/default decision: keep public API narrow; avoid public subagent router or sample orchestration API.
- Parent/default decision: do not broaden event fanout across same-directory sessions.
- Parent/default decision: parent-own pending requests take precedence over child requests; child requests use deterministic task order.

## Synthesized Review Findings

- The current runtime approval/question loaders and reply guards are active-session scoped, so parent-to-child reply requires a real runtime seam, not UI-only changes.
- Current approval history persistence is active-runtime-session scoped and is the largest correctness hazard for child-routed approvals.
- `HostBridge` should remain a parent-control integration hook; hosts should never be given responsibility to locate/respond through child sessions.
- SampleHost cannot safely infer controlled-subagent state from a raw session id or parent-ish metadata alone.
- A new visible waiting indicator beyond existing status/badge surfaces requires a UI Affordance Precedent Brief before implementation.
- Fake-server/source tests can prove OpenCodeAvalonia routing, but selected current-RID sidecar proof is required before claiming live OpenCode CLI parity.

## Post-Merge Branch Delta Analysis

- 2026-06-11 read-only delta review compared `ai/subagent-parent-routing` against merged `origin/dev` after the active-task/session-menu truth work landed.
- Verdict: the branch direction is correct and validation is green, but the branch is not ready to merge without one more focused fix pass.
- Good state:
  - Runtime/control parent-routed approval/question support uses the current state-metadata-first `SessionBoundTasks` truth rather than raw child-session guessing.
  - Active-session pending approval/question remains scoped to the active session, while child pending requests are projected separately through `IOpenCodeRoutedPendingInteractionSession`.
  - Child replies recheck safe binding before posting to the original child request, and approval history/reuse is child-session scoped.
  - `PendingInteractionStateChanged` gives SampleHost passive monitor-pane status without reintroducing child action ownership.
- Follow-up required before merge:
  1. **SampleHost controlled-pane lifecycle/reclassification:** manual child navigation only marks panes as controlled at creation time. If `SessionBoundTasks` truth arrives late, or if an existing pane is focused, the pane can remain independent/interactive. Existing controlled panes also need consistent treatment in focus/fork/reset/retarget paths.
  2. **Fork/focus/reset edge cases:** controlled manual child panes are not `IsSubagentSlot`, so fork focus exclusion and other monitor-pane policies can still treat them like normal panes. Reset/session-target clearing should also clear or revalidate controlled-subagent state.
  3. **Runtime stale-refresh race:** `TryApplyOperatorSafetyRoutesImmediatelyAsync` should use the same `_operatorStateRevision` stale-result guard as the normal refresh path so an in-flight immediate approval/question refresh cannot resurrect a just-resolved direct or routed request.
- Suggested additional tests:
  - Existing/opened-too-early child pane is reclassified to monitor-only when safe `SessionBoundTasks` truth arrives.
  - Fork navigation does not focus an existing controlled monitor child pane as a normal interactive target.
  - Reset/retarget clears or revalidates `IsControlledSubagentNavigationPane` and related subagent reference state.
  - Immediate operator-safety route results are ignored when `_operatorStateRevision` changes during the await.
  - Optional confidence hardening: routed child question HostBridge/UI parity and SampleHost passive question status.

## Max-Confidence Finish Plan After Redundancy Review

- 2026-06-11 read-only max-confidence review confirmed the branch should be **reduced and finished**, not reverted.
- Keep:
  - Runtime/control parent-routed approval/question seam.
  - Child-scoped approval history and child-request reply targeting.
  - Parent-control HostBridge ownership.
  - `PendingInteractionStateChanged` as a public boolean-only passive status event for monitor panes.
- Reduce or undo before merge:
  1. **Remove branch-local/raw SampleHost child inference.** Do not classify or register manual controlled-child panes from raw navigation alone. Replace duplicate matching and `ObserveSourcePaneChildSessions(sourcePane, [target])`-style raw navigation side effects with current `SessionBoundTasks` / supported foreground task truth. Manual controlled panes must not pollute Fixed Recent, All Active, or subagent-slot metadata.
  2. **Collapse SampleHost monitor policy duplication.** Treat `IsSubagentSlot || IsControlledSubagentNavigationPane` as the sample-local monitor-child predicate for focus/fork exclusion, workspace retarget blocking/hiding, Subagent Panels affordances, reset/clear behavior, and toolbar affordance visibility. Keep manual controlled panes distinct from true source-owned subagent slots.
  3. **Clear/revalidate controlled manual pane state.** Reset, retarget, source reset/close/rebind, and target session changes must clear or reclassify `IsControlledSubagentNavigationPane` and related child-reference state. If exact current binding is missing, downgrade the pane to independent interactive behavior instead of stranding it monitor-only.
  4. **Narrow routed-pending semantics.** `IOpenCodeRoutedPendingInteractionSession.RoutedPendingApproval` and `.RoutedPendingQuestion` should represent routed child pending only. Active-session pending already lives on `PendingApproval` / `PendingQuestion`, and the control can preserve active-parent precedence when projecting actionable UI.
  5. **Delete or collapse redundant routed-order/cache state if it only duplicates current safe child-task order.** Prefer deriving routed child candidate order from current `SessionBoundTasks` / transcript/tool-row truth. Keep a cache only if implementation proves it is necessary for deterministic notification or stale-clear behavior.
- Finish fixes before broad validation:
  1. Add `_operatorStateRevision` stale-result protection to `TryApplyOperatorSafetyRoutesImmediatelyAsync`, matching the normal refresh path. Include child auto-reuse side effects in the review so stale safe-binding results cannot auto-approve after state changes.
  2. Add routed child question control/HostBridge parity coverage, not just runtime routed-question coverage.
  3. Reclassify existing/opened-too-early manual child panes when safe `SessionBoundTasks` truth arrives late, and before focusing an existing pane for the target session.
  4. Ensure fork navigation does not focus an existing controlled monitor pane as an interactive target; if a fork target collides with a monitor pane, open/create an independent interactive pane.
  5. Block workspace retarget while a pane is controlled, or clear classification first. Conservative implementation default: block while controlled, matching subagent monitor policy.
- Explicit non-goals for the finish pass:
  - Do not remove the parent-routed runtime/control feature.
  - Do not add a public subagent router or host-managed child reply API.
  - Do not add new visible child-pane waiting chrome; reuse existing activity badge/status surfaces. A UI Affordance Precedent Brief is required only if later implementation adds new visible chrome/text/chips/cards beyond those surfaces.
  - Do not claim live OpenCode CLI parity without selected current-RID custom sidecar proof.

## Human Decisions

None. The remaining choices are implementation defaults or validation gates.

## Gaps, Concerns, And Blockers

- **Implementation prerequisite:** reusable runtime/control parent routing must land before making manual subagent panes monitor-only; otherwise approvals/questions can be hidden.
- **Approval history hazard:** parent-routed child approvals must not be stored or reused under the parent session.
- **Question HostBridge limitation:** current `HostBridge` question path may not express rejection/cancel the same way direct session APIs do; preserve existing semantics and fail closed on cancel/throw unless implementation identifies an existing contract-safe route.
- **Event-mode uncertainty:** per-session external event streams may not deliver child permission/question events to the parent; implementation should rely on route-backed refresh/reconstruction and avoid parity claims without current-RID proof.
- **UI precedent gate:** required before adding a new visible child-pane waiting affordance beyond existing surfaces.
- **Current merge blockers:** runtime immediate operator-safety refresh lacks the normal stale-result revision guard; SampleHost controlled-pane classification is creation-time only; controlled manual panes are not yet consistently treated as monitor panes in focus/fork/reset/retarget paths; routed-pending properties currently risk semantic ambiguity if they mirror active pending state.

## Acceptance Criteria

- Parent control displays/routes safe child approval and question requests while child/subagent panes remain monitor-only.
- Routed child pending projection remains separate from active-session `PendingApproval` / `PendingQuestion`; active parent pending wins in control/UI projection.
- Parent `HostBridge` receives safe child requests when enabled and returns decisions to the parent control only.
- Runtime replies to the original child request after rechecking safe current binding.
- Immediate operator-safety refresh and any child auto-reuse side effects cannot resurrect resolved or unsafe direct/routed pending state after operator state changes.
- Child approval decisions/history/reuse are child-session scoped; parent history is not polluted.
- Fixed Recent, All Active, and manual controlled-subagent panes hide composer and actionable approval/question UI.
- Existing/opened-too-early manual child panes reclassify to monitor-only only after exact current safe binding arrives; missing/ambiguous/stale bindings downgrade to independent interactive behavior.
- Fork/focus/reset/retarget paths do not treat controlled monitor panes as normal interactive targets.
- Obsolete branch-local child inference/helper code is removed or collapsed in favor of current `SessionBoundTasks` truth.
- Orphan/background/ambiguous/standalone sessions are not stranded as controlled monitor-only panes.
- Resume reconstructs only exact safe parent-child-task pending interactions.
- Tests cover approval and question paths, stale/rebind failures, history scope, monitor suppression, HostBridge routing, manual subagent navigation, and recovery downgrade.

## Validation Strategy

- Focused runtime fake-server tests for child permission/question discovery, fail-closed matching, replies, and history scope.
- Focused runtime regression for immediate operator-safety stale revision guarding, including stale child routed results and any child approval auto-reuse side effects.
- Focused control tests for parent UI/HostBridge surfaced child requests, stale/rebound guards, and monitor suppression.
- Focused control regression for routed child question HostBridge/UI parity and passive pending-state clearing.
- Focused Zellij SampleHost tests for manual controlled-subagent monitor panes, late reclassification, existing-pane reclassification before focus, fork focus exclusion, reset/retarget clear-or-block behavior, independent/fork sessions staying interactive, status-only badges, all-active keepalive for questions, and recovery downgrade.
- Reduction/undo validation: after removing redundant SampleHost inference/cache code, delete or rewrite only tests tied to removed behavior; keep all source-truth, parent-routed, fail-closed, history-scope, monitor-suppression, and public API tests.
- Then run normal fast validation: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1`.
- Also run matching risk groups when touched:
  - `Risk=ControlRichSurface` for control/composer/approval/question/status UI changes.
  - `Risk=RuntimePolling` for SSE/refresh/operator-state changes.
  - `Risk=RuntimeSidecar` before live sidecar parity claims.
- Manual GUI/app smoke remains not run unless explicitly authorized for that launch.
- Live/current-RID sidecar proof remains required before live OpenCode CLI parity claims; source/fake-server tests are enough only for source-level merge readiness.

## Implementation Handoff

- Start with a targeted reduction review of current branch code against `origin/dev` truth, but do not remove the runtime/control parent-routed feature.
- Runtime first: add stale revision guarding, narrow routed-pending semantics, and collapse redundant routed ordering/cache only when it duplicates current safe child-task truth.
- Control second: preserve parent-active precedence while consuming child-only routed pending, keep `PendingInteractionStateChanged` passive, and add routed-question HostBridge coverage.
- SampleHost third: replace branch-local/manual inference with reclassification from `SessionBoundTasks`, apply a monitor-child predicate consistently, and clear/revalidate controlled state on lifecycle changes.
- Reduction pass fourth: remove unused helpers/tests/docs tied only to redundant inference; retain tests that prove current source-truth and parent-routed behavior.
- Do not implement a sample-host-only bridge for child approvals/questions.
- Keep child routed state separate from parent active pending state until the façade projects it to UI/HostBridge.
- Preserve conservative public contracts; prefer internal DTOs/helpers unless host-facing semantics must be documented.
- Stop for `ui-precedent` before adding new visible child-pane waiting chrome beyond existing status/badge patterns.

## Manual Blocker And Bypass Ledger

- UI Affordance Precedent Brief: required only if implementation adds a new visible child-pane waiting indicator beyond existing status/badge surfaces; not required for planning.
- Current-RID selected sidecar proof: required before claiming live OpenCode CLI parity; not required for source-level planning.
- Manual GUI validation: not run; required only if implementation/user requests app smoke.
- Provider/tool credentials: not required for source/fake-server tests; live provider permission proof would be blocked without credentials if requested.
- Full solution build: attempted in implementation lane and blocked by missing `bun` while DebugHost/Zellij SampleHost sidecar ensure tried to build the repo-recorded dev sidecar; targeted project/test validation used `OpenCodeAvaloniaEnsureDevSidecar=false` where appropriate.

## Lifecycle Ledger

- 2026-06-10: User clarified scope and decisions for permissions/questions, monitor-only controlled subagents, parent-owned routing, orphan/ambiguous handling, passive status, safe recovery, and HostBridge expectations.
- 2026-06-10: Created task worktree `OpenCodeAvalonia-subagent-parent-routing` on branch `ai/subagent-parent-routing` from `origin/dev` for planning artifact only.
- 2026-06-10: Ran six read-only max-confidence investigate lanes covering core contract, runtime, control UI, SampleHost, validation, and UX precedent.
- 2026-06-10: Synthesized plan; no product implementation performed.
- 2026-06-10: Implementation lane added runtime/control parent-routed child approval/question projection and reply paths, child-scoped approval history writes/reuse, SampleHost monitor-only manual controlled-child navigation, focused runtime and SampleHost tests, and contract/current-state docs updates. Focused tests passed; full solution build was blocked by missing `bun` during sidecar ensure.
- 2026-06-10: Review-blocker repair lane narrowed runtime routed-child matching to active deterministic parent-child session identity instead of parent task request ids, deferred approval-history auto-reuse until a row is active-session or safely routed-child pending, clears routed-child pending state on active-session reset/rebind paths, and added focused runtime/control regressions for realistic child-internal/missing ids, unsafe history rows, reset clearing, parent HostBridge routing, and monitor suppression.
- 2026-06-10: Review-blocker repair validation passed for focused runtime routed-child tests (6/6), existing active-session approval-history reuse (1/1), focused parent-routed controls tests by exact name (2/2 after a combined filtered controls invocation timed out), and existing controls HostBridge/monitor regressions (3/3); `git diff --check` passed.
- 2026-06-10: Narrow post-fix blocker lane corrected routed child approval-history record payloads to store the child/request session id, added a safe child `Always` restart/reload auto-reuse regression with child-session record assertions, tightened monitor controls so routed pending approvals/questions do not raise actionable `ApprovalRequested`, and validated focused runtime approval-history tests (5/5), focused controls routed approval tests (2/2), and `git diff --check`.
- 2026-06-10: Final-review blocker lane re-filtered routed child pending state when transcript/child-session safe-binding facts change, notified approval/question when routed state clears, accepted child permission/question SSE only for current safe foreground child tasks, and validated the focused new runtime regressions (3/3), parent-routed runtime regression set (10/10 after rerunning one transient exact-pass failure), `Risk=RuntimePolling` tests (2/2), and `git diff --check`.
- 2026-06-10: Fast-suite regression triage lane reran the reported failing runtime, controls, and SampleHost tests; fixed active-session approval/question precedence over routed child projections, active-session reply dispatch for routed-capable sessions, pending request event keys when runtime-ready sessions have blank session ids, and SampleHost passive pending approval/question flags for monitor-only All Active subagent panes. Focused reruns passed for the reported runtime test (1/1), controls tests (8/8), SampleHost test (1/1), plus solution build with `OpenCodeAvaloniaEnsureDevSidecar=false` and `git diff --check` after implementation.
- 2026-06-10: Passive pending tracking follow-up added the non-actionable `PendingInteractionStateChanged` control event so SampleHost monitor panes can observe built-in internally bound sessions without child-session action ownership; focused Controls and Zellij SampleHost regressions passed, then the public API guard allowlist was updated and focused API tests passed.
- 2026-06-10: Final non-GUI validation before integration merge passed: solution build with `OpenCodeAvaloniaEnsureDevSidecar=false`, fast suite `Speed!=Slow` (1324 passed), `Risk=ControlRichSurface` (15 passed), `Risk=RuntimePolling` (2 passed), `git diff --check`, changed-file conflict-marker scan, and clean git status. Manual GUI/current-RID live sidecar proof remained not run.
- 2026-06-11: Merged latest `origin/dev` into `ai/subagent-parent-routing`; conflicts in `docs/architecture/current-state.md`, `docs/reference/control-contract.md`, and `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.cs` were resolved additively to preserve origin/dev's state-metadata-first active-task/session-menu work plus this branch's parent-routed approval/question seam. The `upstream/opencode` submodule checkout was aligned to the merged gitlink `1db1083e6f2e7a48bdd62697539ea5f1ce72a38f`; post-merge solution build with `OpenCodeAvaloniaEnsureDevSidecar=false` passed.
- 2026-06-11: Post-merge validation passed after committing the merge so HEAD recorded the merged `upstream/opencode` gitlink: solution build with `OpenCodeAvaloniaEnsureDevSidecar=false`, fast suite `Speed!=Slow` on rerun after one transient exact-pass runtime failure, `Risk=ControlRichSurface` (16 passed), and `Risk=RuntimePolling` (2 passed). Manual GUI/current-RID live sidecar proof remained not run.
- 2026-06-11: User requested a max-confidence finish plan, explicitly including a redundancy/undo review because latest `origin/dev` now has proper subagent truth. Five read-only investigate lanes reviewed branch redundancy, runtime, control/API, SampleHost lifecycle, and validation sequencing. Synthesis: keep the parent-routed runtime/control seam, reduce branch-local SampleHost inference in favor of `SessionBoundTasks`, narrow routed-pending semantics, add the runtime stale-refresh guard, fix controlled-pane lifecycle, and validate before merge. No implementation was performed in this lane.
- 2026-06-11: Finish implementation lane narrowed routed-pending properties to child-only requests while preserving control-level active-parent precedence, added operator-state revision guarding to the immediate operator-safety refresh and approval auto-reuse path, removed unused SampleHost all-active child-session/task-row inference helpers, stopped raw session-navigation child registration, added monitor-child predicate handling for controlled manual panes, late reclassification from `SessionBoundTasks`, reset/source-clear downgrade, workspace-retarget blocking, and fork collision interactive-pane behavior. Focused runtime/control/SampleHost tests passed; `Risk=RuntimePolling`, `Risk=ControlRichSurface`, fast suite `Speed!=Slow` with `OpenCodeAvaloniaEnsureDevSidecar=false`, `git diff --check`, and conflict-marker scan passed. A solution-level parallel `Risk=ControlRichSurface` attempt first failed with a transient DebugHost PDB file lock and then exposed Avalonia headless cleanup failures; the targeted Controls project risk rerun passed. GUI smoke and live current-RID sidecar proof were not run.
- 2026-06-11: Targeted review-blocker repair lane fixed cross-kind active-parent precedence so any active parent approval/question suppresses routed child projection, made `PendingInteractionStateChanged` publish the final control-visible routed-child-aware boolean state, and constrained SampleHost controlled-pane reclassification to panes that opted into controlled child navigation so fork-created independent siblings remain interactive through later task reconciliation. Focused controls pending/routed tests passed (6/6), focused SampleHost controlled-navigation/fork tests passed (4/4) after a first parallel SampleHost build attempt failed with a transient Controls PDB file lock, and `git diff --check` passed.
- 2026-06-11: Narrow control synchronization repair recomputed both pending approval and pending question VM state whenever either operator-safety kind changes, mapped approval/question session changes to both pending scopes, and guarded question submission against stale VM responses whose current resolved request is absent or different. Added transition regressions for routed child question -> parent approval and routed child approval -> parent question; focused new/related Controls tests passed (8/8), and `git diff --check` passed before and after this ledger update.
- 2026-06-11: Final handoff validation passed for `dotnet build OpenCodeAvalonia.sln -p:OpenCodeAvaloniaEnsureDevSidecar=false` (0 warnings, 0 errors), `Risk=ControlRichSurface` (16/16), `Risk=RuntimePolling` (2/2), `git diff --check`, changed-text conflict-marker scan, and the full fast suite rerun `Speed!=Slow` (1372/1372). The first fast suite attempt had one failure in `OpenCodeRuntimeSessionSharedSidecarTests.GlobalEventFanoutUsesAuthoritativeSessionIdFallbackForSameSessionDirectoryMismatch`; the exact rerun passed 1/1 before the full fast-suite rerun passed. GUI/manual smoke and live current-RID selected sidecar/provider proof were not run.
