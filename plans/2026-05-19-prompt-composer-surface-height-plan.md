# Prompt Composer Surface Height And Radius Plan

Date: 2026-05-19

## Status

- Phase: implementation applied in the assigned task worktree; local task-branch handoff commit recorded by this commit.
- Last updated: 2026-05-19.
- Current confidence: High after resource/style/XAML implementation, focused headless composer layout proof, and review hardening; medium for final subjective pixel feel until a screenshot/manual pass compares against the supplied references.
- Next action: coordinator review and any authorized merge/push closeout.

## User Request

The prompt composer box looks too large. The visible outer bubble and the inner prompt/input bubble should use a much lower corner radius, closer to the top header. The one-line prompt input currently feels like it consumes almost two lines by itself. The whole prompt bubble should be tightened so the ready composer reads as two very compact rows, closer to the current top header density shown in the second reference image.

The user initially requested an `.md` plan in the repo and said not to implement. A later implementation request authorized applying the accepted max-confidence defaults in the existing task worktree without committing.

## Scope

- Plan and implement the reusable `OpenCodeControl` ready-state prompt composer surface under `src/OpenCodeAvalonia.Controls`.
- Target these specific seams:
  - `ComposerInputSurface` outer border radius, padding, and total ready-state height.
  - `ComposerTextBox` one-line height, padding, corner-radius/template chrome, and text readability.
  - `ComposerPromptLayoutPanel` prompt-to-actions row spacing only where needed to make the ready composer feel like two tight rows.
  - Existing composer density tests under `tests/OpenCodeAvalonia.Controls.Tests` that prove the surface and prompt row stay compact.
- Keep the previous bottom-controls density work intact unless the implementation evidence shows one small resource split is needed to avoid coupling ready-prompt spacing to cards/suggestions.

## Non-Goals

- No commit, push, merge, protected-root edit, public API change, runtime/session change, or sample-host change in this implementation lane.
- No public API, host-facing setting, runtime/session, sidecar, provider/account, sample-host, or host-shell behavior changes.
- No broad global `TextBox`, `Button`, `ComboBox`, or theme restyle.
- No rewrite of `ComposerPromptLayoutPanel` unless implementation evidence proves resources/styles cannot remove the excess height.
- No icon-only redesign of `Attach`, `Stop`, `Send`, provider/model, or agent controls.
- No claim of final subjective visual acceptance without a screenshot/manual comparison after implementation.

## Pre-Implementation Evidence

This section is preserved from the original plan-only record to show why the implementation targeted these seams.

- The ready composer visible surface is `ComposerInputSurface` in `OpenCodeControl.axaml`, currently using `OpenCodeControlComposerInnerPadding=4`, `OpenCodeControlComposerInputBrush`, `OpenCodeControlStrokeSoftBrush`, `BorderThickness=1`, and hard-coded `CornerRadius=16`.
- The prompt input is `TextBox#ComposerTextBox`, currently `FontSize=15`, `Padding=OpenCodeControlComposerTextBoxPadding=4,2`, transparent background, transparent border, and `BorderThickness=0`.
- The base `TextBox` style still defines `CornerRadius=12`; if Avalonia template chrome still affects measurement or visuals for `ComposerTextBox`, the implementation should override it with a composer-local lower radius rather than changing all text boxes.
- `ComposerPromptLayoutPanel` stacks the prompt row above the action row in wide layout and uses `RowSpacing=OpenCodeControlComposerInnerRowSpacing`, currently `4`.
- The action controls are already compact from the prior bottom-composer density pass: `Attach`, selectors, `Stop`, and `Send` are around `24px` minimum height.
- Header density reference values already exist: `OpenCodeControlToolbarCornerRadius=6`, `OpenCodeControlStatusChipCornerRadius=4`, `OpenCodeControlHeaderActionMinHeight=22`, and `OpenCodeControlChipPadding=4,1`.
- Existing tests already assert composer density, prompt one-line expansion, compact rail placement, helper-row placement, and resource application; they can be extended instead of adding screenshot-only proof.

## Max-Confidence Review Findings

This section is preserved from the pre-implementation max-confidence review. Later implementation evidence below records the applied result.

- Review lanes used: four read-only `investigate` lanes:
  - UX density/readability: `session-id-0991`.
  - Avalonia resource/style/layout feasibility: `session-id-0990`.
  - Validation proof quality: `session-id-0989`.
  - Scope/coupling/product-boundary review: `session-id-0988`.
- Human-needed decisions: none.
- True blockers or dangerous ambiguity: none.
- Material residual uncertainty: final pixel feel remains subjective and needs optional screenshot/manual comparison after implementation; exact one-line `TextBox` height depends on Avalonia template/font metrics and should be settled by headless measurement during implementation.
- Synthesis:
  - Default the outer composer surface radius to `6` and resource-back it; this is the clearest match to the top header corner language.
  - Prefer no visible inner prompt bubble. Still set `TextBox#ComposerTextBox` to a low local `CornerRadius` such as `4` so inherited base `TextBox` radius cannot resurface through later template/focus changes.
  - Split prompt/action row spacing from shared inner stack spacing by default. `OpenCodeControlComposerInnerRowSpacing` is shared with transient pre-prompt cards/suggestions, so the ready prompt layout should use a prompt-specific row-spacing resource around `2`.
  - Keep `OpenCodeControlComposerInnerRowSpacing` and card padding/radii unchanged unless a later task explicitly promotes transient-card density. The current user complaint is the ready prompt bubble, not approval/question/share card readability.
  - Use a composer surface padding resource around `2`; keep enough inset for focus/selection and do not shrink card-local padding.
  - Keep prompt `FontSize=15` by default. If headless measurement still shows the one-line prompt is too tall, first try a local composer `TextBox` minimum-height override before falling back to `FontSize=14`.
  - Keep action controls at their existing compact `24px` minimum heights; do not shrink interactive buttons/selectors further for this pass.
  - Strengthen tests with numeric measured caps and layout-decomposition assertions, not only qualitative “looks compact” wording.

## Original Planned Implementation Approach

This section is preserved as the historical plan accepted before implementation. The applied implementation evidence below records which planned defaults were actually used.

1. Add or reuse composer-local resources for the prompt surface instead of hard-coding values.
   - Candidate resources:
     - `OpenCodeControlComposerSurfaceCornerRadius`: `6` as the default target, matching the top header/card feel rather than the current `16` pill shape.
     - `OpenCodeControlComposerPromptCornerRadius`: default `4`, even if the text box remains transparent/borderless, to remove inherited `12` radius coupling.
     - `OpenCodeControlComposerSurfacePadding`: `2` or `2,2` for the input surface; keep enough inset so focus/selection does not touch the border.
     - `OpenCodeControlComposerPromptRowSpacing`: `2` for prompt-to-action spacing, separate from card/suggestion spacing so `OpenCodeControlComposerInnerRowSpacing` can remain `4` for transient pre-prompt content.
     - `OpenCodeControlComposerTextBoxPadding`: reduce toward `3,0` first, then `2,0` only if headless measurement shows the one-line prompt still exceeds a compact row.
     - Optional local `ComposerTextBox` minimum-height override if the Avalonia template minimum, not padding, is the true source of excess one-line height.
2. Apply lower corner radii locally.
   - Replace `ComposerInputSurface CornerRadius="16"` with the new surface-radius resource.
   - Add a `CornerRadius` setter to `TextBox#ComposerTextBox` if the inherited `TextBox` radius remains relevant; otherwise keep the text box visually transparent and document that the outer surface is the only visible bubble.
3. Reduce ready-state height through padding and row spacing before changing font size.
   - Keep prompt text readable; keep `FontSize=15` by default.
   - Try local min-height/padding fixes before reducing font size.
   - Prefer `FontSize=14` only as the lowest fallback if padding/spacing/template-minimum changes do not meet the compact one-line target and headless/manual checks show text remains readable.
   - Preserve `MaxHeight=180` and multiline expansion behavior.
4. Keep ready-state changes separate from transient composer cards when needed.
   - Do not change card-local padding/radii or shared `OpenCodeControlComposerInnerRowSpacing` for approval/question/share/suggestion readability in this pass.
   - If implementation needs different ready prompt/action spacing, introduce ready-prompt-specific resources instead of globally shrinking all inner card spacing.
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

## Original Regression Test Plan

This section is preserved as the historical test plan accepted before implementation. The implementation validation evidence below records the tests that were actually updated and run.

- Update or add headless tests in `tests/OpenCodeAvalonia.Controls.Tests/OpenCodeControlTests.Composer.cs`:
  - `ComposerPromptSurfaceUsesHeaderLikeCornerRadii`: assert `ComposerInputSurface.CornerRadius` comes from the new composer resource and is no larger than the header toolbar radius target; assert `ComposerTextBox.CornerRadius` is low or the text box remains visually transparent/borderless.
  - `ComposerReadySurfaceFitsTwoTightRows`: measure `ComposerInputSurface`, `ComposerTextBox`, `ComposerActionRow`, and primary/secondary action row bounds at a wide reference width; assert the surface height stays around the planned `52-58px` band, or within a small tolerance if font metrics require it, and equals the expected resource-driven two-row formula within tolerance.
  - `ComposerOneLinePromptDoesNotConsumeTwoRows`: assert one-line `ComposerTextBox` desired/rendered height stays within a compact single-row bound around `22-26px`, with tolerance for Avalonia font metrics, and that placeholder/text/caret/selection do not clip.
  - Keep or update existing prompt expansion tests to prove multiline input still expands and `MaxHeight=180` still constrains tall prompts.
  - Keep compact/narrow tests proving `Send`/`Stop` rail alignment and action wrapping are unchanged.
  - If a ready-prompt-specific row-spacing resource is introduced, assert the layout panel uses it and transient cards keep their intended spacing resources.
  - Update existing tests that currently assert `ComposerPromptLayout.RowSpacing == OpenCodeControlComposerInnerRowSpacing` or `ComposerInputSurface.Padding == OpenCodeControlComposerInnerPadding` if those resources are split.
- Prefer resource equality plus relative measured bounds over brittle exact screenshots.

## Original Validation Plan

This section is preserved as the historical validation route accepted before implementation. The implementation validation evidence below records actual command results.

- Focused controls proof:
  - `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~ComposerPromptSurface|FullyQualifiedName~ComposerReadySurface|FullyQualifiedName~ComposerOneLinePrompt|FullyQualifiedName~ComposerPromptDefaultsToOneLineAndExpandsInWideLayout|FullyQualifiedName~ComposerCompactRailStaysBottomAlignedWhenPromptExpands"`
- Existing regression coverage to include in the focused pass when tests are renamed or updated:
  - `ComposerBottomControlsUseComposerLocalDensityResources`
  - `ComposerDensityReducesWideFootprintAndKeepsHelperContextVisible`
  - `ComposerCollapsesEmptyPrePromptSurfaceAbovePrompt`
  - `ComposerVisibleSuggestionsOccupyPrePromptSpaceAbovePrompt`
- Risk group when ready-state composer layout changes:
  - `dotnet test OpenCodeAvalonia.sln --filter "Risk=ControlRichSurface"`
- Normal code-write validation:
  - `dotnet build OpenCodeAvalonia.sln`
  - `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`
  - `git diff --check`
  - conflict-marker scan over edited `*.cs`, `*.axaml`, and `*.md` files.
- Optional visual proof:
  - Run DebugHost or Zellij SampleHost at the reference screenshot width and compare the composer surface to the top header. This should tune subjective radius/height but not replace headless layout tests.

## Acceptance Criteria And Implementation Record

- The prompt composer outer bubble no longer uses the large rounded `16` radius and visually aligns with the tighter header language.
- The inner prompt/input bubble either has a low radius or no visible bubble chrome; it does not look like a second large rounded surface inside the composer.
- A one-line prompt input measures and reads as one compact line, not nearly two lines.
- The ready composer input surface reads as two tight rows: prompt line plus compact controls.
- `Attach`, agent selector, run-target selector, `Stop`, and `Send` behavior/order remain unchanged.
- Multiline prompt expansion, placeholder visibility, focus behavior, command suggestions, attachments, pending interactions, helper/context row, and compact/narrow wrapping remain correct.
- No public API, runtime/session behavior, sample-only workaround, duplicate controls, or broad global restyling is introduced.

## Implementation Evidence

- Implemented with composer-local resources/styles/XAML only; no `OpenCodeControl.XamlHelpers.cs`, public API, runtime/session, sidecar, provider/account, sample-host, or host-shell behavior changes were needed.
- `ComposerInputSurface` now uses `OpenCodeControlComposerSurfacePadding=2` and `OpenCodeControlComposerSurfaceCornerRadius=6` instead of shared inner padding and hard-coded radius `16`.
- `ComposerPromptLayoutPanel.RowSpacing` now uses `OpenCodeControlComposerPromptRowSpacing=2`; `OpenCodeControlComposerInnerRowSpacing=4` remains on the transient-card stack for approval/question/share/suggestion spacing.
- `TextBox#ComposerTextBox` keeps `FontSize=15`, uses local prompt radius `4`, transparent border/background, `Padding=3,0`, local `MinHeight=0`, and `LineHeight=20`.
- The empty prompt excess height came from the Fluent placeholder template part measuring taller than the text presenter; a composer-local placeholder height/max-height cap keeps the empty one-line prompt within the measured single-row target without reducing prompt font size or shrinking action controls.
- Review hardening extended `ComposerOneLinePromptDoesNotConsumeTwoRows` with a short non-empty single-line prompt and live `TextPresenter` bounds assertions so the proof no longer relies only on the empty placeholder state.
- Action controls remain at the existing compact `24px` minimum-height resources; transient card padding/radii were not tightened.

## Plan-Only Validation Evidence

- passed: `git diff --check` completed with no output after the initial plan and again after the max-confidence synthesis update.
- passed: conflict-marker scan over `plans/**/*.md` found no unresolved conflict markers after the initial plan and again after the max-confidence synthesis update.
- not applicable: product build/tests for this plan-only task because no product code, contracts, build files, runtime behavior, or tests are changed.

## Implementation Validation Evidence

- failed then fixed: focused composer layout tests initially showed the one-line `ComposerTextBox` still measuring `33px`; local `MinHeight=0` alone did not affect the Fluent placeholder/template height.
- failed then fixed: adding only line-height proof showed the placeholder template part could still drive a `40px` empty prompt; a composer-local placeholder height/max-height cap fixed the empty prompt measurement while keeping `FontSize=15`.
- passed: `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~ComposerPromptSurface|FullyQualifiedName~ComposerReadySurface|FullyQualifiedName~ComposerOneLinePrompt|FullyQualifiedName~ComposerPromptDefaultsToOneLineAndExpandsInWideLayout|FullyQualifiedName~ComposerCompactRailStaysBottomAlignedWhenPromptExpands|FullyQualifiedName~ComposerBottomControlsUseComposerLocalDensityResources|FullyQualifiedName~ComposerDensityReducesWideFootprintAndKeepsHelperContextVisible|FullyQualifiedName~ComposerCollapsesEmptyPrePromptSurfaceAbovePrompt|FullyQualifiedName~ComposerVisibleSuggestionsOccupyPrePromptSpaceAbovePrompt|FullyQualifiedName~VerticalitySpacingResourcesAreAppliedToRepresentativeSurfaces"` passed with 10 tests.
- passed: `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~ComposerPromptSurface|FullyQualifiedName~ComposerReadySurface|FullyQualifiedName~ComposerOneLinePrompt"` passed with 3 tests after the final test cleanup.
- passed: `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~ComposerOneLinePromptDoesNotConsumeTwoRows"` passed with 1 test after review hardening added the non-empty single-line prompt assertion.
- passed: `dotnet test OpenCodeAvalonia.sln --filter "Risk=ControlRichSurface"` passed the matching Controls tests with 7 tests; other test assemblies reported no matching tests.
- failed: `dotnet build OpenCodeAvalonia.sln` failed in the sample DebugHost sidecar-ensure target after building the dev sidecar and refreshing the Zellij app-local sidecar; no tracked sidecar/artifact changes remained in `git status --short`.
- passed: `dotnet build OpenCodeAvalonia.sln -p:OpenCodeAvaloniaEnsureDevSidecar=false` passed with 0 warnings and 0 errors.
- passed: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -p:OpenCodeAvaloniaEnsureDevSidecar=false` passed 501 tests across Core, Runtime, Controls, DebugHost, and ZellijSampleHost test assemblies.
- passed: `git diff --check` completed with no output.
- passed: conflict-marker scan over edited `*.cs`, `*.axaml`, and `*.md` files found no unresolved conflict markers.

## Done Ledger

| Item | Status | Evidence |
| --- | --- | --- |
| Inspect target composer seams | Complete | Reviewed `OpenCodeControl.axaml`, `OpenCodeControl.Styles.axaml`, `OpenCodeControl.Resources.axaml`, `ComposerPromptLayoutPanel`, and existing composer tests. |
| Create plan-only artifact | Complete | This file records scope, non-goals, target seams, candidate resource strategy, tests, validation, and acceptance criteria. |
| Link plan from plan index | Complete | `plans/README.md` routes prompt composer surface height and radius work to this plan. |
| Run max-confidence review lanes | Complete | Four read-only investigate lanes reviewed UX density, Avalonia feasibility, validation proof, and scope/coupling. |
| Synthesize max-confidence findings | Complete | Plan now records no human-needed decisions, no blockers, resource split defaults, one-line height fallback sequencing, and strengthened proof expectations. |
| Implement UI change | Complete | Composer surface/radius/spacing/text-box changes are applied under `src/OpenCodeAvalonia.Controls` without public API or runtime changes. |
| Add/update headless control tests | Complete | Composer tests now assert resource-backed radii, prompt-specific row spacing, one-line prompt height caps, ready-surface height caps/decomposition, prompt expansion, compact rail behavior, and transient-card spacing preservation. |
| Address review hardening findings | Complete | `ComposerOneLinePromptDoesNotConsumeTwoRows` now reasserts compact non-empty single-line prompt layout and this plan is framed as an implementation record while preserving historical plan/max-confidence sections. |
| Commit implementation handoff | Complete | Included in the local task-branch commit created by this handoff lane. |
| Run plan-only validation | Complete | `git diff --check` passed and conflict-marker scan over `plans/**/*.md` found no unresolved conflict markers. |
| Commit plan-only handoff | Complete | Included in the local task-branch commit created for this plan-only handoff. |
| Commit max-confidence handoff | Complete | Included in the local task-branch commit created for this max-confidence synthesis update. |

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Implementation authorization | Actual UI behavior change | User approval to implement after reviewing the plan | The initial request explicitly said “do not implement” | Later implementation request authorized accepted defaults in the existing task worktree | User authorized implementation in the current task | Clear | Coordinator review and any authorized merge/push closeout remain. |
| Exact subjective screenshot match | Final visual tuning against supplied images | Optional manual/screenshot review after implementation | Headless tests prove geometry but not subjective pixel preference | Use header-like default radii and tight resource-backed height targets, then tune after screenshot/manual review if needed | Screenshots supplied as directional references only | Non-blocking for plan | Record optional visual proof during coordinator review if requested. |
