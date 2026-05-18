# Prompt Actions Responsive Layout Plan

Date: 2026-05-18

## Status

- Phase: max-confidence plan review complete; implementation intentionally not started.
- Last updated: 2026-05-18.
- Current confidence: High for a reusable `OpenCodeControl` layout/test change; remaining uncertainty is implementation proof of Avalonia `TextBox` natural one-line measurement, compact threshold stability, and focus order after responsive repositioning.
- Next action: after a separate implementation request, update the control composer layout and add headless layout regression tests.

## User Request

Make the prompt input one line tall by default and allow it to expand from there as it does today. When the composer is narrow enough that the Send and Stop buttons no longer fit in the lower action row, collapse those buttons up into a vertical rail to the right of the prompt input, with Send on top and Stop underneath. In that compact state, the default prompt row may become thicker than one line because of the two-button rail. If the prompt input expands, the vertical Send/Stop rail should remain bottom-aligned with the prompt box.

The user explicitly requested a Markdown plan only and said not to implement in this task.

## Scope

- Plan the reusable `OpenCodeControl` composer layout under `src/OpenCodeAvalonia.Controls`.
- Preserve existing prompt submission, cancellation, attachment, agent picker, run-target picker, suggestion, command hint, approval, question, decision-review, and share-card behavior.
- Add or update controls tests under `tests/OpenCodeAvalonia.Controls.Tests` in the eventual implementation pass.
- Keep the change inside the reusable control; do not add a sample-host-only workaround.

## Non-Goals

- No implementation in this plan-only task.
- No public API, runtime/session, sidecar, provider/account, or sample shell behavior changes.
- No arbitrary host-facing responsive setting unless implementation evidence shows a real reusable-control need.
- No duplicate named Send/Stop controls if the same visual elements can be moved or restyled safely.

## Current Evidence

- `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml` currently defines `ComposerTextBox` with `AcceptsReturn="True"`, `TextWrapping="Wrap"`, `MaxHeight="180"`, and hard-coded `MinHeight="76"`, which prevents a true one-line default prompt.
- The current action area is `ComposerActionRow`, with `AttachButton` on the left and a right-aligned `WrapPanel` containing `AgentPicker`, `RunTargetButton`, `CancelButton` (`Stop`), and `SubmitButton` (`Send`).
- On narrow widths, the current `WrapPanel` can wrap controls beneath the input row, as shown in the supplied screenshot, but it does not move Send/Stop beside the prompt.
- Existing composer tests already cover wide-toolbar order, agent/run-target placement, collapsed empty pre-prompt space, visible suggestion space, submission, cancellation, and pending interactions. The implementation should extend these tests rather than replacing them wholesale.

## Desired Behavior

- Wide/default layout:
  - Prompt input starts at one line tall when empty or single-line.
  - Prompt input grows vertically for multiline/wrapped input, bounded by the current maximum-height behavior.
  - Attach, agent, run-target, Stop, and Send remain in the lower action row with existing visual order unless implementation evidence shows a necessary minor adjustment.
- Narrow/compact layout:
  - Send and Stop move up to the right side of the prompt input when they would not fit cleanly in the lower action row.
  - Send is above Stop.
  - The lower action row continues to host Attach plus the agent/run-target selectors as space allows.
  - The prompt row height is at least the vertical Send/Stop rail height, so the compact empty prompt may be taller than the wide one-line default.
  - When the prompt grows taller than the two-button rail, the rail remains bottom-aligned with the prompt box.
- All states:
  - Stop remains available when cancellation is possible.
  - Send remains hidden for pending approval/question states as it is today.
  - Pending approval/question states should preserve current replacement semantics: prompt input and normal Send are hidden, Stop remains available/enabled when cancellable, and compact right-of-prompt rail geometry is only required when the prompt itself is visible.
  - Accessibility names remain equivalent: `Submit prompt` for Send and `Stop current run` for Stop.

## Implementation Approach

1. Replace the prompt/action portion inside `ComposerInputSurface` with a small responsive input layout while leaving the optional pre-prompt stack intact.
   - Keep existing card names such as `ApprovalCard`, `QuestionCard`, `DecisionReviewCard`, `ComposerSuggestionCard`, `ComposerCommandHintCard`, and `ComposerTextBox` stable.
   - Introduce a named prompt layout container, for example `ComposerPromptLayout`, with rows for the prompt and toolbar and a right-side column usable by the compact Send/Stop rail.
2. Remove the hard-coded `ComposerTextBox MinHeight="76"` and use a one-line baseline.
   - Preferred first attempt: let the styled `TextBox` measure naturally with `AcceptsReturn`, `TextWrapping`, and `MaxHeight="180"` unchanged.
   - If natural measurement is inconsistent, add a narrow control resource for the composer one-line minimum after verifying the Avalonia TextBox API and actual headless layout.
3. Keep one logical Send button and one logical Stop button if possible.
   - Preferred shape: place `SubmitButton` and `CancelButton` in a named primary-action grid whose position and child placement are updated by internal control layout state.
   - In wide mode, preserve current visual order: Stop then Send in the lower action row.
   - In compact mode, arrange the same controls vertically as Send then Stop to the right of the prompt.
   - Avoid duplicated visible or named buttons because duplicate controls can confuse tests, automation, focus order, and command state.
   - Keep keyboard focus order aligned with the visible operator flow: wide mode should preserve the current lower-row order, while compact mode should focus Send before Stop after the prompt unless implementation evidence proves a safer accessible order.
4. Use an internal responsive trigger based on actual fit, not a hard-coded host/window breakpoint.
   - Measure the available composer action width against the desired width of the currently effective visible controls, including Attach, agent/run-target selectors, Send, Stop, margins, and spacing.
   - Continue accounting for Send/Stop in the wide-row fit calculation even while compact, so the mode does not oscillate merely because the primary buttons were removed from the row.
   - Switch to compact Send/Stop placement when the horizontal action row cannot fit the primary buttons without wrapping.
   - Use a small hysteresis or deferred layout update if needed to avoid mode oscillation near the threshold.
   - Keep this state internal to `OpenCodeControl` or its private view model; do not expose it as a public property.
5. Preserve focus, keyboard, and click semantics.
   - Existing `OnSubmitClick`, `OnCancelClick`, Enter-to-send, Shift/Ctrl+Enter newline behavior, and prompt history navigation should be unchanged.
   - Do not alter pending approval/question handling except for layout placement of the existing controls.

## Max-Confidence Review Findings

- Review lanes used: 4 read-only `investigate` lanes (`session-id-1037`, `session-id-1036`, `session-id-1035`, `session-id-1034`).
- Lens coverage: UX/accessibility/focus order, Avalonia layout architecture, state/cancellation/pending-interaction coupling, and validation/proof quality.
- Human-needed decisions: none.
- True blockers or dangerous ambiguity: none for planning; implementation remains intentionally blocked until a separate implementation request.
- Decided defaults:
  - Keep the change entirely in the reusable `OpenCodeControl` and matching controls tests; do not introduce public APIs, runtime changes, sample-host workarounds, or host settings.
  - Preserve existing control names, handlers, visibility/enabled bindings, and automation names.
  - Use one logical `SubmitButton` and one logical `CancelButton`; do not duplicate hidden or named Send/Stop controls.
  - Prefer a compact primary-action grid over a simple orientation switch because wide order is Stop then Send while compact order is Send above Stop.
  - Base compact switching on measured fit of effective visible controls, with Send/Stop included in the wide-row fit calculation even while compact to avoid self-toggle oscillation.
  - Preserve pending approval/question semantics: prompt input and normal Send stay hidden; Stop remains available when cancellable; do not require right-of-prompt rail geometry when the prompt is absent.
  - Treat focus order and exactly-one visible/effective Send/Stop controls as testable acceptance details, not visual polish.

## Regression Tests

- Add or update headless composer layout tests in `tests/OpenCodeAvalonia.Controls.Tests/OpenCodeControlTests.Composer.cs`:
  - Wide empty/default prompt: at a wide window width, assert `ComposerTextBox` starts materially below the old 76px minimum and remains in the wide lower-toolbar layout.
  - Empty/single-line prompt baseline: assert the default prompt is one-line tall, not merely shorter than the old hard-coded 76px minimum.
  - Prompt expansion: set multiline or wrapping text and assert `ComposerTextBox` height increases while respecting the max-height behavior.
  - Wide action order: keep coverage that Attach is left, agent/run-target selectors precede primary actions, Stop is before Send, and all controls are vertically aligned in the lower row.
  - Narrow compact actions: at a narrow width, assert `SubmitButton` is to the right of `ComposerTextBox`, above `CancelButton`, and both are inside the prompt row rather than wrapped below it.
  - Compact bottom alignment: at the same narrow width with expanded prompt text, assert the bottom of the vertical Send/Stop rail aligns with the bottom of the prompt box within a small layout tolerance.
  - Compact focus/accessibility: assert visual and focus order agree for Send then Stop, automation names are unchanged, and exactly one effective visible Send and Stop control instance exists.
  - Resize stability: resize wide to narrow to wide and assert the primary actions return to the correct placement without stale compact state or layout oscillation.
  - Pending interaction state: with approval/question pending, assert prompt input and Send remain hidden while Stop remains visible/enabled when cancellable; do not require right-of-prompt rail geometry when no prompt box is visible.
  - Compact click behavior: click compact Send and Stop and assert they still invoke the existing submission/cancellation paths.
- Prefer geometry assertions using existing helpers such as `WaitForLayoutAsync` and `GetBoundsRelativeTo`; avoid screenshot-only proof.

## Validation Plan For Implementation Pass

- `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~Composer"`
- `dotnet build OpenCodeAvalonia.sln`
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`
- `dotnet test OpenCodeAvalonia.sln --filter "Risk=ControlRichSurface"`
- Optional/manual if exact visual confirmation is needed: run DebugHost or Zellij SampleHost at a narrow width matching the supplied screenshot and verify Send/Stop collapse into the right-side vertical rail.

## Acceptance Criteria

- Empty/default prompt input is one line tall in wide layout.
- Prompt input still expands vertically for multiline/wrapped content and remains bounded by the existing max-height intent.
- Send/Stop remain in the lower action row when they fit.
- When they do not fit, Send/Stop move to a compact vertical rail to the right of the prompt with Send above Stop.
- The compact action rail remains bottom-aligned as the prompt grows.
- No public API, runtime, or sample-only workaround is introduced.
- Composer layout regression tests cover wide, compact, and expanded-prompt cases.

## Done Ledger

| Item | Status | Evidence |
| --- | --- | --- |
| Create plan-only handoff | Complete | This file records the requested behavior, evidence, approach, tests, validation, and acceptance criteria. |
| Link plan from plan index | Complete | `plans/README.md` routes prompt composer responsive action layout work to this plan. |
| Implement UI change | Not started by request | User explicitly said `do not implement`. |
| Run product validation | Not applicable for plan-only task | No product code, tests, contracts, runtime, build, or sample behavior changed. |
| Run docs-only validation | Complete | `git diff --check` passed; edited Markdown conflict-marker scan found no matches. The documented `rg` command was unavailable in this environment, so the dedicated content search tool was used for the marker scan. |
| Commit plan handoff | Complete | Local task-branch commit is required by repo workflow; final response records the commit hash. |
| Run max-confidence review | Complete | Four read-only investigate lanes reviewed UX/accessibility, Avalonia layout architecture, hidden state coupling, and validation/proof quality. |
| Synthesize max-confidence findings | Complete | Plan now records no human-needed decisions, no planning blockers, pending-state defaults, measured-fit defaults, focus-order proof, and stronger compact/wide regression expectations. |

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Exact screenshot pixel confirmation | Pixel-perfect match at the user's local theme/window width | Manual screenshot or operator-run app smoke | Headless tests can prove geometry but not exact local pixels | Use headless geometry tests; run manual smoke only if requested | Not requested | Non-blocking for plan; optional for implementation | Implement with tests later, then request/manual-run only if exact pixel proof is needed. |
| Implementation authorization | Actual UI behavior change | User approval or follow-up request to implement | Current user explicitly requested planning only | Stop after committing the Markdown plan | User said `do not implement` | Blocked for implementation, clear for plan-only handoff | Wait for a follow-up implementation request. |
