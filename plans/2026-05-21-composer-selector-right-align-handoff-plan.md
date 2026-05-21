# Composer Selector Right-Alignment Handoff Plan

Date: 2026-05-21

Status: Implementation lane changed product layout and focused tests; validation passed except manual UI validation was not authorized/run. Pending local task-branch commit; not pushed, merged, or cleaned up.

## User Request

After the two-stage compact composer selector change, the user saw an intermediate-width state where the second composer line exists but the selector group is not visually right-aligned enough:

- Attach icon is on the left of the secondary row.
- Primary agent (`build`) appears near the left/middle.
- Model/run-target selector appears on the right.

The user expectation is: once the secondary composer line exists, the Agent + Model selector group should sit on the right. Agent + Model should remain together while they fit, and when they split both selector rows should remain right-aligned. The user suspected the Attach icon might not be included correctly in the fit/placement math.

## Investigation Record

- Read-only xhigh investigation task: `session-id-0869`.
- Investigation mode: read-only; no files were changed during the investigation.
- Relevant current code:
  - `src/OpenCodeAvalonia.Controls/OpenCodeControl.XamlHelpers.cs`, `ComposerPromptLayoutPanel.ArrangeSecondaryRow(...)` and `GetSecondaryRowHeight(...)`.
  - `tests/OpenCodeAvalonia.Controls.Tests/OpenCodeControlTests.Composer.cs`, compact composer layout tests.

## Max-Confidence Review Record

Review date: 2026-05-21

Read-only `investigate` review lanes used:

| Lane | Task/session | Lens | Material conclusion |
| --- | --- | --- | --- |
| 1 | `session-id-0868` | Product/user outcome, visual intent, UX/accessibility, scope | No human decision needed; keep scope in reusable control; Attach should be distinct from the right-aligned selector group; preserve accessibility semantics. |
| 2 | `session-id-0867` | Avalonia layout algorithm, measure/arrange consistency, hidden coupling | Use one private compact-state decision shared by `GetSecondaryRowHeight(...)` and `ArrangeSecondaryRow(...)`; do not use `ColumnSpacing` alone as the clean gutter. |
| 3 | `session-id-0866` | Testability, acceptance criteria, validation proof quality | Make the visual intent numeric in headless geometry tests; add a regression width where Attach moves to its own row while Agent + RunTarget remain together/right-aligned. |
| 4 | `session-id-0865` | Repo workflow, product boundary, docs/handoff durability | No product-boundary blocker; current gutter wording could be a no-op because current code already uses `ColumnSpacing`. |

Synthesized outcome:

- No human-needed decisions or true blockers were found.
- The previous gutter guidance was too weak. `ColumnSpacing` is already part of the current failing same-row gate and must not be the default clean-gutter threshold by itself.
- The next implementation should use deterministic layout states and tests, with manual screenshot review treated as optional supplemental proof unless explicitly authorized.

## Root-Cause Hypothesis

- The current compact secondary layout does account for Attach in the same-row gate: `attachWidth + attachSpacing + rightWidth <= width`.
- The real gap is that this gate only proves all controls can fit without overlap. It does not enforce a distinct right-aligned selector zone once the compact secondary row exists.
- At intermediate widths, Attach + Agent + Model can all fit, so the current code puts Attach left and starts the Agent + Model group at `width - rightWidth`. Because the selector group itself is wide, the Agent selector can still appear near the left/middle of the row even though the model selector's right edge is on the right.
- Current tests assert order and containment, but they do not assert the screenshot state's visual intent: right-edge alignment of the selector group and a sufficient Attach-to-selector separation when the secondary row appears.

## Desired Behavior For Next Implementation

Implement the compact secondary-row policy as explicit states:

1. **Primary rail compact stage:** Send/Stop fold up beside the prompt.
2. **Selector group same-row stage:** If Agent + Model fit together, keep them together and right-aligned as a group.
3. **Selector split stage:** If Agent + Model no longer fit together, wrap them in order onto separate right-aligned rows.

The Attach icon should remain ordered before the selector group and never overlap it, but it should not cause the selector group to appear as a left/middle cluster in the screenshot state. If Attach plus the right-aligned selector group cannot share a row with a clean visual gutter, put Attach on its own left-aligned row and put Agent + Model together on the next right-aligned row while they fit.

## Recommended Implementation Steps

1. In `ComposerPromptLayoutPanel`, separate these decisions instead of using one all-controls-fit condition:
   - whether Agent + RunTarget fit together on a selector row;
   - whether Attach can share a row with the right-aligned selector group with enough visual separation;
   - whether Agent + RunTarget must wrap separately.
2. Put the state decision in one private helper/local calculation that both `GetSecondaryRowHeight(...)` and `ArrangeSecondaryRow(...)` use, so measure and arrange cannot drift.
3. Preserve the right edge of the selector group whenever Agent + RunTarget share a row. The RunTarget button's right edge should align to the composer/action row's right edge within test tolerance.
4. Use a private minimum Attach-to-selector visual gutter materially larger than the current `ColumnSpacing`-only gate. Default to a small internal 16 DIP threshold unless implementation evidence finds a better existing local spacing value; do not introduce public API or styled properties for this unless a real theming need appears.
5. Keep Agent + RunTarget fit independent from Attach fit. Attach failing the share-row visual-gutter rule should move Attach to its own left-aligned row, not force Agent + RunTarget to split while they still fit together.
6. Keep wide layout and prompt-hidden pending-interaction layout unchanged.
7. Keep the panel internal; do not add sample-host-specific behavior.

## Acceptance Criteria

- At wide widths, the existing single-row composer action layout remains unchanged.
- At the compact intermediate width that currently reproduces the screenshot concern, Attach is left-aligned on its own row if it cannot share a row with a clean gutter, and Agent + RunTarget remain together on the next row with RunTarget's right edge aligned to the composer prompt/action row right edge.
- When Attach and the selector pair share a compact secondary row, the Attach-to-Agent gap is at least the private clean-gutter threshold and the controls do not overlap.
- When Agent + RunTarget no longer fit together, they wrap in order onto separate rows and their right edges match within test tolerance.
- Prompt-hidden pending-interaction layout, child order, automation names, and tab/focus order are not intentionally changed.

## Recommended Test Changes

- Strengthen `ComposerCompactSecondaryActionsKeepAgentAndRunTargetTogetherWhenTheyFit` or add a new regression-width test matching the screenshot state.
- Add a distinct intermediate-width regression where Agent + RunTarget fit together but Attach cannot share the row cleanly; this should assert Attach's row is vertically before the selector row.
- Assert that when Agent + RunTarget are together:
  - their vertical centers match;
  - Agent precedes RunTarget with normal `ColumnSpacing` ordering;
  - RunTarget's right edge aligns with `ComposerPromptLayout` or `ComposerActionRow` right edge within tolerance;
  - Attach does not overlap the selector group;
  - if Attach shares the selector row, the Attach-to-Agent gap is at least the private clean-gutter threshold, not merely the existing 4 DIP `ColumnSpacing`.
- Keep the existing narrow fallback test and strengthen it so split Agent/RunTarget rows have matching right edges.
- Add a contained-height assertion for the lowest arranged compact secondary control so measure/arrange mismatches fail in tests.
- Keep focused tests in `OpenCodeControlTests.Composer`; no sample-host tests are expected for this reusable control layout fix.

## Validation Plan For Implementation

- Focused controls tests for compact composer layout.
- `dotnet build OpenCodeAvalonia.sln` or explicitly record why `dotnet test` build coverage is accepted for the implementation change.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`.
- `dotnet test OpenCodeAvalonia.sln --filter "Risk=ControlRichSurface"`.
- Manual UI screenshot validation is recommended for the exact compact width from the user screenshot, but agents must not launch GUI/sample apps unless explicitly authorized.

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| None | None | None | None | None | Not needed | Clear | Continue |

## Flat Done Ledger

| Done | Evidence |
| --- | --- |
| Captured user screenshot concern. | This plan records the intermediate-width right-alignment issue and desired two-stage/split behavior. |
| Ran read-only xhigh investigation. | Task `session-id-0869` inspected layout code/tests and reported root cause plus next steps. |
| Ran max-confidence review. | Four read-only `investigate` lanes reviewed UX, layout algorithm, tests, and repo boundary; no human decision or blocker was found. |
| Tightened gutter and acceptance guidance. | Plan now rejects `ColumnSpacing`-only as the clean-gutter default and adds deterministic geometry acceptance criteria. |
| Preserved initial plan-only boundary. | Before implementation began, this handoff plan changed only planning guidance and no product code, tests, or runtime behavior. Later ledger rows record the implementation changes. |
| Created compaction-safe repo Markdown handoff. | This file is the durable next-step plan for post-compaction max-confidence or implementation. |
| Implemented internal compact secondary-row state. | `src/OpenCodeAvalonia.Controls/OpenCodeControl.XamlHelpers.cs` now uses one private compact secondary layout calculation with a 16 DIP Attach-to-selector clean gutter. |
| Added focused headless geometry coverage. | `tests/OpenCodeAvalonia.Controls.Tests/OpenCodeControlTests.Composer.cs` now covers clean shared-row gutter, Attach-own-row selector right alignment, split selector right-edge alignment, and compact secondary height containment. |
| Ran focused validation. | `dotnet test "tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj" --filter "FullyQualifiedName~ComposerCompactSecondaryActions"` passed: 3 tests. |
| Ran docs diff validation. | `git diff --check` passed. |
| Ran fast validation. | `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` passed: 649 tests. |
| Ran control-rich-surface risk validation. | `dotnet test OpenCodeAvalonia.sln --filter "Risk=ControlRichSurface"` passed: 7 matching controls tests; other assemblies had no matching tests. |
| Ran build validation. | `dotnet build OpenCodeAvalonia.sln` failed once with `fatal: could not get a repository handle for submodule 'upstream/opencode'`, then rerun passed with `Build succeeded. 0 Warning(s), 0 Error(s), Time Elapsed 00:00:04.29`. |
| Recorded manual UI validation status. | Manual UI validation was not run because no GUI/sample-app launch authorization was given. |
