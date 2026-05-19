# Prompt Composer Surface Height And Radius Plan

Date: 2026-05-19

## Status

- Phase: plan-only local handoff prepared; implementation explicitly not started.
- Last updated: 2026-05-19.
- Current confidence: High for the target seams and validation route after source inspection; medium for final subjective pixel feel until a screenshot/manual pass compares against the supplied references.
- Next action: review this plan and authorize implementation if the proposed direction is acceptable.

## User Request

The prompt composer box looks too large. The visible outer bubble and the inner prompt/input bubble should use a much lower corner radius, closer to the top header. The one-line prompt input currently feels like it consumes almost two lines by itself. The whole prompt bubble should be tightened so the ready composer reads as two very compact rows, closer to the current top header density shown in the second reference image.

The user explicitly requested an `.md` plan in the repo and said not to implement.

## Scope

- Plan the reusable `OpenCodeControl` ready-state prompt composer surface under `src/OpenCodeAvalonia.Controls`.
- Target these specific seams:
  - `ComposerInputSurface` outer border radius, padding, and total ready-state height.
  - `ComposerTextBox` one-line height, padding, corner-radius/template chrome, and text readability.
  - `ComposerPromptLayoutPanel` prompt-to-actions row spacing only where needed to make the ready composer feel like two tight rows.
  - Existing composer density tests under `tests/OpenCodeAvalonia.Controls.Tests` that prove the surface and prompt row stay compact.
- Keep the previous bottom-controls density work intact unless the implementation evidence shows one small resource split is needed to avoid coupling ready-prompt spacing to cards/suggestions.

## Non-Goals

- No implementation in this plan-only task.
- No public API, host-facing setting, runtime/session, sidecar, provider/account, sample-host, or host-shell behavior changes.
- No broad global `TextBox`, `Button`, `ComboBox`, or theme restyle.
- No rewrite of `ComposerPromptLayoutPanel` unless later implementation proves resources/styles cannot remove the excess height.
- No icon-only redesign of `Attach`, `Stop`, `Send`, provider/model, or agent controls.
- No claim of final subjective visual acceptance without a screenshot/manual comparison after implementation.

## Current Evidence

- The ready composer visible surface is `ComposerInputSurface` in `OpenCodeControl.axaml`, currently using `OpenCodeControlComposerInnerPadding=4`, `OpenCodeControlComposerInputBrush`, `OpenCodeControlStrokeSoftBrush`, `BorderThickness=1`, and hard-coded `CornerRadius=16`.
- The prompt input is `TextBox#ComposerTextBox`, currently `FontSize=15`, `Padding=OpenCodeControlComposerTextBoxPadding=4,2`, transparent background, transparent border, and `BorderThickness=0`.
- The base `TextBox` style still defines `CornerRadius=12`; if Avalonia template chrome still affects measurement or visuals for `ComposerTextBox`, the implementation should override it with a composer-local lower radius rather than changing all text boxes.
- `ComposerPromptLayoutPanel` stacks the prompt row above the action row in wide layout and uses `RowSpacing=OpenCodeControlComposerInnerRowSpacing`, currently `4`.
- The action controls are already compact from the prior bottom-composer density pass: `Attach`, selectors, `Stop`, and `Send` are around `24px` minimum height.
- Header density reference values already exist: `OpenCodeControlToolbarCornerRadius=6`, `OpenCodeControlStatusChipCornerRadius=4`, `OpenCodeControlHeaderActionMinHeight=22`, and `OpenCodeControlChipPadding=4,1`.
- Existing tests already assert composer density, prompt one-line expansion, compact rail placement, helper-row placement, and resource application; they can be extended instead of adding screenshot-only proof.

## Planned Implementation Approach For Later Pass

1. Add or reuse composer-local resources for the prompt surface instead of hard-coding values.
   - Candidate resources:
     - `OpenCodeControlComposerSurfaceCornerRadius`: `6` as the default target, matching the top header/card feel rather than the current `16` pill shape.
     - `OpenCodeControlComposerPromptCornerRadius`: `4` to `6` if the text box template still has visible or measurable chrome.
     - `OpenCodeControlComposerSurfacePadding`: `2` or `2,2` for the ready input surface; keep enough inset so focus/selection does not touch the border.
     - `OpenCodeControlComposerPromptRowSpacing`: `2` for prompt-to-action spacing, separate from card/suggestion spacing if changing `OpenCodeControlComposerInnerRowSpacing` would shrink transient cards too much.
     - `OpenCodeControlComposerTextBoxPadding`: reduce toward `3,0` or `2,0` if headless measurement shows the one-line prompt still exceeds a compact row.
2. Apply lower corner radii locally.
   - Replace `ComposerInputSurface CornerRadius="16"` with the new surface-radius resource.
   - Add a `CornerRadius` setter to `TextBox#ComposerTextBox` if the inherited `TextBox` radius remains relevant; otherwise keep the text box visually transparent and document that the outer surface is the only visible bubble.
3. Reduce ready-state height through padding and row spacing before changing font size.
   - Keep prompt text readable; avoid dropping below roughly `14px` unless implementation evidence shows it is necessary and still readable.
   - Prefer `FontSize=14` as the lowest first-pass fallback only if padding/spacing changes do not meet the compact one-line target.
   - Preserve `MaxHeight=180` and multiline expansion behavior.
4. Keep ready-state changes separate from transient composer cards when needed.
   - If `OpenCodeControlComposerInnerPadding` or `OpenCodeControlComposerInnerRowSpacing` is also important for approval/question/share/suggestion cards, introduce ready-prompt-specific resources instead of globally shrinking all inner card spacing.
   - Do not shrink approval/question/share card readability in this pass unless a separate visible card issue is promoted.
5. Avoid layout algorithm churn.
   - Keep `ComposerPromptLayoutPanel` measurement/arrange logic unchanged unless tests prove a hard minimum or template behavior inside the panel is the true height source.
   - If a code change is required, limit it to a narrow measurement fix with headless proof.

## Target Shape

- Outer prompt surface radius: approximately `6`, not a large pill.
- Inner prompt input radius: `4` to `6` if visible; otherwise no visible inner bubble at all.
- One-line prompt row: compact enough to read as one line, roughly `22-26px` measured height depending on Avalonia font metrics.
- Ready prompt surface: prompt row + tight gap + compact action row + thin padding/border, roughly `52-58px` at wide widths before the helper row.
- Visual relationship: closer to the top header density and corner language, while preserving clear focus/selection and readable prompt text.

## Regression Tests For Later Implementation

- Update or add headless tests in `tests/OpenCodeAvalonia.Controls.Tests/OpenCodeControlTests.Composer.cs`:
  - `ComposerPromptSurfaceUsesHeaderLikeCornerRadii`: assert `ComposerInputSurface.CornerRadius` comes from the new composer resource and is no larger than the header toolbar radius target; assert `ComposerTextBox.CornerRadius` is low or the text box remains visually transparent/borderless.
  - `ComposerReadySurfaceFitsTwoTightRows`: measure `ComposerInputSurface`, `ComposerTextBox`, `ComposerActionRow`, and primary/secondary action row bounds at a wide reference width; assert the surface height is below the current loose threshold and equals the expected resource-driven two-row formula within tolerance.
  - `ComposerOneLinePromptDoesNotConsumeTwoRows`: assert one-line `ComposerTextBox` desired/rendered height stays within a compact single-row bound and that placeholder/text does not clip.
  - Keep or update existing prompt expansion tests to prove multiline input still expands and `MaxHeight=180` still constrains tall prompts.
  - Keep compact/narrow tests proving `Send`/`Stop` rail alignment and action wrapping are unchanged.
  - If a ready-prompt-specific row-spacing resource is introduced, assert the layout panel uses it and transient cards keep their intended spacing resources.
- Prefer resource equality plus relative measured bounds over brittle exact screenshots.

## Validation Plan For Later Implementation

- Focused controls proof:
  - `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~ComposerPromptSurface|FullyQualifiedName~ComposerReadySurface|FullyQualifiedName~ComposerOneLinePrompt|FullyQualifiedName~ComposerPromptDefaultsToOneLineAndExpandsInWideLayout|FullyQualifiedName~ComposerCompactRailStaysBottomAlignedWhenPromptExpands"`
- Risk group when ready-state composer layout changes:
  - `dotnet test OpenCodeAvalonia.sln --filter "Risk=ControlRichSurface"`
- Normal code-write validation:
  - `dotnet build OpenCodeAvalonia.sln`
  - `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`
  - `git diff --check`
  - conflict-marker scan over edited `*.cs`, `*.axaml`, and `*.md` files.
- Optional visual proof:
  - Run DebugHost or Zellij SampleHost at the reference screenshot width and compare the composer surface to the top header. This should tune subjective radius/height but not replace headless layout tests.

## Acceptance Criteria For Later Implementation

- The prompt composer outer bubble no longer uses the large rounded `16` radius and visually aligns with the tighter header language.
- The inner prompt/input bubble either has a low radius or no visible bubble chrome; it does not look like a second large rounded surface inside the composer.
- A one-line prompt input measures and reads as one compact line, not nearly two lines.
- The ready composer input surface reads as two tight rows: prompt line plus compact controls.
- `Attach`, agent selector, run-target selector, `Stop`, and `Send` behavior/order remain unchanged.
- Multiline prompt expansion, placeholder visibility, focus behavior, command suggestions, attachments, pending interactions, helper/context row, and compact/narrow wrapping remain correct.
- No public API, runtime/session behavior, sample-only workaround, duplicate controls, or broad global restyling is introduced.

## Plan-Only Validation Evidence

- passed: `git diff --check` completed with no output.
- passed: conflict-marker scan over `plans/**/*.md` found no unresolved conflict markers.
- not applicable: product build/tests for this plan-only task because no product code, contracts, build files, runtime behavior, or tests are changed.

## Done Ledger

| Item | Status | Evidence |
| --- | --- | --- |
| Inspect target composer seams | Complete | Reviewed `OpenCodeControl.axaml`, `OpenCodeControl.Styles.axaml`, `OpenCodeControl.Resources.axaml`, `ComposerPromptLayoutPanel`, and existing composer tests. |
| Create plan-only artifact | Complete | This file records scope, non-goals, target seams, candidate resource strategy, tests, validation, and acceptance criteria. |
| Link plan from plan index | Complete | `plans/README.md` routes prompt composer surface height and radius work to this plan. |
| Implement UI change | Not started | Explicitly out of scope for the current user request. |
| Add/update headless control tests | Not started | Planned for later implementation authorization only. |
| Run plan-only validation | Complete | `git diff --check` passed and conflict-marker scan over `plans/**/*.md` found no unresolved conflict markers. |
| Commit plan-only handoff | Complete | Included in the local task-branch commit created for this plan-only handoff. |

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Implementation authorization | Actual UI behavior change | User approval to implement after reviewing the plan | Current request explicitly says “do not implement” | Plan-only handoff with candidate values and tests | User has not authorized implementation in this task | Blocked by scope | Wait for implementation request before editing `src/` or tests. |
| Exact subjective screenshot match | Final visual tuning against supplied images | Optional manual/screenshot review after implementation | Headless tests prove geometry but not subjective pixel preference | Use header-like default radii and tight resource-backed height targets, then tune after screenshot/manual review if needed | Screenshots supplied as directional references only | Non-blocking for plan | Record optional visual proof during implementation if requested. |
