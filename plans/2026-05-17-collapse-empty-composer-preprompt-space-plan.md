# Collapse Empty Composer Pre-Prompt Space Plan

Date: 2026-05-17

## Status

- Phase: implementation lane complete; awaiting coordinator review/handoff.
- Last updated: 2026-05-18.
- Current confidence: High for a local `OpenCodeControl` layout/test change; runtime and public API risk is low; validation should include the controls rich-surface risk group.
- Next action: coordinator review/handoff; optional manual screenshot smoke only if exact desktop pixel confirmation is required.

## User Request

Remove the unused vertical space above the prompt input shown in the supplied screenshot. The space may still exist when it contains visible content, but it should auto-collapse when nothing visible occupies it.

## Scope

- Fix the reusable `OpenCodeControl` composer layout under `src/OpenCodeAvalonia.Controls`.
- Preserve existing visible composer features: attachments, approval/question cards, decision review, share cards, command/file suggestions, command hints, prompt input, and action toolbar.
- Add regression coverage proving the prompt input moves up when the optional pre-prompt area is empty and still leaves room when optional content is visible.
- Do not change public control APIs, runtime/session behavior, prompt submission behavior, or sample-host-only layout.

## Pre-Implementation Evidence

- `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml` places optional composer content above `ComposerTextBox` inside `ComposerInputSurface`.
- `ComposerInputSurface` used a six-row `Grid` with `RowSpacing="{DynamicResource OpenCodeControlComposerInnerRowSpacing}"` before implementation commit `6558615`.
- Rows `0` through `3` host optional content (`ApprovalCard`, `QuestionCard`, `DecisionReviewCard`, share cards, `ComposerSuggestionCard`, and `ComposerCommandHintCard`) while the prompt input starts at row `4`.
- `ComposerAttachmentItems` is above and outside `ComposerInputSurface`, so attachment chips are visible pre-prompt content but not proof that the fixed rows inside the input surface have collapsed.
- Even when optional controls are hidden, the grid row structure/spacing is the likely source of the blank band above the prompt input shown in the screenshot.

## Post-Implementation Evidence

- Implementation commit `6558615` replaced the fixed in-surface optional rows with a visible-child stack in `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml`, and the done ledger below records the corresponding regression coverage and passed validation.

## Desired Behavior

- When no attachment chips, approval/question/decision-review/share cards, suggestions, or command hints are visible, the prompt text box should sit directly under the composer input surface border/padding with no reserved empty band above it.
- When one or more optional items are visible, they should appear above the prompt with the existing visual spacing and styling.
- Pending interaction states must continue to hide the prompt input and attachment chips as they do today.

## Implementation Approach

1. Replace the fixed-row optional/pre-prompt structure in `ComposerInputSurface` with a layout that only measures visible content.
   - Preferred shape: an outer vertical `StackPanel` or equivalent visible-content stack inside `ComposerInputSurface`.
   - Put optional pre-prompt content in a top stack/panel and the prompt/action rows in a separate stable input section.
   - Use `Spacing` only where invisible children do not reserve space; do not leave an always-visible empty top container that reintroduces a spacer gap.
2. Keep cards and pop-up-like suggestion/hint surfaces visually equivalent.
   - Maintain existing names (`ApprovalCard`, `QuestionCard`, `DecisionReviewCard`, `ComposerSuggestionCard`, `ComposerCommandHintCard`, `ComposerTextBox`, `ComposerActionRow`) so code-behind and tests continue to find controls.
   - Avoid adding view-model state solely for layout if XAML visibility and existing code-behind state can drive measurement correctly.
3. Preserve pending-interaction semantics: prompt/send/attachments hide when required, question/approval surfaces remain usable, and Stop remains available.
4. If more than one optional in-surface card is visible, default to stacking the visible cards rather than preserving the current same-row overlap risk.
5. If Avalonia `StackPanel.Spacing` or the selected container still reserves space for invisible children, add a narrow internal converter or layout wrapper only after a failing headless proof demonstrates it is needed.
6. Keep any code-behind changes visual/layout-only. Do not move runtime, prompt parsing, or submission logic.

## Max-Confidence Review Findings

- Review lanes used: 4 read-only `investigate` lanes (`session-id-1057`, `session-id-1056`, `session-id-1055`, `session-id-1054`).
- Lens coverage: UX/product outcome, architecture/Avalonia fit, hidden coupling/sequencing, and validation/proof quality.
- Second review lanes used: 4 read-only `investigate` lanes (`session-id-1045`, `session-id-1044`, `session-id-1043`, `session-id-1042`).
- Second lens coverage: product/UX scope, Avalonia layout architecture, validation/proof quality, and hidden coupling/state sequencing.
- Human-needed decisions: none.
- True blockers or dangerous ambiguity: none.
- Decided defaults:
  - Keep the change control-local and preserve names/automation/focus order rather than introducing new public state.
  - Include `DecisionReviewCard` as affected optional pre-prompt content.
  - Do not rely on attachments as the sole visible-content proof because attachment chips sit outside `ComposerInputSurface`.
  - Use in-surface visible content such as `ComposerSuggestionCard` or `ComposerCommandHintCard` for the visible-content regression.
  - Compare geometry against resolved border thickness plus padding, not a hard-coded top offset.
  - Use stable layout helpers such as `WaitForLayoutAsync`/`GetBoundsRelativeTo` where available.
  - Keep `ComposerActionRow` available during pending interactions so Stop remains visible; do not gate the whole input/action section on `HasNoPendingInteraction`.
  - Treat `Risk=ControlRichSurface` as required validation because the change touches composer layout inside the reusable control.

## Regression Tests

- Add a headless layout test in `tests/OpenCodeAvalonia.Controls.Tests/OpenCodeControlTests.Composer.cs` for the empty composer state:
  - create/show an `OpenCodeControl` with a session that has no pending approval/question/decision-review/share notice, no attachments, and no active suggestions;
  - locate `ComposerInputSurface` and `ComposerTextBox`;
  - wait for layout using existing test helpers;
  - assert the text box top is within the resolved input surface `BorderThickness.Top + Padding.Top` plus a small tolerance, rather than leaving an extra optional-row gap.
- Extend or add an in-surface visible-content case:
  - drive a slash command or `@` mention suggestion, or a command hint if simpler;
  - assert the visible in-surface card is above `ComposerTextBox`, does not overlap it, and pushes the prompt down by visible content;
  - optionally clear the trigger text and assert the empty state collapses again.
- Keep existing composer tests green, especially suggestion placement and toolbar alignment tests.

## Validation Plan

- `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~Composer"`
- `dotnet build OpenCodeAvalonia.sln`
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`
- `dotnet test OpenCodeAvalonia.sln --filter "Risk=ControlRichSurface"`
- Optional/manual when available: run DebugHost or Zellij SampleHost and verify the screenshot scenario no longer shows the empty band above the prompt.

## Acceptance Criteria

- Empty optional composer content reserves no visible blank band above the prompt input.
- Visible optional content still appears above the prompt and preserves usable spacing.
- Prompt submission, attachments, suggestions, approval/question/decision-review cards, and model/agent toolbar behavior are unchanged.
- Regression tests cover both collapsed-empty and visible-content states.
- Product tests/builds are run or any blocker is recorded honestly in this plan.

## Done Ledger

| Item | Status | Evidence |
| --- | --- | --- |
| Create structured fix plan | Complete | This plan records scope, evidence, approach, tests, validation, and acceptance criteria. |
| Link plan from plan index | Complete | `plans/README.md` routes composer empty pre-prompt space work to this plan. |
| Run docs-only validation | Complete | `git diff --check` passed; conflict-marker scan found no Markdown conflict markers. |
| Run max-confidence review | Complete | Four read-only investigate lanes reviewed UX, architecture, hidden coupling, and validation; no human-needed decisions or blockers were found. |
| Synthesize review findings | Complete | Plan now includes `DecisionReviewCard`, in-surface visible-content proof, border/padding geometry, and stable layout-wait defaults. |
| Run second max-confidence review | Complete | Four additional read-only investigate lanes reviewed UX scope, Avalonia layout architecture, proof quality, and hidden coupling; no human-needed decisions or blockers were found. |
| Strengthen validation handoff | Complete | Validation plan now requires solution build and `Risk=ControlRichSurface` for the implementation pass. |
| Implement layout collapse | Complete | `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml` now uses a visible-child stack inside `ComposerInputSurface` so hidden optional pre-prompt content no longer reserves fixed rows or row spacing. |
| Add regression coverage | Complete | `tests/OpenCodeAvalonia.Controls.Tests/OpenCodeControlTests.Composer.cs` covers collapsed empty input-surface geometry and visible in-surface suggestion spacing above `ComposerTextBox`. |
| Run product validation | Complete | `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~Composer"`, `dotnet build OpenCodeAvalonia.sln`, `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`, and `dotnet test OpenCodeAvalonia.sln --filter "Risk=ControlRichSurface"` passed on 2026-05-18. |
| Commit implementation handoff | Complete | Implementation commit `6558615` preserves the completed layout/test/plan state; this follow-up docs-only wording refresh remains uncommitted by request. |

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Exact screenshot pixel proof | Pixel-perfect confirmation in the user's local theme/window size | Manual app run or screenshot from the operator environment | Headless tests can prove geometry but cannot verify the supplied desktop pixels directly | Use headless layout geometry tests; report manual screenshot proof as not run unless requested | Not requested | Non-blocking | Implement and validate with tests, then request/perform manual smoke only if exact pixel confirmation is required. |
| Product implementation | Actual UI behavior change | Follow-up write task to edit `OpenCodeControl.axaml` and tests | Earlier user request asked for a structured Markdown plan, not implementation | Implementation was requested in this lane and completed inside the assigned worktree | Implementation requested | Cleared | Coordinator review/handoff remains. |
