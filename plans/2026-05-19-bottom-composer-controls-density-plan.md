# Bottom Composer Controls Density Plan

Date: 2026-05-19

## Status

- Phase: implementation and review pass complete in the assigned task worktree; final validation passed after rerunning the earlier transient runtime test failure.
- Last updated: 2026-05-19.
- Current confidence: High after coordinator inspection, the user-requested three read-only xhigh/investigate planning lanes, and a four-lane max-confidence review pass.
- Next action: create the required local task-branch commit for the implementation handoff.

## Request History And Current Scope

Original request: create a Markdown plan only and do not implement yet.

Follow-up implementation request: implement the accepted bottom-composer density plan in the assigned task worktree, preserve the historical plan-only context, and keep the product diff limited to the accepted controls/tests scope.

The desired UI change is to make all controls in the bottom composer area much tighter. The screenshots call out the bottom row containing `Attach`, agent selection (`build`), run-target/model selection, `Stop`, `Send`, the prompt input surface, and the helper/context row below it. The user specifically referenced the header `Runtime ready` chip as the density target: the bottom controls should feel similarly compact, not padded like standard desktop controls.

The user explicitly requested `3` xhigh agents to figure out the plan before implementation.

## Scope

- Historical plan-only scope covered the reusable `OpenCodeControl` bottom composer surface under `src/OpenCodeAvalonia.Controls`.
- Current follow-up implementation scope is the accepted composer density change under `src/OpenCodeAvalonia.Controls` plus matching controls tests and this plan's implementation evidence.
- Include the composer-owned bottom surfaces:
  - prompt/input surface and its internal padding,
  - `AttachButton`,
  - `AgentPicker`,
  - `RunTargetButton`,
  - `CancelButton` / `Stop`,
  - `SubmitButton` / `Send`,
  - compact right-rail primary actions,
  - helper/context row below the input surface,
  - visible attachment chips, suggestion card rows, and command hint rows when present.
- Keep the change inside control resources/styles/XAML plus matching control tests unless implementation evidence proves a small internal layout-helper change is necessary.
- Preserve existing control names, click handlers, bindings, automation names, focus/tab ordering intent, pending-interaction behavior, prompt expansion, and compact/wide responsive behavior.

## Non-Goals

- No implementation was allowed in the original plan-only task; implementation is now authorized by the follow-up request and recorded below.
- No public API, host-facing density setting, runtime/session, sidecar, provider/account, sample-host, or host-shell behavior changes.
- No global `Button`, global `ComboBox`, or broad selector restyle unless a later implementation proves a target style is composer-only.
- No icon-only replacement for `Attach`, `Send`, or `Stop` in this pass.
- No screenshot-only acceptance gate; visual screenshots can supplement but not replace headless geometry tests.
- No literal reuse of header chip resources for interactive composer controls if that would couple unrelated surfaces.

## Current Evidence

- The compact header reference is `StatusChip`, which uses `OpenCodeControlChipPadding=4,1`, compact header/chip resources, and small header action values such as `OpenCodeControlHeaderActionPadding=4,0` and `OpenCodeControlHeaderActionMinHeight=22`.
- The bottom composer controls live in `ComposerPromptLayoutPanel` in `OpenCodeControl.axaml` and currently include `ComposerTextBox`, `AttachButton`, `AgentPicker`, `RunTargetButton`, `CancelButton`, and `SubmitButton`.
- `Send` and `Stop` already have a first-pass composer-only density style from the prior task: `OpenCodeControlComposerPrimaryActionPadding=10,2`, `OpenCodeControlComposerPrimaryActionMinHeight=28`, and `OpenCodeControlComposerPrimaryActionMinWidth=56` through `Button.composerPrimaryAction`.
- Other bottom controls still use broader density:
  - `AttachButton` still uses the global `Button.ghost` style with `OpenCodeControlGhostButtonPadding=8,4` and min height `28`.
  - `AgentPicker` and `RunTargetButton` use `inlineSelector` values with min height `26`; `AgentPicker` has `Width=96`.
  - `RunTargetButton` content currently allows a `MaxWidth=260`.
  - `ComposerPromptLayoutPanel` uses `OpenCodeControlComposerInnerRowSpacing=8`, `OpenCodeControlToolbarInlineGap=8`, and hard-coded `PrimaryRailSpacing=6`.
  - `ComposerInputSurface` and surrounding composer resources still use broad spacing such as `OpenCodeControlComposerInnerPadding=8`, `OpenCodeControlComposerSpacing=8`, and `OpenCodeControlFooterHelperGap=10`.
  - Attachment chip resources (`OpenCodeControlComposerChipPadding=8,5`, `OpenCodeControlComposerChipGap=8`) remain larger than the target density.
  - Some composer margin resources are defined and tested but may not be wired into the current XAML; implementation should avoid counting unused keys as proof.
- `ComposerPromptLayoutPanel` already owns responsive measurement, wide-vs-compact mode, compact rail equal width, wrapping, and tab order. A density pass should feed it tighter resources first rather than duplicating controls or rewriting layout logic.
- Existing headless tests already cover composer primary action density, prompt one-line expansion, compact rail placement/order/equal width, compact bottom alignment, resize restoration, secondary action wrapping, prompt-hidden wrapping, click semantics, helper-row placement, and representative resource contracts.

## Max-Confidence Review Findings

- Review lanes used: three read-only `investigate` lanes as requested (`session-id-1001`, `session-id-1000`, `session-id-0999`).
- Lens coverage:
  - UX/accessibility/operator density.
  - Avalonia resources/styles/layout integration.
  - Regression proof and validation strategy.
- Human-needed decisions: none.
- True blockers or dangerous ambiguity: none.
- Synthesis:
  - Treat the header `Runtime ready` chip as the visual reference, not as a literal template for every interactive control.
  - Default to tight-but-usable interactive controls around `24px` minimum height rather than the passive chip's exact footprint.
  - Use composer-specific resources/classes and existing localized styles; do not shrink global controls or unrelated surfaces.
  - Tighten padding/gaps first before shrinking text; keep prompt text readable and do not go below roughly `14px` for the prompt.
  - Preserve text labels and automation names.
  - Make the bottom control group consistent as a unit: action controls, prompt surface, helper/context row, attachment chips, suggestion/hint rows, and compact rail spacing.
  - Keep `ComposerPromptLayoutPanel` logic unchanged unless headless tests prove the tighter resources break wrapping or compact rail geometry.

## Additional Max-Confidence Review Findings

- Additional review lanes used after the user's `max confidence` request: four read-only `investigate` lanes (`session-id-0998`, `session-id-0997`, `session-id-0996`, `session-id-0995`).
- Lens coverage:
  - UX/accessibility and screenshot fit.
  - Avalonia resource/style/layout integration.
  - Regression proof and validation quality.
  - Scope/boundary, sequencing, and hidden coupling.
- Human-needed decisions: none.
- True blockers or dangerous ambiguity: none.
- Synthesis updates:
  - Keep the interactive minimum-height target around `24px`; do not force literal passive-chip or `22px` header-action sizing.
  - Treat selector width caps as part of the first implementation pass because the user asked for the whole bottom row to be super tight. Default to `AgentPicker` around `80-84` and the closed run-target affordance around `200-220`, with ellipsis and readable flyout preservation.
  - Make suggestion and command-hint rows explicitly in scope, but use composer-specific row padding/gap resources instead of shrinking shared `OpenCodeControlCommandRowPadding` if that shared resource also affects command palette rows.
  - Resource-back and test the compact primary rail gap; replace the hard-coded `PrimaryRailSpacing="6"` with a composer-specific resource during implementation.
  - Make helper text trimming explicit so the helper row tightens without pushing `ContextSizeTextBlock` offscreen.
  - Resource-back and tighten the closed run-target trigger's internal chevron gap rather than leaving its `ColumnSpacing="6"` hard-coded.
  - Prefer a composer-specific selector class/resource even though `inlineSelector` is currently composer-local; direct `inlineSelector` tightening is acceptable only after confirming no non-composer use has appeared.
  - Ensure focused validation covers any updated baseline/resource tests, not only tests whose names contain `Composer`.

## Planned Implementation Approach For Later Pass

1. Add composer-local density resources in `OpenCodeControl.Resources.axaml`.
   - Candidate names:
     - `OpenCodeControlComposerActionGap` around `4`.
     - `OpenCodeControlComposerPrimaryRailGap` around `3` or `4`.
     - `OpenCodeControlComposerSecondaryActionPadding` around `4,1` or `5,1`.
     - `OpenCodeControlComposerSecondaryActionMinHeight` around `24`.
     - `OpenCodeControlComposerSecondaryActionFontSize` around `12`.
     - `OpenCodeControlComposerPrimaryActionPadding` reduced from `10,2` toward `6,1` or `4,1`.
     - `OpenCodeControlComposerPrimaryActionMinHeight` reduced from `28` toward `24`.
     - `OpenCodeControlComposerPrimaryActionMinWidth` reduced from `56` toward `44-50`, while preserving equal compact rail widths.
     - `OpenCodeControlComposerSurfacePadding` or equivalent around `4` for the input surface.
     - `OpenCodeControlComposerRootSpacing` / inner spacing around `4`.
     - `OpenCodeControlFooterHelperGap` or a composer-local helper gap around `4-6`.
     - attachment chip padding/gap values closer to `4,1` / `4`.
     - composer-specific suggestion/hint row padding/gap values that do not shrink shared command-palette rows.
     - a closed run-target chevron/content gap around `3-4`.
2. Apply density through local styles/classes.
   - Add a composer-only class for `AttachButton`, for example `composerSecondaryAction`, rather than shrinking all `Button.ghost` controls.
   - Prefer adding a composer-specific selector class/resource for `AgentPicker` and `RunTargetButton`; direct `inlineSelector` tightening remains acceptable only if implementation confirms the class is still composer-only.
   - Keep `Button.composerPrimaryAction` semantic-color-neutral and update only density/alignment resources.
   - Keep `primary`, `danger`, and `ghost` semantic visual intent intact.
3. Wire tighter spacing into the existing composer layout.
   - Change `ComposerPromptLayoutPanel.ColumnSpacing` from the broad toolbar gap to a composer-specific action gap.
   - Change `ComposerPromptLayoutPanel.RowSpacing` from the broader inner row spacing to a tighter composer row gap.
   - Replace the hard-coded `PrimaryRailSpacing="6"` with a resource-backed compact primary rail gap and assert the layout panel reads that resource.
   - Tighten `ComposerInputSurface` padding and root spacing with composer-local resources.
   - Keep prompt expansion behavior and max height unchanged.
4. Decide selector width caps conservatively during implementation.
   - Default first pass: reduce `AgentPicker Width="96"` to roughly `80-84` and run-target max width from `260` to roughly `200-220`, with ellipsis and tests for readable containment.
   - If implementation evidence shows clipping or excessive context loss, back off the closed run-target max width toward `220` before changing any opened flyout layout.
   - Keep the opened run-target flyout readable; tighten only the closed bottom-row affordance unless separate evidence supports flyout changes.
5. Tighten helper/context row without hiding important information.
   - Reduce helper/context row font size to roughly `11` if needed.
   - Reduce row gap and make helper text trimming explicit so context size remains visible on the right.
   - Preserve `ContextSizeTextBlock` automation name and binding.
6. Include transient composer surfaces.
   - Reduce attachment chip padding/gap/remove-button density so visible attachments do not look oversized next to the tightened controls.
   - Tighten suggestion and command-hint row padding with composer-specific resources; do not shrink shared command-palette row padding unless implementation intentionally brings command palette rows into scope.
   - Keep row readability and keyboard target size reasonable.

## Regression Tests For Later Pass

- Add or update headless tests in `tests/OpenCodeAvalonia.Controls.Tests`, primarily `OpenCodeControlTests.Composer.cs` and targeted resource assertions in `OpenCodeControlTests.BaselineLayout.cs`:
  - Wide ready composer footprint: assert `ComposerInputSurface`, `ComposerActionRow`, and `ComposerHelperRow` total height/gaps are below current broad baseline values and derive from the new composer density resources.
  - Bottom action resource application: assert `AttachButton`, `AgentPicker`, `RunTargetButton`, `CancelButton`, and `SubmitButton` use the intended composer-specific padding/min-height/font-size/gap resources.
  - Header-reference sanity: assert bottom controls moved closer to chip/header-action density without requiring literal chip dimensions.
  - Wide order and fit: preserve `Attach` left, agent before run-target, `Stop` before `Send`, with no overlap and no clipping.
  - Compact primary rail: preserve `Send` above `Stop`, equal compact rail width, bottom alignment, and tab order.
  - Narrow secondary wrapping: preserve non-overlap/containment at very narrow widths after tighter gaps and widths.
  - Resize restoration: preserve wide-to-narrow-to-wide behavior.
  - Helper/context row: assert helper row remains below the input/action row, context size remains visible/right-aligned, and helper text trims rather than pushing the context offscreen.
  - Prompt behavior: assert one-line prompt baseline and multiline expansion remain intact.
  - Attachment chips: when attachments are present, assert chip padding/gap/remove target use tightened resources and remain contained.
  - Pending interaction states: assert prompt-hidden approval/question states keep existing visibility and wrapping behavior.
- Avoid brittle exact-pixel assertions where Avalonia templates can vary; use resource equality plus relative bounds/tolerances.

## Validation Plan For Later Implementation Pass

- `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~Composer|FullyQualifiedName~VerticalitySpacingResourcesAreAppliedToRepresentativeSurfaces|FullyQualifiedName~ComposerUsesSingleInputSurfaceWithHelperBelowActionRow"`
- `dotnet test OpenCodeAvalonia.sln --filter "Risk=ControlRichSurface"`
- `dotnet build OpenCodeAvalonia.sln`
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`
- `git diff --check`
- conflict-marker scan over edited `src`, `tests`, and `plans` areas.
- Optional manual/screenshot check: run DebugHost or Zellij SampleHost at the screenshot widths and compare the bottom composer controls against the header `Runtime ready` chip. This is useful for subjective density tuning but should not replace headless geometry proof.

## Acceptance Criteria For Later Implementation

- Bottom composer controls are visibly tighter as a group and closer to the header chip density.
- Interactive controls remain usable and readable; no focusable control is forced to literal passive-chip sizing if that risks clipping or poor target quality.
- `Attach`, agent selector, run-target selector, `Stop`, and `Send` share coherent composer-specific density values.
- Compact `Send`/`Stop` rail remains equal-width, ordered, bottom-aligned, and keyboard reachable.
- Prompt one-line baseline, multiline expansion, pending interactions, attachments, suggestions/hints, helper/context text, and narrow wrapping remain correct.
- No public API, runtime/session, sidecar, sample-only workaround, duplicate controls, or broad global restyling is introduced.
- Tests prove resource application and geometry without relying solely on screenshots.

## Plan-Only Validation Evidence

- passed: `git diff --check` completed with no output.
- passed: conflict-marker scan over `plans/**/*.md` found no unresolved conflict markers.
- not applicable: product build/tests for this plan-only task because no product code, contracts, build files, runtime behavior, or tests are changed.

## Implementation Evidence

- implemented: composer-local density resources/styles/XAML updated in `src/OpenCodeAvalonia.Controls/OpenCodeControl.Resources.axaml`, `src/OpenCodeAvalonia.Controls/OpenCodeControl.Styles.axaml`, and `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml`.
- implemented: `AttachButton` now uses a composer-specific secondary action class; `AgentPicker` and `RunTargetButton` now use composer-specific selector classes; `ComposerPromptLayoutPanel.ColumnSpacing` and `PrimaryRailSpacing` are resource-backed; closed run-target content gap and max width are resource-backed.
- implemented: helper/context row density includes smaller font and explicit helper-text trimming while preserving `ContextSizeTextBlock` binding and automation name.
- implemented: attachment chip, chip remove, composer suggestion row, and command hint density now use composer-specific resources rather than shared command-palette row resources.
- unchanged: `ComposerPromptLayoutPanel` measurement/arrange logic stayed unchanged; headless geometry/resource tests passed with tighter resources.
- tests added/updated: `ComposerBottomControlsUseComposerLocalDensityResources`, `ComposerDensityReducesWideFootprintAndKeepsHelperContextVisible`, `ComposerTransientRowsAndAttachmentChipsUseTightLocalDensity`, and `VerticalitySpacingResourcesAreAppliedToRepresentativeSurfaces`.

## Review Evidence

- accepted: product diff stayed within the current controls/tests/plan scope and did not introduce public API, runtime/session, sidecar, sample-host, or host-shell behavior changes.
- accepted: `ComposerPromptLayoutPanel` logic stayed unchanged; the implementation drives density through composer-local resources, styles, and existing XAML seams.
- resolved: review found stale plan wording that still framed implementation as blocked by the original plan-only request; this handoff update records the historical plan-only scope separately from the authorized implementation scope.
- pending handoff: local task-branch commit is required after final safety checks; no push, merge, rebase, reset, amend, cleanup, worktree deletion, or git-config update is authorized.

## Implementation Validation Evidence

- passed: `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~Composer|FullyQualifiedName~VerticalitySpacingResourcesAreAppliedToRepresentativeSurfaces|FullyQualifiedName~ComposerUsesSingleInputSurfaceWithHelperBelowActionRow"` passed with `38` tests.
- passed: `dotnet test OpenCodeAvalonia.sln --filter "Risk=ControlRichSurface"` passed the matching controls tests with `7` tests; other test assemblies reported no matching tests for that filter.
- passed: `dotnet build OpenCodeAvalonia.sln` passed with `0` warnings and `0` errors; the earlier Zellij SampleHost sidecar ensure failure did not reproduce.
- failed then resolved: initial `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` failed one runtime shared-sidecar test, `CrossWorkspaceManagedSessionsShareOneGlobalStreamButRouteEventsByDirectory`, with `msg_wrong_dir`; exact failed-test rerun passed with `1` test, and the full fast-suite rerun passed.
- passed: final `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` visible totals were Core `15`, Runtime `216`, Controls `190`, DebugHost `20`, ZellijSampleHost `57`, total visible `498` passed, `0` failed.
- passed: `git diff --check` completed with no output.
- passed: anchored conflict-marker scan `^(<<<<<<<|=======|>>>>>>>)` over `*.{cs,axaml,md}` found no files.
- passed: final focused recheck after the last style cleanup, `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~ComposerBottomControlsUseComposerLocalDensityResources|FullyQualifiedName~ComposerDensityReducesWideFootprintAndKeepsHelperContextVisible|FullyQualifiedName~ComposerTransientRowsAndAttachmentChipsUseTightLocalDensity|FullyQualifiedName~VerticalitySpacingResourcesAreAppliedToRepresentativeSurfaces"`, passed with `4` tests; final `git diff --check` and anchored conflict-marker scan also passed.
- passed: final status review had only the expected modified task files and no unexpected untracked files.
- not run: optional manual/screenshot visual review was not run; it remains optional and non-blocking because headless geometry/resource validation covers correctness for this pass.

## Done Ledger

| Item | Status | Evidence |
| --- | --- | --- |
| Inspect target composer seams | Complete | Reviewed `OpenCodeControl.axaml`, `OpenCodeControl.Styles.axaml`, `OpenCodeControl.Resources.axaml`, `ComposerPromptLayoutPanel`, and relevant controls tests. |
| Run 3 xhigh review lanes | Complete | Three read-only investigate lanes reviewed UX/accessibility, Avalonia layout/resources, and validation strategy. |
| Run max-confidence review pass | Complete | Four additional read-only investigate lanes reviewed UX/accessibility, Avalonia integration, validation proof, and scope/coupling. |
| Synthesize max-confidence updates | Complete | Plan now records no human-needed decisions, no blockers, width-cap defaults, suggestion/hint scope, rail-gap resource proof, helper trimming, and focused baseline-test validation coverage. |
| Create plan-only handoff | Complete | This file records scope, evidence, synthesized defaults, implementation approach, tests, validation plan, and acceptance criteria. |
| Link plan from plan index | Complete | `plans/README.md` routes bottom composer controls density work to this plan. |
| Implement UI change | Complete | Composer-local density resources, styles, and XAML are implemented under `src/OpenCodeAvalonia.Controls`; no public API/runtime/sample-host behavior changed. |
| Add/update headless control tests | Complete | Added composer density, footprint/helper, transient row/chip tests and updated representative resource assertions. |
| Run product validation | Complete | Focused composer tests, `Risk=ControlRichSurface`, full solution build, full fast suite rerun, `git diff --check`, and conflict-marker scan passed; the earlier runtime shared-sidecar failure passed on exact rerun and final full fast-suite rerun. |
| Run docs-only validation | Complete | `git diff --check` passed; conflict-marker scan over `plans/**/*.md` found no unresolved conflict markers. |
| Commit original plan-only handoff | Complete | Local task-branch commit records the historical plan-only handoff. |
| Commit implementation handoff | Pending local handoff commit | Final validation and review evidence are recorded; local task-branch commit is pending this handoff step. |

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Implementation authorization | Actual UI behavior change | User request to implement after reviewing this plan | Original request explicitly said “do not implement” | Follow-up implementation request received for assigned worktree only | User approved implementation in this task | Resolved | Create local implementation handoff commit after safety checks. |
| Exact visual density preference | Subjective match to screenshots and `Runtime ready` chip | Optional manual/screenshot review after implementation | Headless tests can prove geometry but not subjective pixel feel | Default to resource-backed tight-but-usable controls and adjust after optional visual review | Not requested beyond supplied screenshots | Non-blocking | Use headless tests for correctness; request/manual-run visual review only if exact pixel tuning is needed. |
| Prior full solution build failure | Broad solution build proof | Rerun full solution build after earlier `OpenCodeAvalonia.SidecarEnsure.dll` exit code `1` in `samples/OpenCodeAvalonia.ZellijSampleHost` | The earlier failure was outside the composer-local implementation diff and needed rerun evidence | Reran full solution build in final validation | Rerun completed | Resolved | No action; final `dotnet build OpenCodeAvalonia.sln` passed with `0` warnings and `0` errors. |
| Prior runtime shared-sidecar fast-suite failure | Broad fast-suite proof | Rerun exact failed test and full fast suite | Initial fast-suite run found `msg_wrong_dir` in one runtime test | Exact rerun plus full fast-suite rerun | Reruns completed | Resolved | No action; exact test rerun passed and final full fast-suite rerun passed. |
