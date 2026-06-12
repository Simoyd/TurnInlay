# Unread Operator-Input Attention Dot Plan

## Status

- Phase: follow-up-final-validation-passed-handoff-commit-pending
- Last updated: 2026-06-11
- Current confidence: high after independent final review accepted the follow-up and final focused/full validation passed.
- Next action: create the local task-branch handoff commit; no GUI validation was agent-run.

## Goal

Add a single blue unread indicator that means exactly: a pane has unread operator input waiting: a newly completed turn, a pending approval/permission request, or a pending question.

- Blue dot present = unread.
- Blue dot absent = read/no unread operator-input wait.
- No red state, no multi-color status, no generic idle/status light.
- Clear completed-turn unread after the pane/control is intentionally visited and the prompt/composer has focus for about three seconds; clear pending approval/question unread immediately on resolution or after focus dwells inside the pending interaction surface for about three seconds.
- Expose the unread state from `OpenCodeControl` so host shells can aggregate it; wire the Zellij SampleHost workspace header to show a small blue dot when any pane in that workspace is unread.

## Scope

- `src/OpenCodeAvalonia.Controls`
  - Public control-owned unread operator-input state and change notification.
  - Control header blue dot visibility changed from always-on status decoration to hidden-by-default unread indicator.
  - Focus/dwell acknowledgement logic owned by the control.
- `samples/OpenCodeAvalonia.ZellijSampleHost`
  - Consume the public control unread state.
  - Store per-pane unread state in the sample pane model for aggregation/re-render.
  - Show a compact workspace-header blue dot when any pane in that workspace has unread operator input.
- `tests/`
  - Focused control and sample-host tests for unread set/clear and workspace aggregation.
- `docs/reference/control-contract.md`
  - Document the new public control state/event and semantics.

## Out Of Scope

- Persisting unread/read state across app restarts or shell-state recovery.
- Counts, badges with numbers, text pills, bell icons, glyphs, red/error states, multi-color status lights, or generic attention/status APIs.
- Treating initial idle/ready/not-started/restored completed transcripts as unread.
- Treating `WaitingForApproval` state alone, active-run follow-up availability, errors/faults/startup/config blockers, share confirmation, pickers, command palette, approval history rows, task/child-session activity, session catalog changes, or staged context as unread.
- Sample orchestration or shared sample infrastructure.
- Runtime/sidecar protocol changes.
- Manual GUI launch/smoke by an agent unless explicitly authorized later.

## Authority Inputs

- User decisions in this conversation:
  - The feature is unread/read, not red.
  - Dot present means unread; dot absent means read.
  - Dot should appear after a turn finishes and is waiting for more input, and after modeled pending approval/question waits.
  - Completed-turn unread should clear after the pane is selected/visited and the prompt box is focused for about three seconds; pending approval/question unread should clear immediately on resolution or after focus dwells inside the pending interaction surface for about three seconds.
  - The control should expose the state so the Zellij workspace header can aggregate it.
- `AGENTS.md` product/sample boundaries and workflow rules.
- `docs/architecture/current-state.md` current product truth.
- `docs/reference/control-contract.md` public control contract route.
- `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml` existing always-visible `HeaderStatusDot`.
- `samples/OpenCodeAvalonia.ZellijSampleHost/MainWindow.cs` workspace header and pane aggregation surfaces.

## Review Lanes

Four read-only investigate/xhigh review lanes were dispatched on 2026-06-11:

| Lane | Task/session id | Lens | Result |
| --- | --- | --- | --- |
| 1 | `session-id-0368` | Product/user outcome, public control contract, product-vs-sample boundary | Recommended narrow read-only control state/event; no persistence; replace/hide existing always-visible dot. |
| 2 | `session-id-0367` | Control implementation feasibility, lifecycle, focus/timers/threading/tests | Recommended transcript-derived completion trigger and UI-thread dwell timer cancellation rules. |
| 3 | `session-id-0366` | Zellij SampleHost aggregation, hidden/stacked panes, persistence/tests | Recommended aggregation from pane state, no shell-state persistence, separate unread dot path. |
| 4 | `session-id-0365` | UX/accessibility/visible UI precedent | Produced precedent brief; warned that adding a fourth child to `HeaderIdentityPanel` would not arrange without layout changes. |

## Current Plan

1. Add a narrow public unread operator-input state on `OpenCodeControl`.
   - Implemented shape: read-only public `HasUnreadOperatorInput` plus `UnreadOperatorInputStateChanged`.
   - Keep naming specific to unread operator input; avoid generic `HasAttention`, `StatusLight`, or multi-color/status APIs.
   - Raise changes on the UI thread, following existing control event patterns.
2. Detect newly completed turns and modeled pending operator-input waits inside the control.
   - Trigger unread only when the control observes a new terminal assistant/completed-turn fact after operator activity, a new `PendingApproval`, or a new `PendingQuestion`.
   - Do not trigger from `Ready`, idle status text, startup, title changes, `WaitingForApproval` state alone, active-run follow-up availability, generic errors/config blockers/startup failures, or existing/restored completed transcript state.
   - Prefer existing transcript/render/work-boundary completion evidence over runtime/session status alone.
3. Replace the current always-visible blue header dot semantics.
   - The existing `HeaderStatusDot` must become hidden when read and visible only when unread, or be replaced by an equivalent hidden-by-default unread dot in the same slot.
   - Do not leave the current always-visible blue dot in place, because that directly violates `dot present = unread`.
4. Clear unread with a focus dwell timer or explicit pending-request resolution.
   - Start or continue completed-turn clear dwell only when the control/pane is visited/selected and the composer/prompt actually has focus.
   - Start or continue approval/question clear dwell only when focus is inside the pending approval/question surface, because the composer is hidden for pending interactions.
   - Clear immediately when the pending approval/question disappears after answer/reject/resolution.
   - Use about three seconds.
   - Cancel/restart on focus loss, detach/dispose, session replacement/reset/shutdown, or a newer unread completion.
   - If the composer is already focused when a completion arrives, schedule the same dwell clear rather than leaving the state stuck.
5. Integrate Zellij SampleHost.
   - Subscribe to the public control unread state/event for each pane.
   - Store the current unread bool on `ZellijSamplePane` or an equivalent pane-owned sample state field.
   - Re-render/refresh workspace headers when the pane unread state changes.
   - Workspace header dot visibility = any pane in the workspace has unread operator input, including hidden and stacked panes.
   - Keep this separate from existing activity badges/classes, which represent running/approval/question/error/session state.
6. Update tests and docs.
   - Add public API guard updates if required by existing control API tests.
   - Add focused headless/control tests for set/clear semantics and timer cancellation.
   - Add sample-host tests for workspace aggregation, hidden/stacked panes, and no persistence.
   - Update `docs/reference/control-contract.md` for the new state/event and semantics.

## Defaults And Decisions Made

- Human decisions: none currently needed.
- State is transient and not persisted.
- `InteractionMode=Monitor` suppresses all unread operator-input state. `AllowUserInput=false` suppresses completed-turn unread and composer dwell only; pending approval/question unread and pending-surface dwell still apply while the control remains `Interactive`. Returning from monitor mode or re-enabling user input does not resurrect an already-read same identity.
- Existing blue accent resources should be reused; no new icon pack/glyph is needed.
- The dot is non-interactive and should not become a separate keyboard focus stop.
- The owning header/workspace tab should carry tooltip/automation help text so the dot is not the only accessible signal.

## UI Affordance Precedent Brief

### External Precedent

- Dot badges are common for unread/new activity where only presence/absence matters.
- Material UI Badge guidance explicitly uses dot badges for states like unread and recommends accessible labeling on the owning element.
- Fluent-style badge guidance fits status/description adjacency; count badges and alert icons are better for different meanings and are rejected here.

### Local Constraints

- The control header already has a small blue `HeaderStatusDot` in `OpenCodeControl.axaml` using `OpenCodeControlAccentBrush` and `OpenCodeControlStatusDotSize`.
- `HeaderIdentityPanel` currently lays out the existing status/title/action children; adding an extra direct child is risky unless that panel is deliberately changed.
- Zellij workspace headers already contain icon/name/close/action density; the unread dot must stay compact and must not add a row.
- Existing Zellij activity badges are multi-state text pills and should not be reused for unread/read.

### Recommended Pattern

- Reuse or repurpose the existing control header dot slot as a hidden-by-default unread dot.
- Add a separate compact blue dot in the workspace header near the icon/title.
- Keep both dots non-focusable, small, and tooltip/automation-backed.

### Rejected Alternatives

- Red dot: conflicts with user clarification and would imply error.
- Multi-color status light: expands scope beyond unread/read.
- Bell/exclamation/glyph/icon: unnecessary, less local, and risks introducing icon metaphor decisions.
- Count badge: no count requested and would imply stronger aggregation semantics.
- Text pill: too much density and duplicates existing status/activity surfaces.
- Adding a new row/chrome strip: conflicts with compact header constraints.

### Accessibility And Validation Requirements

- Dot visibility must not be the only accessible signal.
- While unread, owning control/header automation/help text should include wording like `Unread operator input waiting`.
- While a workspace contains unread panes, its select button/header help text should include wording like `Contains unread operator input pane`.
- Keyboard acknowledgement path must work through selecting the pane and focusing the relevant surface, then waiting about three seconds: the composer for completed-turn unread and the pending approval/question surface for pending interaction unread.
- Manual visual validation should cover active/inactive workspace tabs, top/left workspace header placement, stacked panes, hidden workspaces, narrow title truncation, hover/focus states, and dark-theme contrast. Manual visual validation status is currently not run.

## Synthesized Review Findings

- The existing always-visible blue status dot is the main conflict; implementation must explicitly remove/repurpose/hide it when read.
- `Ready`/idle and `WaitingForApproval` state alone are not safe triggers. Completion must be tied to newly observed terminal assistant/turn facts; approval/question unread must be tied to modeled pending request objects.
- Host aggregation must not inspect the control visual tree. The control should expose a public state/event and the sample should consume that state.
- Hidden/unmounted panes need pane-model unread state because workspace header aggregation cannot depend only on mounted controls.
- Public control surface changes require docs and tests.
- A fourth direct child in `HeaderIdentityPanel` is a layout trap; use the existing slot or intentionally update the panel.

## Human Decisions

None.

## Gaps, Concerns, And Blockers

- Manual visual validation remains not run and should be reported that way until an operator validates screenshots/app behavior.
- Follow-up implemented public names are `HasUnreadOperatorInput` and `UnreadOperatorInputStateChanged`.
- Implemented trigger uses newly observed completed assistant turns after an operator-authored prompt, including authoritative work-boundary completion when available, plus modeled `PendingApproval` and `PendingQuestion` identities keyed as `approval:{sessionId}:{requestId}` and `question:{sessionId}:{requestId}`.

## Acceptance Criteria

- A fresh/read control shows no blue dot in its header.
- A newly completed assistant turn, pending approval, or pending question sets the control unread state and shows the blue header dot.
- Initial startup, idle/ready state without a new completion, restored completed transcript attach, `WaitingForApproval` state alone, active-run follow-up availability, and generic errors/config/startup blockers alone do not set unread.
- Focusing/visiting the pane composer for about three seconds clears completed-turn unread and hides the dot; focusing the pending approval/question surface for about three seconds clears pending interaction unread; pending interaction resolution clears immediately.
- The clear timer cancels on focus loss, reset/shutdown/session replacement, detach/dispose, monitor mode, and newer unread identity. Disabling user input cancels completed-turn composer dwell, but not pending approval/question dwell while the control remains interactive.
- Same approval/question request id does not resurrect unread after read clear; a new request id sets unread again.
- The public unread state/event allows hosts to observe state without visual-tree inspection.
- Zellij workspace header shows one blue dot when any pane in that workspace has unread operator input and hides it when none are unread.
- Hidden/stacked/unmounted panes still contribute to workspace aggregation via pane state.
- Unread state is not persisted in shell state.
- Accessibility tooltip/automation help text describes unread state on the owning control/header/tab.

## Validation Strategy

- Run focused control tests for unread state trigger/clear/cancellation and public event behavior.
- Run focused Zellij SampleHost tests for workspace aggregation and hidden/stacked panes.
- Run API guard tests if public surface snapshots exist.
- Run `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` after implementation unless scope is narrowed with explicit justification.
- Run matching risk-targeted tests if touched code maps to documented `Risk=<area>` groups.
- Do not run GUI/sample app launch from an agent without explicit authorization; report manual visual validation as not run or blocked on manual UI validation.

## Implementation Handoff

- Work from task worktree `/home/operator/source/repos/worktrees/OpenCodeAvalonia-unread-attention-plan` on branch `ai/unread-attention-plan`, or create a successor task worktree from latest `origin/dev` if this planning branch has been closed.
- Before implementation, verify current branch/root/status and preserve this plan.
- Use Avalonia styled/resource patterns for the visible dot; avoid broad refactors.
- Keep code-behind limited to control focus/timer mechanics and host event glue.
- Update `docs/reference/control-contract.md` with the new state/event.
- Commit follow-up implementation changes locally on `ai/unread-attention-plan` for operator handoff; do not push, merge, rebase, clean up, or mutate the protected root.

## Manual Blocker And Bypass Ledger

| Item | Status | Notes |
| --- | --- | --- |
| Manual visual validation | Not run | Required for final visual confidence; agents must not launch GUI apps without explicit authorization. |
| Human product decisions | Clear | No remaining human decision is required for first implementation. |
| Local task-branch commit | Pending in this handoff | Follow-up review and validation are accepted/passed; commit locally on `ai/unread-attention-plan` without push/merge/cleanup. |
| Runtime/sidecar/provider credentials | Not applicable | Feature is control/sample UI state only. |
| Bypasses/fallbacks | Clear | No bypass accepted. |

## Lifecycle Ledger

- [x] 2026-06-11: User clarified the feature is read/unread only; blue dot present means unread, absent means read.
- [x] 2026-06-11: Loaded `worktree-flow`, `max-confidence`, `avalonia`, and `ui-precedent` guidance.
- [x] 2026-06-11: Created task worktree `/home/operator/source/repos/worktrees/OpenCodeAvalonia-unread-attention-plan` on `ai/unread-attention-plan` from `origin/dev` for durable planning artifact maintenance.
- [x] 2026-06-11: Dispatched four read-only investigate/xhigh review lanes.
- [x] 2026-06-11: Synthesized review findings into this plan.
- [x] Prior committed implementation: implement control unread state and header dot.
- [x] Prior committed implementation: implement Zellij workspace header aggregation dot.
- [x] Prior committed implementation: update tests and control contract docs.
- [x] Prior committed implementation: run validation and record results before the follow-up request.
- [x] Prior committed implementation: commit completed implementation work locally before the follow-up request.
- [x] 2026-06-11: Follow-up request added pending approval/question unread operator-input semantics, broader API naming, pending-surface focus dwell, docs, and focused tests; changes intentionally remain uncommitted for review/validation/handoff lanes.
- [x] 2026-06-11: Follow-up review found pending approval/question unread was incorrectly gated by `AllowUserInput=false`; required split completed-turn unread gating from interactive pending-surface unread gating.
- [x] 2026-06-11: Follow-up fix split completed-turn unread gating (`AllowUserInput` plus interactive composer input) from pending approval/question unread gating (interactive pending surfaces), and added an `AllowUserInput=false` pending unread regression.
- [x] 2026-06-11: Follow-up docs/test correction clarified completed-turn vs pending-request gating and extended the `AllowUserInput=false` pending regression to cover pending-surface dwell clear.
- [x] 2026-06-11: Final independent review verdict accepted the follow-up implementation.
- [x] 2026-06-11: Final validation passed, including focused unread/operator-input tests, API/layout guard tests, Zellij workspace unread/badge tests, full fast suite, and `Risk=ControlRichSurface`.
- [x] 2026-06-11: Handoff request authorized local task-branch commit only; push, merge, rebase, cleanup, protected-root mutation, GUI launch, and feature changes remain out of scope.
- [x] 2026-06-11: Bare `PUSH` authorized closeout to `origin/dev`; first push was rejected as non-fast-forward because `origin/dev` had advanced.
- [x] 2026-06-11: Merged updated `origin/dev` into the task branch; conflicts in `docs/architecture/current-state.md` and `samples/OpenCodeAvalonia.ZellijSampleHost/MainWindow.cs` were reviewed by two read-only investigate lanes and resolved by preserving both parent-routed pending-interaction support and unread operator-input behavior.
- [x] 2026-06-11: Post-merge integration validation passed before the merge-resolution commit.

## Implementation Validation Ledger

| Check | Status | Notes |
| --- | --- | --- |
| Prior focused Controls unread tests | passed | Prior implementation ran `dotnet test "tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj" --filter "FullyQualifiedName~UnreadOperatorInput\|FullyQualifiedName~CompletedTurn\|FullyQualifiedName~CompletedAssistantTurn\|FullyQualifiedName~CompletedAuthoritativeWorkBoundary\|FullyQualifiedName~ComposerFocusDwell" -m:1` equivalent coverage before the follow-up rename/request expansion. |
| Prior focused Zellij unread tests | passed | Prior implementation ran `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj --filter "FullyQualifiedName~WorkspaceHeaderUnreadDot" -m:1`; passed 2 tests before the follow-up request. |
| Prior fast test suite | passed | Prior implementation ran `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1`; passed Core 16, Runtime 574, Controls 374, DebugHost 82, ZellijSampleHost 300, LspBroker 13 before the follow-up request. |
| Prior ControlRichSurface risk group | passed | Prior implementation ran `dotnet test OpenCodeAvalonia.sln --filter "Risk=ControlRichSurface" -m:1`; passed Controls 16 before the follow-up request; other projects had no matching tests. |
| Prior independent final review | accepted | No must-fix issues before the follow-up request; residual risks were manual visual validation not run and minor API member-list coverage gap judged non-blocking. |
| Prior diff whitespace | passed | `git diff --check` produced no output before the follow-up request. |
| Prior changed-file conflict marker scan | passed | `git diff --name-only --diff-filter=ACM -z -- ':!upstream/opencode' \| xargs -0 -r rg -n "^(<<<<<<< .+\|=======$\|>>>>>>> .+)$"` produced no output before the follow-up request. |
| Manual visual validation | not run | Agents did not launch GUI/sample apps; remains operator-owned per repo policy. |
| Follow-up focused Controls unread/API tests before review | passed | `dotnet test "tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj" --filter "FullyQualifiedName~UnreadOperatorInput|FullyQualifiedName~OpenCodeControlPublicAvaloniaPropertiesRemainDirectProperties|FullyQualifiedName~OpenCodeControlPublicDirectPropertiesPreserveClrDefaults|FullyQualifiedName~ExportedControlTypesRemainIntentional|FullyQualifiedName~HeaderChromeUsesCompactStatusAndActionLayout" -m:1` passed 11 tests; `dotnet test "tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj" --filter "FullyQualifiedName~UnreadOperatorInput" -m:1` passed 9 tests, but these did not cover `AllowUserInput=false` pending unread. |
| Follow-up completed-turn regression tests before review | passed | `dotnet test "tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj" --filter "FullyQualifiedName~CompletedTurn|FullyQualifiedName~CompletedAssistantTurn|FullyQualifiedName~CompletedAuthoritativeWorkBoundary|FullyQualifiedName~ComposerFocusDwell|FullyQualifiedName~SameCompletedTurn" -m:1` passed 11 tests before the pending-gate review finding. |
| Follow-up focused Zellij unread tests before review | passed | `dotnet test "tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj" --filter "FullyQualifiedName~WorkspaceHeaderUnreadDot" -m:1` passed 2 tests before the pending-gate review finding. |
| Follow-up pending-gate focused regression | passed | `dotnet test "tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj" --filter "FullyQualifiedName~AllowUserInputFalseInteractivePendingApprovalAndQuestionSetUnreadOperatorInput|FullyQualifiedName~DisablingUserInputClearsUnreadOperatorInputAndSuppressesSameCompletedTurn|FullyQualifiedName~MonitorInteractionModeSuppressesPendingApprovalUnreadOperatorInput" -m:1` passed 3 tests after the pending-gate fix. |
| Follow-up unread operator-input suite | passed | `dotnet test "tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj" --filter "FullyQualifiedName~UnreadOperatorInput" -m:1` passed 10 tests after the pending-gate fix. |
| Follow-up stale wording scan | passed | Targeted scan of `docs/reference/control-contract.md`, `docs/architecture/current-state.md`, and this plan found no remaining `monitor/no-composer` or `disabled input` wording. |
| Follow-up `AllowUserInput=false` pending dwell regression | passed | `dotnet test "tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj" --filter "FullyQualifiedName~AllowUserInputFalseInteractivePendingApprovalAndQuestionSetUnreadOperatorInput" -m:1` passed 1 test after extending the regression to assert focus-dwell clear for approval and question surfaces. |
| Follow-up diff whitespace | passed | `git diff --check` produced no output after the docs/test correction. |
| Final diff whitespace | passed | `git diff --check` passed in final validation before handoff commit. |
| Final conflict marker scan | passed | Conflict marker scan across changed/untracked non-deleted paths passed; no markers in 15 paths. |
| Final focused Controls unread/operator-input tests | passed | Focused Controls unread/operator-input suite passed, 18 tests. |
| Final focused API/layout guard tests | passed | Focused API/layout guard tests passed, 6 tests. |
| Final focused Zellij workspace unread/badge tests | passed | Focused Zellij workspace unread/badge tests passed, 3 tests. |
| Final fast test suite | passed | `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` passed, 1367 tests. |
| Final ControlRichSurface risk group | passed | `dotnet test OpenCodeAvalonia.sln --filter "Risk=ControlRichSurface" -m:1` passed, 16 Controls tests; other projects had no matching tests. |
| Final independent review | accepted | Review verdict accepted the follow-up implementation for handoff. |
| Post-merge conflict reviews | passed | Two read-only investigate lanes reviewed `origin/dev` and task-branch intent for the `current-state.md` and `MainWindow.cs` conflicts; both recommended combining remote parent-routed pending-interaction wiring/docs with task unread operator-input wiring/docs. |
| Post-merge diff whitespace | passed | `git diff --check` and `git diff --cached --check` passed after conflict resolution. |
| Post-merge conflict marker scan | passed | Staged changed-file scan `git diff --cached --name-only --diff-filter=ACM -z \| xargs -0 -r rg -n '^(<<<<<<< .+\|=======$\|>>>>>>> .+)$'` produced no output. |
| Post-merge focused Controls unread/operator-input tests | passed | `dotnet test "tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj" --filter "FullyQualifiedName~UnreadOperatorInput\|FullyQualifiedName~CompletedTurn\|FullyQualifiedName~CompletedAssistantTurn\|FullyQualifiedName~CompletedAuthoritativeWorkBoundary\|FullyQualifiedName~ComposerFocusDwell" -m:1` passed 18 tests. |
| Post-merge focused API/layout guard tests | passed | Focused API/layout guard filter passed 2 tests at the merged integration point. |
| Post-merge focused Zellij workspace unread/badge tests | passed | `dotnet test "tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj" --filter "FullyQualifiedName~WorkspaceHeaderUnreadDot\|FullyQualifiedName~PlaceholderPaneActivityUpdatesBadgesWhileHydrationIsGated" -m:1` passed 3 tests. |
| Post-merge fast test suite | passed | `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` passed Core 16, Runtime 586, Controls 394, DebugHost 82, ZellijSampleHost 305, and LspBroker 13 tests. |
| Post-merge ControlRichSurface risk group | passed | `dotnet test OpenCodeAvalonia.sln --filter "Risk=ControlRichSurface" -m:1` passed 16 Controls tests; other projects had no matching tests. |
