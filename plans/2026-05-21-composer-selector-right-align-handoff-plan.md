# Composer Selector Right-Alignment Handoff Plan

Date: 2026-05-21

Status: New implementation lane supersedes the prior clean-gutter/Attach-own-row rule with the requested two-column folded footer. Product/test/docs edits are in the task worktree; final validation evidence is recorded for local task-branch handoff. The handoff lane is authorized to create the local task-branch commit only; push, merge, rebase, amend, GUI launch, and cleanup remain out of scope.

## User Request

After the two-stage compact composer selector change, the user saw an intermediate-width state where the second composer line exists but the selector group is not visually right-aligned enough:

- Attach icon is on the left of the secondary row.
- Primary agent (`build`) appears near the left/middle.
- Model/run-target selector appears on the right.

The earlier user expectation was right alignment of the Agent + Model selector group once the secondary composer line exists. The later user clarification below supersedes this plan's previous clean-gutter and Attach-own-row guidance.

## Supersession Record

New implementation request on 2026-05-21:

- Once Send/Stop are folded up beside the prompt, the lower composer area is a simple two-column layout.
- Left column: Attach icon.
- Right column: Agent + Model/RunTarget selector group.
- Right column lays out horizontally when Agent + Model fit; otherwise it lays out vertically, right-aligned.
- Attach stays on the same top line as the Agent selector in folded state.
- The prior clean-gutter/Attach-own-row rule is superseded and must not remain as a special state.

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

## Desired Behavior For Current Implementation

Implement the compact secondary-row policy as a shared two-column state:

1. **Primary rail compact stage:** Send/Stop fold up beside the prompt.
2. **Folded footer stage:** The lower composer area has a left Attach column and a right selector column.
3. **Selector horizontal stage:** If Agent + Model/RunTarget fit inside the right selector column, keep them together and right-aligned as a horizontal group.
4. **Selector vertical stage:** If Agent + Model/RunTarget do not fit inside the right selector column, stack them vertically in order and right-align each selector row.

The Attach icon remains in the left column on the Agent selector's first row in folded state. There is no special clean-gutter state and no state where Attach moves to its own row above Agent.

## Recommended Implementation Steps

1. In `ComposerPromptLayoutPanel`, compute one compact secondary two-column layout shared by measurement and arrangement.
2. The helper decides only the right selector column geometry and whether Agent + RunTarget fit horizontally inside that column.
3. Arrange Attach at the left on the first selector row in compact/folded state.
4. Preserve the right edge of the selector group when Agent + RunTarget share a row and when they split into vertical selector rows.
5. Keep wide layout and prompt-hidden pending-interaction layout unchanged.
6. Keep the panel internal; do not add sample-host-specific behavior.

## Acceptance Criteria

- At wide widths, the existing single-row composer action layout remains unchanged.
- At the compact intermediate width, Attach stays on the same row as Agent while Agent + RunTarget remain together on the right when they fit the right column.
- When Agent + RunTarget no longer fit the right selector column, Agent stays on the same row as Attach and RunTarget moves below Agent, with selector right edges matching within test tolerance.
- No Attach-own-row or clean-gutter regression remains in the current folded secondary layout.
- Prompt-hidden pending-interaction layout, child order, automation names, and tab/focus order are not intentionally changed.

## Recommended Test Changes

- Strengthen `ComposerCompactSecondaryActionsKeepAgentAndRunTargetTogetherWhenTheyFit` for the two-column state.
- Replace the Attach-own-row regression with a folded two-column regression where Agent remains on Attach's row and RunTarget wraps below Agent when the right selector column is too narrow.
- Assert that when Agent + RunTarget are together:
   - their vertical centers match;
   - Agent precedes RunTarget with normal `ColumnSpacing` ordering;
   - RunTarget's right edge aligns with `ComposerPromptLayout` or `ComposerActionRow` right edge within tolerance;
   - Attach does not overlap the selector group;
- Keep the existing narrow fallback test and strengthen it so Attach remains on Agent's row while split Agent/RunTarget rows have matching right edges.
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
| Local task-branch commit | Durable normal write handoff | Separate coordinator/handoff lane | The implementation lane was not authorized to commit | Handoff lane performs safety preflight, stages only expected files, and creates the local task-branch commit | Explicitly authorized for current handoff lane | Cleared for local handoff commit | Commit after final safety checks if no blocker appears. |
| Manual UI screenshot validation | Exact visual proof against user's screenshots | Explicit GUI/sample launch authorization or operator screenshot review | Current request forbids GUI/sample app launch and no manual screenshot checkpoint is delegated | Use focused headless geometry tests only in this lane | Not authorized | Blocked for this lane | Coordinator/operator may run manual UI validation separately. |

## Flat Done Ledger

| Done | Evidence |
| --- | --- |
| Captured user screenshot concern. | This plan records the intermediate-width right-alignment issue and desired two-stage/split behavior. |
| Ran read-only xhigh investigation. | Task `session-id-0869` inspected layout code/tests and reported root cause plus next steps. |
| Ran max-confidence review. | Four read-only `investigate` lanes reviewed UX, layout algorithm, tests, and repo boundary; no human decision or blocker was found. |
| Tightened gutter and acceptance guidance. | Plan now rejects `ColumnSpacing`-only as the clean-gutter default and adds deterministic geometry acceptance criteria. |
| Preserved initial plan-only boundary. | Before implementation began, this handoff plan changed only planning guidance and no product code, tests, or runtime behavior. Later ledger rows record the implementation changes. |
| Created compaction-safe repo Markdown handoff. | This file is the durable next-step plan for post-compaction max-confidence or implementation. |
| Superseded the prior clean-gutter/Attach-own-row rule. | This plan now records the user's newer two-column folded footer rule as current for this lane. |
| Implemented internal compact secondary-row state. | `src/OpenCodeAvalonia.Controls/OpenCodeControl.XamlHelpers.cs` now uses one private compact secondary two-column layout calculation shared by measure and arrange. |
| Added focused headless geometry coverage. | `tests/OpenCodeAvalonia.Controls.Tests/OpenCodeControlTests.Composer.cs` now covers Attach aligned with Agent, horizontal Agent + RunTarget when the right column fits, vertical right-aligned Agent + RunTarget when it does not fit, and no Attach-own-row regression. |
| Ran focused validation in this lane. | `dotnet test "tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj" --filter "FullyQualifiedName~ComposerCompactSecondaryActions"` passed: 3 tests. |
| Ran diff whitespace validation in this lane. | `git diff --check` passed. |
| Recorded standalone solution build status. | First `dotnet build OpenCodeAvalonia.sln` failed during sidecar/submodule initialization at `git submodule update --init -- upstream/opencode`; rerun passed with `Build succeeded`, `0 Warning(s)`, `0 Error(s)`, `00:00:03.25`. |
| Recorded full fast-suite validation. | `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` passed: 657 tests. |
| Recorded control rich surface risk validation. | `dotnet test OpenCodeAvalonia.sln --filter "Risk=ControlRichSurface"` passed: 7 matching controls tests; other assemblies had no matching tests. |
| Recorded final validation-lane status. | Only the four expected task files were modified, and `upstream/opencode` was initialized at `6f849bc2...` without tracked status changes. |
| Recorded manual UI validation status. | Manual UI validation was not run because no GUI/sample-app launch authorization was given. |
