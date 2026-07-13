# Workspace Approval Unread Dot Max-Confidence Plan

## Status

- Phase: implementation, root merge, conflict resolution, and required automated validation complete
- Last updated: 2026-07-13
- Current confidence: high; focused, exact prior-failure, risk-targeted, and canonical fast validation passed against the committed merge
- Next action: none for current scope after this final ledger commit; do not push

## Goal

Make the existing small blue workspace-tab unread dot appear when a pane has a newly unread approval that the operator can act on, including the current safe child-agent approval routes, while preserving the existing meaning that the dot is unread operator input rather than a generic busy/status light.

The correction should cover:

- direct approvals in normal interactive panes;
- safely parent-routed child approvals/questions shown by an interactive parent control; and
- direct approvals shown by an opted-in controlled child/subagent monitor pane through `AllowMonitorChildSessionApprovalActions`.

## Scope

- `src/OpenCodeAvalonia.Controls`
  - Align unread pending-interaction identity with the pending interaction actually visible/actionable in the control.
  - Preserve exact request identity, acknowledgement dwell, resolution clearing, and monitor fail-closed rules.
- `samples/OpenCodeAvalonia.ZellijSampleHost`
  - Verify the existing pane unread event and workspace aggregation path against real controlled-child approval flows.
  - Change sample code only if a focused reproducer proves a separate host synchronization/render gap.
- `tests/OpenCodeAvalonia.Controls.Tests`
  - Add routed-child and monitor-child unread regressions.
- `tests/OpenCodeAvalonia.ZellijSampleHost.Tests`
  - Add a real controlled-child approval-to-workspace-dot regression rather than relying only on a direct interactive fake session.
- `docs/reference/control-contract.md` and `docs/architecture/current-state.md`
  - Correct current behavior wording if implementation changes which control-visible pending requests set unread.

## Out Of Scope

- New dot chrome, color, icon, count badge, text pill, row, tab slot, or layout redesign.
- Treating `WaitingForApproval` state alone as unread when no modeled request is visible.
- Turning the dot into a generic running, waiting, error, or session-status indicator.
- Making generic monitor controls interactive.
- Showing or answering questions in monitor-child panes; the current exception is approval-only.
- Persisting unread state across shell recovery/restart.
- Runtime/sidecar event, routing, approval-policy, or protocol changes unless implementation evidence disproves the current control-projection diagnosis.
- Sample orchestration or shared sample lifecycle infrastructure.
- Agent-launched GUI/app smoke without a later explicit authorization for that exact launch.

## Authority Inputs

- User report in this conversation: the blue dot is absent from the SampleHost workspace tab while an agent is waiting for approval.
- `AGENTS.md` product/sample boundary, worktree, validation, and manual-UI rules.
- `docs/architecture/current-state.md` current unread aggregation and child approval truth.
- `docs/reference/control-contract.md` current `HasUnreadOperatorInput`, routed pending interaction, monitor-child approval, and event semantics.
- `plans/2026-06-11-unread-turn-attention-dot-plan.md` for the accepted unread-dot semantics and prior UI precedent.
- `plans/2026-06-10-subagent-parent-routing-max-confidence-plan.md` for parent-owned child approval/question routing.
- `plans/2026-06-12-child-operator-global-fanout-plan.md` for the later monitor-child direct approval exception.
- Current source and tests listed in the evidence section below.

## Verified Current Evidence

1. `MainWindow.BuildWorkspaceHeaderItem(...)` already creates the existing six-pixel blue `zellijUnreadDot` whenever `WorkspaceHasUnreadOperatorInput(tab)` is true.
2. `WorkspaceHasUnreadOperatorInput(...)` aggregates `ZellijSamplePane.HasUnreadOperatorInput`, and `WirePaneControl(...)` updates that pane field from `OpenCodeControl.UnreadOperatorInputStateChanged` before requesting a shell render.
3. The existing SampleHost regression `WorkspaceHeaderUnreadDotUpdatesFromOpenCodeControlPendingApprovalUnreadEvent` covers only a direct approval on a normal interactive fake session. It does not cover parent-routed child pending state or a controlled child monitor pane.
4. `OpenCodeControlSubmissionRules.ResolvePendingApproval/ResolvePendingQuestion` applies active-parent precedence and can expose safe `IOpenCodeRoutedPendingInteractionSession` child requests to an interactive parent control.
5. `OpenCodeControlViewModel.ResolveVisiblePendingApproval(...)` additionally allows a monitor control with `AllowMonitorChildSessionApprovalActions=true` to show its direct `session.PendingApproval` while keeping generic monitor controls closed.
6. `OpenCodeControl.ObserveUnreadOperatorInputFromSession(...)` and `CanAcknowledgeUnreadOperatorInput(...)` currently inspect only raw `session.PendingApproval` / `session.PendingQuestion`, and `AllowsUnreadOperatorInput(...)` rejects all monitor-mode pending requests. The unread projection therefore does not match either of the later child-agent approval surfaces.
7. Commit history confirms the integration order: pending operator-input unread landed in `6233bfe`, then monitor-child direct approval support landed later in `e0c7d11`; no routed/monitor-child unread regression exists today.
8. The existing dot style and direct-interactive approval test show that the visible tab affordance itself exists. The initial plan therefore defaults to a state-projection/test correction, not a visual redesign.

## Max-Confidence Review Lanes

Four read-only investigate/xhigh lanes reviewed the complete initial plan on 2026-07-10:

| Lane | Task/session id | Lens | Material result |
| --- | --- | --- | --- |
| 1 | `session-id-0313` | Control state model, contracts, lifecycle | Verified the direct/routed/monitor mismatch; required mode-aware actionable projection to remain separate from passive pending status and recommended exact structured identities plus precedence-safe lifecycle memory. |
| 2 | `session-id-0312` | Zellij SampleHost routes, wiring, hidden panes, render lifecycle | Verified steady-state production wiring/rendering should work after a Controls fix; identified late monitor-child reclassification ordering as a regression target and recommended a realistic hidden-workspace All Active child test. |
| 3 | `session-id-0311` | Failure modes, sequencing, test/validation quality | Found that direct approval and question can coexist, so a singular pending key is unsafe; required per-identity set/clear semantics, precedence transitions, lifecycle-race coverage, and accurate focused filters. |
| 4 | `session-id-0310` | UX, accessibility, and UI affordance precedent | Accepted reuse of the existing dot after strengthening citations, owner accessibility checks, duplicate-surface semantics, narrow/top/left coverage, and the no-new-chrome wording. |

Consensus: no human decision or external implementation blocker remains. The correction belongs in Controls, SampleHost should stay an event-driven consumer, passive pending status must not be collapsed into actionable unread, and duplicate parent/child surfaces retain per-control acknowledgement with resolution-driven convergence.

## Current Plan

1. **Lock down the failing behavior with focused regressions before changing product code.**
   - Controls: an interactive parent with a safe routed child approval sets `HasUnreadOperatorInput`, raises `UnreadOperatorInputStateChanged`, and shows the existing header dot.
   - Controls: the same routed behavior covers a question because interactive parent controls already own routed child questions.
   - Controls: an opted-in monitor-child control with a direct approval sets unread, while a generic monitor, a monitor with only routed pending state, and a monitor-child question remain suppressed.
   - Controls: direct approval and direct question can coexist; acknowledging/resolving one exact identity leaves unread set when the other remains unread.
   - Controls: exact request resolution and matching-surface focus dwell clear only that identity; the same exact identity stays read and a different kind, session id, or request id retriggers.
   - Controls: cover direct-over-routed cross-kind precedence, routed-to-direct-to-routed transitions, new-vs-acknowledged routed requests, mode/opt-in transitions, dwell replacement, detach/reset, and no stale timer/event resurrection.
   - SampleHost: derive a real hidden-workspace reproducer from `AllActiveSubagentPanelsBuiltInMonitorPendingApprovalCancelsGraceAndShowsDirectApprovalActions`: start a built-in-bound controlled child, switch away from its workspace, raise a full direct pending approval, assert control/pane/workspace unread, then resolve through the child approval action and assert clearing.

2. **Use one mode-aware actionable pending snapshot for UI and unread semantics.**
   - Interactive controls: expose direct active-session approval/question identities first; when neither direct kind is present, expose safe routed child approval/question identities under existing active-parent precedence.
   - Opted-in monitor-child controls: allow only the direct active child-session approval already exposed by `AllowMonitorChildSessionApprovalActions`.
   - Generic monitor controls: continue to suppress unread pending interactions.
   - Support zero, one, or both approval/question identities because current runtime and UI can expose both kinds simultaneously.
   - Do not infer unread from `OpenCodeSessionState.WaitingForApproval`, status text, activity badges, or shell state.
   - Consolidate the existing duplicated actionable-visibility decision in the narrowest control-owned helper so view-model rendering, unread observation, matching-surface acknowledgement, and stale action checks cannot drift again.
   - Keep `PendingInteractionStateChanged` separate and unchanged: it is intentionally a broader passive boolean status signal used by SampleHost monitor-pane activity/keepalive logic, not an actionable/unread projection.

3. **Preserve exact unread lifecycle semantics.**
   - Represent approval/question identity structurally as exact ordinal `{ Kind, SessionId, RequestId }`; do not use delimiter-concatenated strings as the identity model.
   - Keep candidate/visibility state separate from observed/read state so temporary active-parent precedence does not look like resolution.
   - A qualifying identity becomes unread on first actionable exposure, including an existing direct approval newly exposed by enabling the monitor-child opt-in.
   - Acknowledged identities do not resurrect on stable refresh or after temporary direct-over-routed preemption; routed identities never previously exposed become unread when revealed.
   - Generic monitor/mode suppression continues clearing the current control unread output and does not resurrect an already observed same identity when re-enabled; a genuinely new identity still triggers.
   - Preserve immediate removal when an exact request resolves, but keep aggregate unread true when another qualifying identity remains unread or appears simultaneously.
   - Preserve about-three-second acknowledgement only while keyboard focus remains inside the matching visible approval/question surface; clear only that identity.
   - Keep duplicate parent/child copies control-local: focus dwell in one control does not acknowledge the other, while request resolution converges both after their session projections refresh.
   - Preserve completed-turn behavior unchanged.

4. **Keep the SampleHost aggregation data-driven and minimal.**
   - Continue consuming `HasUnreadOperatorInput`/`UnreadOperatorInputStateChanged`; do not inspect the control visual tree or reinterpret `HasPendingApprovalRequest` as unread.
   - Keep one dot per workspace regardless of how many panes observe the same request.
   - Do not persist pane/workspace unread state.
   - Do not add speculative property-to-pane initialization or render scheduling; production pane wiring precedes startup and the render generation path already rebuilds all workspace headers.
   - Verify late interactive-to-controlled-monitor reclassification with an already pending approval. If the current `InteractionMode`/opt-in assignment order drops unread, make configuration order or transition handling safe without introducing shell-owned unread inference.

5. **Update durable behavior docs after implementation.**
   - Clarify that interactive control unread includes its safe control-visible routed child approval/question.
   - Clarify that the narrow monitor-child exception can mark a direct approval unread without making generic monitor controls interactive.
   - Preserve the statement that state-only `WaitingForApproval` does not set unread.

6. **Validate from the narrowest reproducer outward.**
   - Run exact focused Controls unread/routed/monitor-child tests.
   - Run exact focused Zellij workspace-dot and controlled-child approval tests.
   - Run `Risk=ControlRichSurface` because control pending-surface behavior changes.
   - Run `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1`.
   - Run diff/whitespace and changed-file conflict-marker checks.
   - Do not launch DebugHost/Zellij SampleHost from the agent without explicit authorization; report manual visual validation honestly.

## Defaults And Decisions Made

- Preserve the existing blue-dot visual and unread semantics; this is not a request for a new status badge.
- Treat the visible/actionable control projection as authoritative instead of raw session state.
- Cover both missing integration paths because current source proves both can show an agent approval without setting unread: interactive parent-routed requests and opted-in direct monitor-child approvals.
- Keep generic monitor panes fail-closed and keep the monitor exception approval-only.
- Keep passive `PendingInteractionStateChanged` semantics unchanged and separate from actionable unread.
- Track simultaneous qualifying requests independently rather than forcing approval/question into one priority key.
- Keep duplicate parent/child acknowledgement local to each control; one workspace dot remains visible while any pane copy is unread, and request resolution clears all observers as updates arrive.
- Prefer a reusable Controls-layer correction; do not patch the SampleHost by equating pending status with unread.
- Keep runtime/sidecar code out of scope unless a failing focused control reproducer disproves the verified projection mismatch.
- Human decisions: none.

## Synthesized Review Findings

- The reported symptom is not a styling or render-slot defect. Existing six-pixel dot creation, workspace aggregation, unread event wiring, and hidden-pane model storage are present and already covered for direct interactive approvals.
- Two real integration omissions exist: interactive unread ignores safe routed child approval/question state, and monitor unread ignores the later direct monitor-child approval surface.
- Replacing raw `session.PendingApproval` with one singular resolved request would be insufficient. Approval/question can coexist, and active-parent precedence can temporarily hide routed state; implementation needs exact per-identity lifecycle memory.
- Actionable UI/unread and passive pending status have different contracts. Collapsing them would risk closing All Active monitor panes or turning unread into persistent pending status.
- SampleHost should need only a realistic regression and, conditionally, order-safe late reclassification. No status-text, activity-badge, visual-tree, persistence, or orchestration workaround is justified.
- No new public API, runtime route, sidecar behavior, icon, color, row, or tab slot is needed.

## UI Affordance Precedent Brief

### External Precedent

- The accepted prior brief in `plans/2026-06-11-unread-turn-attention-dot-plan.md` uses [Material UI Badge](https://mui.com/material-ui/react-badge/) `variant="dot"` precedent for a binary unread/new state and requires accessible meaning on the owning control.
- [Fluent 2 Badge guidance](https://fluent2.microsoft.design/components/web/react/core/badge/usage) likewise places a normally non-focusable badge near its owner while the owner communicates meaning.
- [VS Code tab theme colors](https://code.visualstudio.com/api/references/theme-color#editor-groups-tabs) show compact tab-adjacent state decoration in dense developer chrome, but modified/dirty semantics are not borrowed here.
- This follow-up changes no visual metaphor. It restores existing dot visibility for additional qualifying approval paths.

### Design-System Icon Candidates

- Selected: none. The local affordance is an existing geometric `Border` dot, not an icon, and no iconography change is needed.
- Rejected: Material Symbols `notifications`, `error`, and `priority_high`; each introduces a new metaphor or error/alert meaning that conflicts with the current binary unread contract.

### Local Constraints

- The reusable control header already owns `HeaderStatusDot`, sized by `OpenCodeControlStatusDotSize=6` and using the existing accent brush.
- The SampleHost workspace tab already owns a six-pixel `zellijUnreadDot` using `#7AA2F7` inside the current icon/title row.
- The workspace strip must keep its current row count, tab slots, styling, selected/inactive geometry, narrow-title trimming, and top/left placement. The existing conditional inline dot already has a six-pixel-plus-spacing footprint; this plan adds no new geometry beyond that established unread state.
- Host-owned workspace tabs remain sample-local; unread request semantics remain owned by the reusable control contract.

### Recommended Pattern

- Reuse the existing hidden-by-default dot and existing workspace aggregation path unchanged.
- Correct only the state projection that decides whether the existing dot is visible.
- Keep the dot non-focusable and non-hit-testable.

### Rejected Alternatives

- Reintroducing `Approval`/`Question` state pills: conflicts with the prior workspace-tab badge-removal decision and adds density.
- Making the dot visible from `WaitingForApproval` state alone: can produce false attention without a modeled actionable request.
- Aggregating `HasPendingApprovalRequest` directly in SampleHost: changes unread into persistent pending status and bypasses acknowledgement semantics.
- New count badges, icons, colors, rows, or tab slots: unnecessary and outside the user request.

### Accessibility And Validation

- Preserve a stable workspace select-button automation name; add `Contains unread operator input pane` only to its dynamic help text/tooltip while unread and remove that wording on clear.
- Preserve the dot automation name/help text and the non-pointer route: select the workspace, select a stacked pane when applicable, focus a named action in the matching approval/question surface, and use its existing keyboard actions. Workspace selection alone does not acknowledge unread.
- Verify top and left workspace headers, active/inactive workspaces, icon/no-icon tabs, hidden/stacked controlled panes, narrow titles, exact six-pixel size/current accent color, one dot per workspace, no state pill, and focus-dwell clearing.
- Automated headless assertions should prove existence, visibility, tooltip/help text, and clearing. Manual desktop visual validation remains not run unless explicitly authorized.

## Acceptance Criteria

- A direct pending approval in an interactive pane still produces the control unread event and workspace dot.
- A safe routed child approval or question visible in an interactive parent control produces unread and the workspace dot.
- A direct pending approval visible in an opted-in controlled child/subagent monitor pane produces unread and the workspace dot.
- A generic monitor pane, a routed pending request suppressed in monitor mode, a monitor-child question, or `WaitingForApproval` state without a modeled visible request does not produce unread.
- Resolving an exact visible request removes that identity immediately; focusing its matching visible surface for about three seconds also acknowledges only that identity. Aggregate unread stays true while another qualifying identity remains unread.
- A read request does not resurrect on refresh or after temporary active-parent preemption with the same exact identity; a different kind, session id, or request id retriggers unread.
- Late controlled-child reclassification preserves unread for a pending actionable approval, while an already acknowledged same identity does not resurrect.
- Parent and child controls may independently hold the same request unread; dwelling in one leaves the workspace dot when the other pane remains unread, and resolving the request clears both after projection updates.
- Completed-turn unread behavior remains unchanged.
- Hidden/stacked/unmounted pane state still contributes through the pane model, and unread remains non-persisted.
- No new visual chrome, state pill, icon, color, row, tab slot, focus stop, or geometry beyond the existing inline unread-dot footprint is introduced.
- Public behavior docs and tests describe the same direct/routed/monitor-child boundary.

## Validation Strategy

Implementation validation should include:

1. Run the exact new Controls regressions by full method name, then run `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~UnreadOperatorInput" -m:1`. Name every new focused regression with `UnreadOperatorInput`; the existing `~RoutedPending` substring does not currently select a Controls test.
2. Run the exact new SampleHost regression by full method name, then run `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj --filter "FullyQualifiedName~WorkspaceHeaderUnreadDot|FullyQualifiedName~AllActiveSubagentPanelsBuiltInMonitorPendingApproval" -m:1`. Name the new integration test with `WorkspaceHeaderUnreadDot`.
3. `dotnet test OpenCodeAvalonia.sln --filter "Risk=ControlRichSurface" -m:1`
4. `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1`
5. `git diff --check` plus a changed-file conflict-marker scan.
6. Manual/operator desktop visual confirmation: not agent-run by default; report `not run` unless explicitly authorized and completed.

No `Risk=RuntimePolling` or `Risk=RuntimeSidecar` run is planned for a Controls-only projection correction. Add the matching runtime risk validation only if implementation changes runtime event/refresh/routing code or makes live sidecar claims.

## Human Decisions

None. Four review lanes agreed on the conservative default: existing actionable direct/routed/monitor-child approval boundaries, per-control acknowledgement, one workspace aggregate dot, no generic-monitor broadening, and no visual redesign.

## Gaps, Concerns, And Blockers

- Historical planning uncertainty about the user's exact live path was resolved by focused direct/routed/controlled-child implementation regressions; it is not a current implementation blocker.
- Parent/child duplicate-surface behavior is resolved by default: acknowledgement is per control, the workspace remains unread while either pane copy is unread, and request resolution is the convergence event. No global read-state API is planned.
- Manual desktop visual validation is not authorized and remains unclaimed. Automated headless proof can verify the existing dot is present but cannot replace subjective/operator visual confirmation.
- No implementation blocker is currently known.

## Implementation Handoff

- Implementation used the already assigned exclusive worktree and retained the existing task branch without rebasing, creating another worktree, or touching the protected root.
- Runtime routing, passive pending status, generic monitor interaction, and SampleHost unread aggregation were not broadened.
- The initial implementation was committed locally as `6a034d61043849ecb91ee302db1c53424034a47e`. On 2026-07-13 the build agent merged the exact clean protected-root `dev`/`origin/dev` tip `1702db0bb14471892a6a9097f093745c733e46d2` with `--no-ff --no-commit`; post-merge validation and the local merge commit remain, and the branch must not be pushed.

## Implementation Evidence

- The control now resolves one internal mode-aware actionable pending snapshot for view-model projection, unread observation, focus acknowledgement, and approval/question stale-action checks.
- Pending identities are exact ordinal typed values `{ Kind, SessionId, RequestId }`. Observed, currently unread, and currently visible unread state are separate so simultaneous approval/question requests, direct-over-routed precedence, mode suppression, and re-exposure retain the planned semantics.
- Completed-turn detection and composer dwell remain on their existing path. A completion first observed from a `Transcript` change while actionable pending state remains is retained as latent unread and appears after that pending identity resolves. A completion already observed before pending appears is suppressed and cannot resurrect after pending acknowledgement/resolution; initial/restored and acknowledged completion baselines remain suppressed.
- Zellij SampleHost production aggregation remains unchanged. A built-in-session-factory regression proves a controlled child approval raised while its owner workspace is unmounted sets control/pane/workspace unread, creates exactly one owner-workspace dot/help state, and clears through the child approval UI.
- Existing dot chrome is unchanged. The aggregate regression now verifies the same six-pixel `#7AA2F7` non-focusable/non-hit-testable dot, owner help/tooltip, narrow width, and top/left workspace-header placements.
- The original task candidate used a private Debug-only package plus one `AttachDeveloperTools()` route and isolated TestReference projects. Root `dev` later established the current repository authority in `docs/decisions/2026-07-10-avalonia-devtools-debug-support.md`: each executable sample uses exactly one DEBUG-only `.WithDeveloperTools()` builder route, with no `AttachDeveloperTools()` call. Merge conflict resolution retained that newer authority and removed the superseded task-only decision, TestReference projects, common props, restore-path changes, and test-reference routing. No unread behavior depends on the removed diagnostics plumbing.

## Independent Review Repair Evidence

- Late controlled-child reclassification now enables the narrow direct-approval opt-in before entering monitor mode. Empty placeholder slots clear the opt-in, and controlled navigation panes clear it when downgraded to interactive. A realistic regression proves unread/workspace-dot continuity, then proves an acknowledged same identity does not resurrect after terminal downgrade and a later safe reclassification.
- Question dismiss now receives the rendered `OpenCodeQuestionRequestViewItem` through `CommandParameter` and compares exact `{SessionId, RequestId}` with the current actionable snapshot before rejecting. A stale rendered Q1 dismiss cannot reject replacement Q2 and instead queues resynchronization.
- Completed turns that arrive via `Transcript` while approval or question remains pending are retained independently and become the unread identity after pending resolution; both approval and question cases are covered.
- Completion-first ordering no longer inherits that latent behavior: when an already-observed unread completion is superseded by a newly actionable pending identity, pending acknowledgement/resolution cannot resurrect the completion.
- `docs/architecture/current-state.md` now distinguishes fail-closed generic monitor behavior from the opted-in controlled-child direct-approval unread exception.
- The prior no-DevTools decision is superseded by root's `docs/decisions/2026-07-10-avalonia-devtools-debug-support.md`; the merged tree follows that decision rather than the task's superseded alternative.
- Host tests again reference the root-authoritative executable sample projects directly with sidecar provisioning disabled. The task-only TestReference project identities and configuration-specific restore-path extensions are absent from the merged candidate.

## Pre-Merge Independent Review And Validation Evidence

- The final lifecycle review accepted routed-parent pending behavior, opted-in monitor-child direct approval, exact typed identities, simultaneous approval/question handling, stale-question dismiss, late reclassification, pending-first latent completion, completion-first non-resurrection, timer/reset/detach behavior, and completed-turn behavior.
- The pre-merge Avalonia/build reviews accepted the task candidate's then-current diagnostics/TestReference design, accessibility precedent, and durable wording. Root's later diagnostics decision superseded that build-plumbing portion during merge; the unread lifecycle and accessibility findings remain applicable.
- Independent final validation lane `session-id-0304` passed configuration evaluation; 13 listed builds with 0 warnings/errors; Controls unread 21/21; stale-question dismiss/related 3/3; SampleHost workspace-dot/monitor-child 5/5; `Risk=ControlRichSurface` 37/37; and `Speed!=Slow` 1,524/1,524 (Core 16, Runtime 613, Controls 479, DebugHost 84, ZellijSampleHost 319, LSP Broker 13).
- The same lane passed the pre-merge candidate's DevTools/TestReference and source-integrity classifications. Those diagnostics/TestReference results are historical after root-authoritative conflict resolution and do not substitute for post-merge validation.
- Manual desktop visual validation was not run. Runtime sidecar slow tests were not run by scope. No bypass was used, and no blocker remains for the automated implementation handoff.

## Merge Reconciliation

- Merge source: exact clean protected-root `dev` and `origin/dev` tip `1702db0bb14471892a6a9097f093745c733e46d2`.
- Merge destination before integration: clean `ai/approval-workspace-dot-plan` tip `6a034d61043849ecb91ee302db1c53424034a47e`.
- Text conflicts were limited to current-state/decision routing and the two sample project files. Root's newer DevTools decision and project structure won; task unread behavior, tests, control contract, current-state semantics, and SampleHost reclassification fix were retained.
- Root's published `upstream/opencode` gitlink `7a57a52fdb6d6f85cd56032daf03fadecfed1bdb` is the merged parent gitlink.
- Pre-commit focused validation passed: Controls unread 21/21, stale-question/related 3/3, and SampleHost workspace-dot/monitor-child 5/5.
- Two pre-commit `Risk=ControlRichSurface` helper attempts failed before tests because SidecarEnsure compares the checked-out submodule with committed `HEAD:upstream/opencode`; during an uncommitted merge `HEAD` still records the old task gitlink while the merge index and checkout correctly hold `7a57a52fdb6d6f85cd56032daf03fadecfed1bdb`.
- The pre-commit fast suite reached all projects but failed 12 Runtime identity/provenance tests for that same committed-HEAD mismatch; 2,024 tests passed and four Windows-only tests skipped. A committed merge is required before honest sidecar/risk and full-fast reruns.
- The exact 12 previously failing Runtime provenance cases passed after the merge commit established the new gitlink in `HEAD`.
- Helper-driven `Risk=ControlRichSurface` passed 38/38 after provisioning/verifying the merged current-RID custom sidecar from gitlink `7a57a52fdb6d6f85cd56032daf03fadecfed1bdb`.
- The canonical fast suite passed 2,036 tests with four Windows-only skips and zero failures: Core 18, Runtime 1,095, Controls 502, DebugHost 84, Zellij SampleHost 324, and LSP Broker 13.

## Implementation Validation Ledger

| Check | Status | Notes |
| --- | --- | --- |
| Post-merge focused unread/question/SampleHost subsets | passed | Controls unread 21/21; stale rendered question and related submit/dismiss 3/3; SampleHost workspace-dot/monitor-child 5/5. |
| Pre-commit `Risk=ControlRichSurface` helper attempts | failed before tests | Both attempts reached SidecarEnsure and failed because committed `HEAD` still exposed the pre-merge gitlink while the merge index/checkout already held root's `7a57a52f...` gitlink. This is an uncommitted-merge provenance limitation, not a product assertion; rerun after the merge commit. |
| Pre-commit canonical fast suite | failed on the same merge-provenance limitation | Runtime had 12 identity/provenance failures, 1,083 passes, and four Windows-only skips; Core 18/18, Controls 502/502, DebugHost 84/84, Zellij SampleHost 324/324, and LSP Broker 13/13 passed. Rerun the full command after the merge commit. |
| Exact pre-commit provenance failures after merge commit | passed | 12/12 across the gitlink identity case and all previously failing managed-WSL package provenance cases. |
| Post-commit `Risk=ControlRichSurface` through sidecar-aware helper | passed | 38/38; the helper built and verified the current portable `linux-x64` custom sidecar from merged gitlink `7a57a52f...` before running the risk group. |
| Post-commit canonical fast suite | passed | 2,036 passed, four Windows-only skips, zero failures: Core 18, Runtime 1,095 plus four skips, Controls 502, DebugHost 84, Zellij SampleHost 324, and LSP Broker 13. |
| Repair edit-loop initial runs | failed, then corrected | A mistakenly parallel Controls/SampleHost invocation hit a shared Controls PDB lock; the first late-reclassification fixtures also used a mismatched child session id and then a transient-removal path that intentionally does not downgrade. Validation was rerun serially with exact child identity and explicit terminal/restarted task facts. |
| New Controls regressions before product change | passed | The initial six-test focused run failed five routed/monitor/multi-identity cases and passed only stale detach/reset, proving the planned gaps before product edits. |
| Controls unread subset after correction | passed | Final `FullyQualifiedName~UnreadOperatorInput` rerun: 18/18, including duplicate parent/child per-control acknowledgement. |
| Exact stale-question replacement regression | passed | 1/1 after the repair. |
| Existing question submit/dismiss regressions | passed | 2/2 relevant composer/approval-manager tests. |
| Controls unread subset after independent repair | passed | 20/20, including approval/question pending-completion coexistence. |
| SampleHost unread/late-reclassification subset | passed | 6/6, including hidden child approval, late reclassification, All Active monitor-child approval, and empty-placeholder opt-in suppression. |
| Sample app diagnostics builds after repair | passed | Both samples built in Debug and Release with sidecar provisioning disabled; Release `.deps.json` files omit `AvaloniaUI.DiagnosticsSupport`, while Debug includes 2.2.3. No GUI/app launch occurred. |
| Exact completion-first no-resurrection regression | passed | 1/1; an already-observed completion stays suppressed after pending focus acknowledgement and resolution. |
| Pending-first latent-completion regressions after ordering repair | passed | 2/2 approval/question theory cases; completions first observed while pending still surface after resolution. |
| Controls unread subset after ordering repair | passed | 21/21 under `FullyQualifiedName~UnreadOperatorInput`. |
| Historical `PrivateAssets`-only test dependency inspection | failed, then corrected by later designs | NuGet assets/props were private, but the Debug sample assembly's attachment dependency still appeared as an orphan runtime entry in both test `.deps.json` files. This disproved `PrivateAssets`-only isolation and led first to the superseded same-project/same-directory variants, then to the final relocated project identities. |
| Historical Debug host-test project builds after first transitivity correction | passed | DebugHost.Tests and ZellijSampleHost.Tests both built in Debug with sidecar staging disabled, 0 warnings/errors; final relocated proof appears below. |
| Historical diagnostics dependency/output inspection | passed | The then-current direct sample Debug `.deps.json` files included 2.2.3 while Release/test files omitted it; final relocated proof appears below. |
| Superseded same-directory test-reference edit loop | failed, then corrected, then replaced | The initial same-directory design needed explicit sibling `obj/**`/`bin/**` exclusions after duplicate assembly attributes, but it was replaced because a second sample-directory csproj broke directory-form project selection and duplicated metadata. |
| Relocated linked-source test-reference initial build | failed, then corrected | Explicit AXAML files were first classified as `AvaloniaResource`, so generated `InitializeComponent` was absent and DebugHost failed with CS0103. Reclassifying linked files as `AvaloniaXaml` fixed compilation; both relocated projects then built with 0 warnings/errors without cleaning. |
| Relocated test-reference direct builds | passed | DebugHost and Zellij test-reference projects built directly in Debug to natural `tests/...TestReference/bin/Debug/net10.0` roots with 0 warnings/errors. |
| Superseded same-directory adversarial project order | passed | The earlier same-directory design passed its serial order, but was replaced for canonical directory selection and metadata-drift reasons. |
| Superseded same-directory solution incremental stability | passed | Historical solution passes were 12.52s and 2.38s; they do not substitute for the relocated evidence below. |
| Superseded same-directory diagnostics classification | passed | The earlier artifact classification passed, but final relocated classification is recorded below. |
| Unread operator-input subset after project routing change | passed | 21/21 under `FullyQualifiedName~UnreadOperatorInput`. |
| Early configuration property evaluation | passed | Both direct projects map no-configuration and explicit Debug to `obj/Debug/`, explicit Release to `obj/Release/`; relocated test-reference projects use their own natural `tests/.../obj/` and configuration-specific output/intermediate paths while preserving original assembly/root namespaces. |
| Canonical directory-form sample builds | passed | Both sample directory paths built without `-c` and with sidecar staging disabled, then rebuilt with `--no-restore`; all four builds passed with 0 warnings/errors, proving one-csproj directory selection and reusable `obj/Debug/` restore state. |
| Relocated adversarial build order | passed | Direct Debug, host tests, direct Release, full Debug solution, host tests, and second full Debug solution all passed serially without cleaning; solution passes were 12.28s and 2.77s. |
| Focused SampleHost routing regressions | passed | Workspace-dot/monitor-child filter passed 5/5 after test-reference relocation. |
| Relocated final artifact classification | passed | Direct Debug retains 2.2.3, runtime enable flag, diagnostics DLL, and one attachment reference per assembly; Release/TestReference/test assets and outputs omit all four. Test-output sample DLL/deps/runtimeconfig byte-match relocated TestReference artifacts. |
| Final independent validation lane `session-id-0304` | passed | Configuration evaluation; 13 builds with 0 warnings/errors, including canonical directory, `--no-restore`, direct Debug/Release, TestReference, host tests, and solution; Controls unread 21/21; stale-question dismiss/related 3/3; SampleHost workspace-dot/monitor-child 5/5; `Risk=ControlRichSurface` 37/37; `Speed!=Slow` 1,524/1,524; final DevTools/TestReference artifact and project/solution routing classification; and diff/whitespace/unresolved/conflict/stale scans all passed. |
| Pre-repair complete Controls project | passed before independent review | Historical 494/494 result; not rerun after these repairs in this lane. |
| Pre-repair `Risk=ControlRichSurface` | passed before independent review | Historical 37/37 result; not rerun after these repairs in this lane. |
| Pre-repair broad fast suite | passed before independent review | Historical Core 16, Runtime 613, Controls 475, DebugHost 84, Zellij SampleHost 319, LSP Broker 13; superseded by the final independent 1,524-test lane above. |
| Repair-lane diff integrity | passed | `git diff --check`, unresolved-file check, and changed-file conflict-marker scan produced no findings. |
| Final handoff plan-only integrity | passed | After reconciling this ledger, `git diff --check`, changed/untracked text conflict-marker and secret-signature scans, unresolved-path inspection, and targeted stale-status wording scans passed. Product tests were not rerun for this final plan-only evidence edit because the accepted final validation lane covered the unchanged product/build/test implementation. |
| Manual desktop visual validation | not run | No GUI authorization; automated headless assertions are not a substitute. |
| Runtime sidecar slow validation | not run | Out of scope for this Controls/SampleHost/build correction; no runtime/sidecar behavior changed and no live-sidecar proof is claimed. |

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Manual desktop visual confirmation | Subjective confirmation that the existing six-pixel dot is visible in the user's real SampleHost flow | Explicit authorization for an agent GUI launch or later operator checkpoint | Repo policy prohibits agent-launched GUI/app smoke by default | Automated headless visibility/accessibility tests only; not a substitute for manual proof | Not requested | Not run; does not block this automated implementation handoff | Keep manual proof unclaimed and request a checkpoint only if later needed for release/visual completion wording |
| Runtime sidecar slow validation | Live custom-sidecar behavior | None for this task | The task does not change runtime/sidecar behavior, and rerunning slow sidecar tests is explicitly out of scope | None; focused and broad non-slow automated proof only | Not needed | Not run by scope; no live-sidecar proof claimed | Revisit only if a later change touches runtime/sidecar behavior or makes a live-runtime claim |
| Runtime/provider credentials | None for the planned Controls/SampleHost source correction | None | Not applicable | None | Not needed | Clear | Keep runtime code out of scope unless evidence changes |
| Human product decision | Direct/routed/monitor-child unread boundary and duplicate-surface acknowledgement | None under the synthesized current-contract default | Four review lanes found a safe per-control default | None | Not needed | Clear; recorded default implemented | Keep the contract/tests aligned during handoff review |
| Bypasses/fallbacks | Correct approval unread semantics | None | Not applicable | No SampleHost pending-status workaround accepted | Not needed | Clear; reusable control projection implemented | Reject any handoff change that reintroduces shell-owned pending inference |

Manual blocker/bypass ledger: 1 unclaimed manual-validation item; no bypass is accepted as visual proof.

## Historical Planning-Only Validation Ledger

The following checks describe the original planning-only turn before implementation began. They are historical evidence, not current implementation validation; current proof is recorded in the implementation ledger above.

| Check | Status | Notes |
| --- | --- | --- |
| Tracked Markdown whitespace | passed | `git diff --check` produced no output. |
| New plan Markdown whitespace | passed | `git diff --no-index --check /dev/null plans/2026-07-10-workspace-approval-unread-dot-plan.md` produced no check output after normalizing the expected new-file diff status. |
| Conflict-marker scan | passed | Targeted `python3` scan found no unresolved markers in this plan or `plans/README.md`. |
| Placeholder/stale-status scan | passed | Targeted `python3` scan found no unresolved implementation placeholders or stale review/synthesis status wording. |
| Required plan sections and review ids | passed | Status, scope, review lanes, UI precedent, human decisions, validation, ledgers, and all four task/session ids are present. |
| Plan routing index | passed | `plans/README.md` routes the unread-dot area to this current follow-up while retaining the base implementation record. |
| Product build/tests | not applicable (historical planning turn) | The original planning-only turn changed Markdown and intentionally stopped before implementation; this does not describe the current implementation state. |
| Manual desktop visual validation | not run | No GUI launch was authorized; this remains an implementation/manual-proof concern, not planning validation. |

## Flat Done Ledger

- [x] 2026-07-10: Read `AGENTS.md` and loaded `worktree-flow`, `max-confidence`, `avalonia`, and `ui-precedent` guidance plus Avalonia expert rules.
- [x] 2026-07-10: Created exclusive worktree `/home/operator/source/repos/worktrees/approval-workspace-dot-plan` on `ai/approval-workspace-dot-plan` from fetched `origin/dev`.
- [x] 2026-07-10: Traced the existing workspace dot, pane aggregation, unread control projection, routed pending resolver, and monitor-child direct approval exception.
- [x] 2026-07-10: Confirmed current tests cover direct interactive approval only and lack routed-child/monitor-child unread coverage.
- [x] 2026-07-10: Drafted this initial implementation plan and refreshed the UI Affordance Precedent Brief without changing product code.
- [x] 2026-07-10: Ran four read-only investigate/xhigh max-confidence review lanes covering control lifecycle, SampleHost routes, validation/failure modes, and UX/accessibility precedent.
- [x] 2026-07-10: Synthesized review findings, resolved duplicate-surface and multi-identity defaults, strengthened the precedent/validation plan, and confirmed human decisions are none.
- [x] 2026-07-10: Passed docs-only planning validation and prepared the plan/index changes for the required local task-branch handoff commit.
- [x] 2026-07-10: Added focused failing routed, monitor-child, simultaneous typed-identity, precedence/re-exposure, mode/opt-in, focus/resolution, and stale-lifecycle Controls regressions before product edits.
- [x] 2026-07-10: Implemented the mode-aware actionable pending snapshot and exact per-identity unread lifecycle while preserving passive pending-event and completed-turn boundaries.
- [x] 2026-07-10: Added the hidden-workspace built-in monitor-child approval-to-dot-to-resolution SampleHost regression and strengthened existing narrow/top/left/accessibility dot assertions without changing chrome.
- [x] 2026-07-10: Applied and build-checked all repo-local Avalonia Developer Tools migration steps for DebugHost and Zellij SampleHost; verified the already-installed external tool version without writing outside the task worktree.
- [x] 2026-07-10: Updated current behavior docs and this implementation evidence/validation ledger.
- [x] 2026-07-10: Repaired late controlled-monitor reclassification ordering and controlled-state opt-in removal, with focused workspace-dot/no-resurrection coverage.
- [x] 2026-07-10: Added exact rendered-question dismiss identity checking and a stale Q1-to-Q2 replacement regression.
- [x] 2026-07-10: Preserved completion unread first observed while approval/question remains pending and covered both pending kinds.
- [x] 2026-07-10: Resolved the DevTools 2.2.3 duplicate-attachment conflict with one DEBUG attachment path, Debug-only packages, Release dependency proof, and a narrowly superseding decision record.
- [x] 2026-07-10: Repaired completion-first ordering so only completions first observed while pending remain latent, with exact no-resurrection coverage.
- [x] 2026-07-10: Made both sample diagnostics references private/non-transitive and clarified the executable-samples-only decision/current-state boundary.
- [x] 2026-07-10: Passed the exact completion-first regression (1/1), pending-first theory (2/2), full unread subset (21/21), four direct sample builds, two Debug test-project builds, and final sample/test diagnostics-output inspection.
- [x] 2026-07-10: Replaced the unreliable same-project property variants with two source-sharing test-reference project identities, isolated direct/test restore and output roots, solution entries, and adversarial no-clean build/output classification proof.
- [x] 2026-07-10: Relocated test-reference projects under `tests/`, factored per-sample common props, linked original C#/AXAML explicitly, restored one-csproj sample directories, and added the early Debug fallback for direct restore-extension paths.
- [x] 2026-07-10: Independent lifecycle and Avalonia/build re-reviews accepted the repaired behavior, build isolation, accessibility precedent, and final documentation wording.
- [x] 2026-07-10: Final independent validation lane `session-id-0304` passed 13 builds, focused regressions, `Risk=ControlRichSurface` 37/37, `Speed!=Slow` 1,524/1,524, artifact classification, and source-integrity scans.
- [x] 2026-07-10: Reconciled final status/review/validation/manual ledgers and passed the plan-only whitespace, conflict, secret-signature, unresolved-path, and stale-status checks without rerunning product tests against unchanged implementation files.
- [x] 2026-07-10: Staged the classified task files and created local implementation commit `6a034d61043849ecb91ee302db1c53424034a47e`; not pushed.
- [x] 2026-07-13: Merged exact root `dev` tip `1702db0bb14471892a6a9097f093745c733e46d2` with `--no-ff --no-commit` and resolved conflicts in the assigned task worktree.
- [x] 2026-07-13: Reconciled diagnostics conflicts to root's single DEBUG-only `.WithDeveloperTools()` authority and removed the superseded task TestReference/`AttachDeveloperTools()` path.
- [x] 2026-07-13: Ran post-merge focused validation: Controls unread 21/21, stale question/related 3/3, and SampleHost workspace-dot/monitor-child 5/5.
- [x] 2026-07-13: Created local merge commit `6d9a81c`; not pushed.
- [x] 2026-07-13: Reran all 12 pre-commit provenance failures successfully after the merge commit established the root gitlink in `HEAD`.
- [x] 2026-07-13: Passed helper-driven `Risk=ControlRichSurface` 38/38 and canonical `Speed!=Slow` 2,036 passed/four Windows-only skipped.
- [x] 2026-07-13: Recorded final validation and source-integrity evidence in a local ledger commit; not pushed.
