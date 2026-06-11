# Unread Turn Attention Dot Plan

## Status

- Phase: implemented-local-handoff
- Last updated: 2026-06-11
- Current confidence: high after four read-only investigate/xhigh review lanes
- Next action: use the final handoff response commit hash to decide whether to push/merge after any desired manual visual validation; no GUI validation was agent-run.

## Goal

Add a single blue unread indicator that means exactly: a pane has a newly completed turn waiting for the operator.

- Blue dot present = unread.
- Blue dot absent = read/no new completed turn.
- No red state, no multi-color status, no generic idle/status light.
- Clear the unread state after the pane/control is intentionally visited and the prompt/composer has focus for about three seconds.
- Expose the unread state from `OpenCodeControl` so host shells can aggregate it; wire the Zellij SampleHost workspace header to show a small blue dot when any pane in that workspace is unread.

## Scope

- `src/OpenCodeAvalonia.Controls`
  - Public control-owned unread state and change notification.
  - Control header blue dot visibility changed from always-on status decoration to hidden-by-default unread indicator.
  - Focus/dwell acknowledgement logic owned by the control.
- `samples/OpenCodeAvalonia.ZellijSampleHost`
  - Consume the public control unread state.
  - Store per-pane unread state in the sample pane model for aggregation/re-render.
  - Show a compact workspace-header blue dot when any pane in that workspace is unread.
- `tests/`
  - Focused control and sample-host tests for unread set/clear and workspace aggregation.
- `docs/reference/control-contract.md`
  - Document the new public control state/event and semantics.

## Out Of Scope

- Persisting unread/read state across app restarts or shell-state recovery.
- Counts, badges with numbers, text pills, bell icons, glyphs, red/error states, multi-color status lights, or generic attention/status APIs.
- Treating initial idle/ready/not-started/restored sessions as unread.
- Sample orchestration or shared sample infrastructure.
- Runtime/sidecar protocol changes.
- Manual GUI launch/smoke by an agent unless explicitly authorized later.

## Authority Inputs

- User decisions in this conversation:
  - The feature is unread/read, not red.
  - Dot present means unread; dot absent means read.
  - Dot should appear after a turn finishes and is waiting for more input.
  - Dot should clear after the pane is selected/visited and the prompt box is focused for about three seconds.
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

1. Add a narrow public unread state on `OpenCodeControl`.
   - Preferred shape: a read-only public property such as `HasUnreadCompletedTurn` plus a changed event such as `UnreadCompletedTurnStateChanged`.
   - Keep naming specific to unread completed turn semantics; avoid generic `HasAttention`, `StatusLight`, or multi-color/status APIs.
   - Raise changes on the UI thread, following existing control event patterns.
2. Detect newly completed turns inside the control.
   - Trigger unread only when the control observes a new terminal assistant/completed-turn fact after operator activity.
   - Do not trigger from `Ready`, idle status text, startup, title changes, pending approval/question alone, generic errors alone, or existing/restored transcript state.
   - Prefer existing transcript/render/work-boundary completion evidence over runtime/session status alone.
3. Replace the current always-visible blue header dot semantics.
   - The existing `HeaderStatusDot` must become hidden when read and visible only when unread, or be replaced by an equivalent hidden-by-default unread dot in the same slot.
   - Do not leave the current always-visible blue dot in place, because that directly violates `dot present = unread`.
4. Clear unread with a focus dwell timer.
   - Start or continue clear dwell only when the control/pane is visited/selected and the composer/prompt actually has focus.
   - Use about three seconds.
   - Cancel/restart on focus loss, detach/dispose, session replacement/reset/shutdown, or a newer unread completion.
   - If the composer is already focused when a completion arrives, schedule the same dwell clear rather than leaving the state stuck.
5. Integrate Zellij SampleHost.
   - Subscribe to the public control unread state/event for each pane.
   - Store the current unread bool on `ZellijSamplePane` or an equivalent pane-owned sample state field.
   - Re-render/refresh workspace headers when the pane unread state changes.
   - Workspace header dot visibility = any pane in the workspace is unread, including hidden and stacked panes.
   - Keep this separate from existing activity badges/classes, which represent running/approval/question/error/session state.
6. Update tests and docs.
   - Add public API guard updates if required by existing control API tests.
   - Add focused headless/control tests for set/clear semantics and timer cancellation.
   - Add sample-host tests for workspace aggregation, hidden/stacked panes, and no persistence.
   - Update `docs/reference/control-contract.md` for the new state/event and semantics.

## Defaults And Decisions Made

- Human decisions: none currently needed.
- State is transient and not persisted.
- Monitor/no-composer panes are excluded from unread by default for the first implementation because the user-specified acknowledgement path requires composer focus. If future product direction wants monitor-pane unread semantics, add a separate visible-dwell acknowledgement rule explicitly.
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
- While unread, owning control/header automation/help text should include wording like `Unread completed turn waiting`.
- While a workspace contains unread panes, its select button/header help text should include wording like `Contains unread pane`.
- Keyboard acknowledgement path must work through selecting the pane and focusing the composer, then waiting about three seconds.
- Manual visual validation should cover active/inactive workspace tabs, top/left workspace header placement, stacked panes, hidden workspaces, narrow title truncation, hover/focus states, and dark-theme contrast. Manual visual validation status is currently not run.

## Synthesized Review Findings

- The existing always-visible blue status dot is the main conflict; implementation must explicitly remove/repurpose/hide it when read.
- `Ready`/idle is not a safe trigger. Completion must be tied to newly observed terminal assistant/turn facts.
- Host aggregation must not inspect the control visual tree. The control should expose a public state/event and the sample should consume that state.
- Hidden/unmounted panes need pane-model unread state because workspace header aggregation cannot depend only on mounted controls.
- Public control surface changes require docs and tests.
- A fourth direct child in `HeaderIdentityPanel` is a layout trap; use the existing slot or intentionally update the panel.

## Human Decisions

None.

## Gaps, Concerns, And Blockers

- Manual visual validation remains not run and should be reported that way until an operator validates screenshots/app behavior.
- Implemented public names are `HasUnreadCompletedTurn` and `UnreadCompletedTurnStateChanged`.
- Implemented trigger uses newly observed completed assistant turns after an operator-authored prompt, including authoritative work-boundary completion when available.

## Acceptance Criteria

- A fresh/read control shows no blue dot in its header.
- A newly completed assistant turn sets the control unread state and shows the blue header dot.
- Initial startup, idle/ready state without a new completion, restored transcript attach, approval/question pending, and generic errors alone do not set unread.
- Focusing/visiting the pane composer for about three seconds clears unread and hides the dot.
- The clear timer cancels on focus loss, reset/shutdown/session replacement, detach/dispose, and newer completion.
- The public unread state/event allows hosts to observe state without visual-tree inspection.
- Zellij workspace header shows one blue dot when any pane in that workspace is unread and hides it when none are unread.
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
- Commit implementation work locally after validation per repo workflow.

## Manual Blocker And Bypass Ledger

| Item | Status | Notes |
| --- | --- | --- |
| Manual visual validation | Not run | Required for final visual confidence; agents must not launch GUI apps without explicit authorization. |
| Human product decisions | Clear | No remaining human decision is required for first implementation. |
| Local task-branch commit | Authorized for this handoff | The final handoff prompt lifted the prior no-commit blocker; the local task-branch commit is the durable handoff and the exact hash is reported by the committing lane. |
| Runtime/sidecar/provider credentials | Not applicable | Feature is control/sample UI state only. |
| Bypasses/fallbacks | Clear | No bypass accepted. |

## Lifecycle Ledger

- [x] 2026-06-11: User clarified the feature is read/unread only; blue dot present means unread, absent means read.
- [x] 2026-06-11: Loaded `worktree-flow`, `max-confidence`, `avalonia`, and `ui-precedent` guidance.
- [x] 2026-06-11: Created task worktree `/home/operator/source/repos/worktrees/OpenCodeAvalonia-unread-attention-plan` on `ai/unread-attention-plan` from `origin/dev` for durable planning artifact maintenance.
- [x] 2026-06-11: Dispatched four read-only investigate/xhigh review lanes.
- [x] 2026-06-11: Synthesized review findings into this plan.
- [x] Implement control unread state and header dot.
- [x] Implement Zellij workspace header aggregation dot.
- [x] Update tests and control contract docs.
- [x] Run validation and record results.
- [x] Commit completed implementation work locally.

## Implementation Validation Ledger

| Check | Status | Notes |
| --- | --- | --- |
| Focused Controls unread tests | passed | `dotnet test "tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj" --filter "FullyQualifiedName~UnreadCompletedTurn\|FullyQualifiedName~CompletedTurn\|FullyQualifiedName~CompletedAssistantTurn\|FullyQualifiedName~CompletedAuthoritativeWorkBoundary\|FullyQualifiedName~ComposerFocusDwell" -m:1` passed 12 tests. |
| Focused Zellij unread tests | passed | `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj --filter "FullyQualifiedName~WorkspaceHeaderUnreadDot" -m:1` passed 2 tests. |
| Fast test suite | passed | `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` passed: Core 16, Runtime 574, Controls 374, DebugHost 82, ZellijSampleHost 300, LspBroker 13. |
| ControlRichSurface risk group | passed | `dotnet test OpenCodeAvalonia.sln --filter "Risk=ControlRichSurface" -m:1` passed, Controls 16 passed; other projects had no matching tests. |
| Independent final review | accepted | No must-fix issues; residual risks were manual visual validation not run and minor API member-list coverage gap judged non-blocking. |
| Diff whitespace | passed | `git diff --check` produced no output. |
| Changed-file conflict marker scan | passed | `git diff --name-only --diff-filter=ACM -z -- ':!upstream/opencode' \| xargs -0 -r rg -n "^(<<<<<<< .+\|=======$\|>>>>>>> .+)$"` produced no output. |
| Manual visual validation | not run | Agents did not launch GUI/sample apps; remains operator-owned per repo policy. |
