# Composer Send/Stop Button Density Plan

Date: 2026-05-19

## Status

- Phase: max-confidence plan-only review complete; no product implementation in this task.
- Last updated: 2026-05-19.
- Current confidence: High after four read-only investigate review lanes covering UX/accessibility, Avalonia styling/layout, test proof, and scope/state coupling.
- Next action: wait for an explicit implementation request before changing product XAML, styles, resources, helper layout code, or tests.

## User Request

Create a Markdown plan only. Do not implement yet.

The desired UI change is for the `Send` and `Stop` buttons in both composer views to stop having such large padding around the text. The buttons should be vertically narrow, horizontally consistent, and the two buttons should have the same width when stacked vertically.

The supplied screenshots show:

- A wide/lower-row composer state where `Stop` and `Send` sit horizontally at the right edge.
- A compact/right-rail composer state where `Send` is stacked above `Stop` beside the prompt.

## Scope

- Plan only the reusable `OpenCodeControl` composer primary-action buttons under `src/OpenCodeAvalonia.Controls`.
- Treat “both views” as the current wide lower-row layout and compact vertical rail layout produced by `ComposerPromptLayoutPanel`.
- Preserve existing `SubmitButton`/`CancelButton` names, click handlers, bindings, content, automation names, tab behavior intent, and pending-interaction visibility semantics.
- Add or update controls tests in a later implementation pass to prove both wide and compact geometry.

## Non-Goals

- No implementation in this task.
- No public API, runtime/session, sidecar, provider/account, sample-host, or host-shell behavior changes.
- No global restyling of every `Button` in the control if the density concern is specific to composer `Send`/`Stop` actions.
- No screenshot-only acceptance gate; geometry should be testable headlessly, with manual screenshot review optional.
- No formal accessibility validation pass unless a later task explicitly promotes it; do avoid obviously unusable hit targets.

## Current Evidence

- `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml` defines the two target controls:
  - `CancelButton` with `Content="Stop"`, `Classes="danger"`, `Click="OnCancelClick"`, `IsEnabled="{Binding CanCancel}"`, and automation name `Stop current run`.
  - `SubmitButton` with `Content="Send"`, `Classes="primary"`, `Click="OnSubmitClick"`, `IsVisible="{Binding HasNoPendingInteraction}"`, and automation name `Submit prompt`.
- `src/OpenCodeAvalonia.Controls/OpenCodeControl.Styles.axaml` applies the global `Button` style to both target controls, including `Padding="{DynamicResource OpenCodeControlButtonPadding}"` and `MinHeight="{DynamicResource OpenCodeControlButtonMinHeight}"`.
- `src/OpenCodeAvalonia.Controls/OpenCodeControl.Resources.axaml` currently sets `OpenCodeControlButtonPadding` to `12,7` and `OpenCodeControlButtonMinHeight` to `34`, which explains the visually tall buttons.
- `ComposerPromptLayoutPanel` already uses the max visible width of `SubmitButton` and `CancelButton` as the compact rail width and arranges both stacked buttons with that width. A later implementation should still add tests because style changes can expose measurement/disabled-state differences.
- Existing controls tests already find `SubmitButton`/`CancelButton` and include composer layout and `ControlRichSurface` coverage; implementation should extend them instead of creating screenshot-only proof.

## Desired Behavior

- Wide/lower-row layout:
  - `Stop` and `Send` remain in the existing right-side action order when the composer has enough width.
  - Both buttons use the same dedicated vertical padding/min-height treatment so they look equally narrow despite different button classes.
  - Horizontal padding is consistent enough that neither label appears to float inside an oversized pill.
- Compact/right-rail layout:
  - `Send` remains stacked above `Stop`.
  - The two stacked buttons have equal arranged width.
  - Disabled/enabled state differences must not change the arranged width.
  - The compact rail remains bottom-aligned with the prompt as already intended by the responsive layout.
- All states:
  - Click, Enter-to-send, cancellation, pending approval/question/review behavior, visibility, enabled state, and automation names remain unchanged.
  - Existing non-composer buttons keep their current density unless the implementation finds a direct reusable-control reason to change them.

## Implementation Approach For Later Pass

1. Add a composer-specific primary-action style rather than changing the global `Button` style.
   - Preferred XAML shape: add a class such as `composerPrimaryAction` to both `CancelButton` and `SubmitButton`.
   - Keep existing semantic classes: `Classes="danger composerPrimaryAction"` for `Stop` and `Classes="primary composerPrimaryAction"` for `Send`.
   - Add a style selector such as `Button.composerPrimaryAction` in `OpenCodeControl.Styles.axaml`.
2. Add dedicated resource keys in `OpenCodeControl.Resources.axaml`.
   - Candidate starting point: `OpenCodeControlComposerPrimaryActionPadding` around `10,2` or `10,3`.
   - Candidate starting point: `OpenCodeControlComposerPrimaryActionMinHeight` around `28` or another value proven by headless layout to be visibly narrower without clipping text.
   - Candidate starting point: `OpenCodeControlComposerPrimaryActionMinWidth` around `52` or `56` so semantic differences such as `Send` using `SemiBold` do not create avoidable width drift.
   - Keep values resource-backed so future theme/density tuning stays local to the control.
3. Preserve color/state styling.
   - Let existing `Button.primary`, `Button.primary:pointerover`, and `Button.danger` colors continue to own semantic color treatment.
   - The new composer action style should only own density/alignment values: padding, min-height, min-width, and content alignment.
   - Do not change corner radius initially; add a composer-specific radius only if later visual review shows the current radius looks oversized after height reduction.
4. Confirm whether code changes are needed in `ComposerPromptLayoutPanel`.
   - First preference: no panel logic change if equal stacked width remains guaranteed by the existing `GetPrimaryRailWidth` and `ArrangePrimaryRail` behavior.
   - If tests reveal unequal compact widths, fix the existing rail measurement/arrangement in the panel rather than duplicating buttons or adding host-level workarounds.
5. Keep implementation small.
   - Do not add new public properties or host settings.
   - Do not duplicate `SubmitButton` or `CancelButton`.
   - Do not touch sample-host layout unless a later screenshot-only manual smoke task needs a host-level reproduction harness.

## Regression Tests For Later Pass

- Add focused headless tests under `tests/OpenCodeAvalonia.Controls.Tests`, preferably in the existing composer or baseline layout coverage:
  - Wide button density: at a wide width, assert `SubmitButton` and `CancelButton` actual heights are below the old 34px minimum or equal the new resource-backed min-height within layout tolerance.
  - Wide consistency: assert `SubmitButton` and `CancelButton` have the same actual height and use the same composer action padding/min-width resources; do not require exact equal wide-row actual width unless the final selected values intentionally produce it.
  - Explicit padding proof: assert the new composer action padding is below the current broad `12,7` default and is applied to both target buttons.
  - Compact equal width: at a narrow width that triggers the right rail, assert the arranged left, width, and right edge of `SubmitButton` and `CancelButton` are equal within a small tolerance.
  - Compact ordering: keep/assert `SubmitButton` above `CancelButton`.
  - Compact bottom alignment: keep/assert the stacked rail remains bottom-aligned with the prompt after density changes.
  - State preservation: with cancellation disabled/enabled and blocked-submit states, assert geometry remains stable while both buttons are visible; with pending question/approval states, assert existing visibility semantics are unchanged instead of requiring equal width when `SubmitButton` is hidden.
- Run these tests together with existing composer layout tests so the density change cannot regress the recently added responsive behavior.

## Max-Confidence Review Findings

- Review lanes used: four read-only `investigate` lanes (`session-id-1014`, `session-id-1013`, `session-id-1012`, `session-id-1011`).
- Lens coverage: UX/accessibility/density, Avalonia styling/resource/layout integration, regression proof quality, and scope/state/workflow coupling.
- Human-needed decisions: none.
- True blockers or dangerous ambiguity: none.
- Decided defaults:
  - Keep the change composer-specific; do not change the global `Button` density.
  - Use one existing `SubmitButton` and one existing `CancelButton`; do not duplicate, rename, or reroute handlers/bindings/automation names.
  - Add a density-only class such as `composerPrimaryAction` to both buttons while preserving `primary`/`danger` semantic classes.
  - Add resource-backed defaults around `Padding=10,2`, `MinHeight=28`, and `MinWidth=52` or `56`, then prove the actual rendered values headlessly.
  - Leave `ComposerPromptLayoutPanel` unchanged unless tests prove equal compact rail widths are not preserved by the existing max-width/arrange logic.
  - Treat horizontal consistency in wide layout as shared padding/alignment/min-width resources; compact stacked layout is the hard equal-width requirement.
  - Leave `PrimaryRailSpacing` and corner radius unchanged initially; tune only if later visual review shows a real issue.
  - Keep exact pixel preference as optional manual/screenshot review, not a blocking implementation decision.

## Validation Plan For Later Implementation Pass

- `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~Composer"`
- `dotnet test OpenCodeAvalonia.sln --filter "Risk=ControlRichSurface"`
- `dotnet build OpenCodeAvalonia.sln`
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`
- Optional manual/screenshot check: run DebugHost or the Zellij SampleHost at widths matching the supplied screenshots and verify the buttons look vertically narrow and equal-width in the compact stack.

## Acceptance Criteria For Later Implementation

- `Send` and `Stop` in the wide composer row are visibly narrower vertically than the current `OpenCodeControlButtonPadding=12,7` / `OpenCodeControlButtonMinHeight=34` treatment.
- `Send` and `Stop` use consistent composer-specific horizontal and vertical density values.
- In the compact stacked rail, `Send` and `Stop` have the same arranged width.
- In the wide lower row, `Send` and `Stop` share the same composer-specific padding, min-height, min-width, and content alignment resources.
- Existing submission, cancellation, pending interaction, focus/tab order intent, and automation names remain unchanged.
- Tests prove the wide and compact geometry without relying solely on screenshots.
- No public API, runtime/session, sidecar, or sample-only workaround is introduced.

## Plan-Only Validation Evidence

- passed: `git diff --check` completed with no output.
- passed: conflict-marker scan over `plans/**/*.md` found no unresolved conflict markers.
- not applicable: product build/tests for this plan-only task because no product code, contracts, build files, runtime behavior, or tests are changed.

## Done Ledger

| Item | Status | Evidence |
| --- | --- | --- |
| Inspect target control and style seams | Complete | Reviewed `OpenCodeControl.axaml`, `OpenCodeControl.Styles.axaml`, `OpenCodeControl.Resources.axaml`, and `ComposerPromptLayoutPanel`. |
| Create plan-only handoff | Complete | This file records scope, evidence, implementation approach, tests, validation plan, and acceptance criteria. |
| Link plan from plan index | Complete | `plans/README.md` routes composer Send/Stop button density work to this plan. |
| Run max-confidence review | Complete | Four read-only investigate lanes reviewed UX/accessibility, Avalonia styling/layout, test proof, and scope/state coupling. |
| Synthesize max-confidence findings | Complete | Plan now records no human-needed decisions, no blockers, composer-specific style defaults, resource-backed min-width default, and stronger geometry/state test expectations. |
| Implement UI change | Blocked by user scope | User explicitly requested plan only and no implementation. |
| Run product validation | Not applicable | No product code changes in this task. |
| Run docs-only validation | Complete | `git diff --check` passed; conflict-marker scan over `plans/**/*.md` found no unresolved conflict markers. |
| Commit plan handoff | Complete | Local task-branch commit records this plan-only handoff. |

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Implementation authorization | Actual UI behavior change | User request to implement after reviewing this plan | Current request explicitly says “do not implement” | Plan only; wait for follow-up implementation request | User denied implementation for this task | Blocking implementation, not blocking plan | If approved later, implement the scoped style/resource/test change in a task worktree. |
| Exact pixel preference | Pixel-perfect padding/height choice | User review of the final visual if exact density is subjective | Headless tests can prove geometry but not subjective preference | Start from resource-backed values and adjust after screenshot/manual review if requested | Not requested beyond supplied screenshots | Non-blocking for plan | Use tests for correctness; ask for manual review only if exact pixel tuning is needed. |
