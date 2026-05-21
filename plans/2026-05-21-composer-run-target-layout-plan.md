# Composer Run Target And Attach Layout Plan

Date: 2026-05-21

Status: Implemented in task worktree; awaiting separate review/handoff commit per user scope.

Supersession Note: The follow-up plan `plans/2026-05-21-composer-two-stage-selector-layout-plan.md` narrows the compact selector split behavior after implementation. Agent and model/run-target selectors now stay on one compact secondary row while they fit, and split into right-aligned rows only when the selector group no longer fits.

## User Request

Plan, but do not implement, these composer footer changes from the screenshot:

1. Replace the plain `v` on the model/run-target drop-down affordance with a normal chevron that matches the app's other drop-down boxes.
2. In the narrow/compact composer layout, keep Attach and Primary Agent on the first secondary row, then place the model/run-target selector on the second secondary row.
3. Make Attach an icon button in all layouts instead of showing the word `Attach`.
4. Format the model summary as `provider · model · variant` using centered middle dots, not `provider/model` or hyphen separators.

## Current Code Facts

- Composer controls live in `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml` around `AttachButton`, `AgentPicker`, and `RunTargetButton`.
- `RunTargetButton` is a styled `Button`, not a `ComboBox`; its current affordance is a literal text `v` in the button content.
- The narrow/wide composer placement is owned by `ComposerPromptLayoutPanel` in `src/OpenCodeAvalonia.Controls/OpenCodeControl.XamlHelpers.cs`.
- Current compact secondary-row logic passes Attach as the left control and Agent/RunTarget as right controls, so very narrow widths can produce Attach alone, then Agent/RunTarget wrapping together.
- Current model summary formatting is centralized in `OpenCodeModelDisplayFormatter.FormatConnectorModelVariant(...)`, which returns slash-separated text such as `OpenAI/GPT-5.5/low`.
- The same formatter also feeds completed terminal assistant footer metadata through `OpenCodeMessageRenderState`, and `docs/reference/control-contract.md` currently documents slash-style `agent - provider/model/variant` footer grammar.
- Existing controls tests already cover composer density, compact wrapping/order, tab order, model filtering, and current slash-formatted run-target summary text.

## Max-Confidence Review Synthesis

- Review lanes used: 4 read-only `investigate` lanes for UX/accessibility, layout feasibility, formatter/tests compatibility, and validation/repo-boundary coverage.
- Review task identifiers: `session-id-0884`, `session-id-0883`, `session-id-0882`, and `session-id-0881`.
- Human-needed decisions: none. The safe default is to treat `provider · model · variant` as the shared connector-display grammar used by both the composer run-target summary and completed-turn metadata footers, while preserving protocol/model identity slash formats.
- True blockers or dangerous ambiguity: none. Visual parity with the native ComboBox chevron remains implementation/manual-review evidence, not a planning blocker.
- Material plan refinements from review:
  - Compact prompt-visible layout should default to Attach + Agent on the first secondary row and RunTarget on the second secondary row whenever compact mode is active; if Attach + Agent cannot fit, fall back to ordered wrapping without overlap.
  - Use local vector/path icons for Attach and the chevron; do not add an icon package. Avoid a pure `Fill` on open chevron path geometry because it can render invisibly.
  - Keep Attach hit target at least as large as the current compact composer affordance and preserve automation name plus tooltip.
  - Update transcript footer tests and `docs/reference/control-contract.md` if the shared formatter changes.
  - Do not broad-replace slash model strings: `OpenCodeModelSelection.ToString()`, runtime protocol parsing, and identity strings should remain slash-based where they are not display grammar.

## Acceptance Criteria

- Run-target selector chevron is visually consistent with other selector/drop-down affordances in this control and no longer appears as a plain lower-case `v`.
- Attach is always icon-only in visible UI, with its automation name and tooltip preserving the file-attach meaning for accessibility/discoverability.
- Wide layout still keeps Attach left and Agent/RunTarget/Stop/Send aligned as before, except Attach uses the icon-sized affordance.
- Compact layout with prompt visible places Attach and Agent on the first secondary row and RunTarget/model on the second secondary row; if Attach and Agent cannot fit together, controls still wrap in order without overlap.
- Keyboard tab order remains logical after layout changes: prompt, primary action rail, Attach, Agent, RunTarget in compact mode; prompt, Attach, Agent, RunTarget, Stop, Send in wide mode.
- Run-target summary text uses ` · ` separators and includes variant only when present: `OpenAI · GPT-5.5 · low`, or `OpenAI · GPT-5.5` without a variant.
- Model-selection flyout behavior remains unchanged: provider/model/variant pickers still commit through the existing session methods and opening/closing the flyout without changes remains a no-op.

## Implementation Plan

1. **Icon-only Attach button**
   - Replace `AttachButton` text content in `OpenCodeControl.axaml` with a small attachment icon element.
   - Prefer a local `PathIcon`/geometry or existing app icon resource if one already exists in the control resource dictionaries; do not add a broad icon framework or public API.
   - Keep `automation:AutomationProperties.Name="Attach prompt file"` and add/retain a tooltip such as `Attach prompt file` so the icon-only button is discoverable.
   - Preserve a practical 24px-class hit target and recheck `OpenCodeControlComposerSecondaryActionPadding`/min width only if the icon clips or creates unintended extra width.

2. **Normal selector chevron for RunTargetButton**
   - Replace the literal `TextBlock Text="v"` in `RunTargetButton` content with a chevron glyph/icon matching the app's selector styling.
   - Keep the chevron as visual-only button content; do not convert the run-target button into a `ComboBox` because it opens a custom flyout with provider/model/variant controls.
   - Use the existing muted foreground resource and keep alignment/spacing driven by `OpenCodeControlComposerRunTargetContentGap`.
   - Prefer a local vector/path chevron; if using an open path, use stroke properties rather than fill-only geometry.

3. **Middle-dot model summary format**
   - Change `OpenCodeModelDisplayFormatter.FormatConnectorModelVariant(...)` to join provider, model, and optional variant with ` · `.
   - Keep existing null/blank behavior and display-name preference intact.
   - Treat completed terminal assistant footers as intentionally affected because they use the same formatter; update `docs/reference/control-contract.md` and visible-text expectations from slash-separated examples to middle-dot examples.
   - Do not change slash-based identity/protocol behavior such as `OpenCodeModelSelection.ToString()` or runtime parsing.

4. **Compact secondary row order**
   - Update `ComposerPromptLayoutPanel` compact secondary-row measurement/arrangement so Attach and Agent are treated as the first compact row pair and RunTarget is measured/arranged as the next row whenever prompt-visible compact mode is active.
   - If Attach and Agent cannot fit together in the available width, preserve ordered wrapping and no-overlap behavior rather than forcing clipping.
   - Keep the wide layout path unchanged except for width differences from icon-only Attach.
   - Keep prompt-hidden pending-interaction layout unchanged unless the same helper change affects it; if touched, prove the existing pending-question wrap tests still pass.
   - Keep the panel internal and avoid adding new public properties unless a testable layout seam is already needed by existing control tests.

5. **Tests**
   - Update `ComposerBottomControlsUseComposerLocalDensityResources`, `ComposerReleaseAffordanceRemainsVisible`, or a nearby composer density/release test to assert Attach is icon-only, keeps `AutomationProperties.Name`, has a tooltip, and still uses the secondary-action density class/resources.
   - Update/add a compact layout test in `OpenCodeControlTests.Composer` for the screenshot-like narrow width: Attach and Agent should share the first secondary row, while RunTarget starts below them without overlap.
   - Extend compact tab-order coverage through Attach, Agent, and RunTarget.
   - Update existing run-target summary assertions in `OpenCodeControlTests.BaselineLayout` to target `RunTargetButton` content directly where possible and expect `OpenAI · GPT-5.5 · low` and related middle-dot strings.
   - Update transcript rendering/projection footer expectations that currently assert slash-formatted model text.
   - Add a focused formatter assertion for provider/model/variant, provider/model with no variant, and null/blank behavior; `OpenCodeModelDisplayFormatter` is internal but available to the controls test assembly.
   - Add a chevron regression assertion that the run-target affordance is no longer a literal visible `TextBlock` with `Text="v"`.

## Validation Plan For Implementation

- Targeted controls validation: run the affected `OpenCodeAvalonia.Controls.Tests` composer/model layout tests after implementation.
- Fast suite validation: run `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` after targeted tests pass.
- Risk-targeted validation: run the exact affected slow rich-surface test or `dotnet test OpenCodeAvalonia.sln --filter "Risk=ControlRichSurface"` if implementation changes visible rich control surfaces covered by that risk group.
- Manual/UI validation: not agent-run by default. If visual proof is required, ask the operator for a manual screenshot/checkpoint instead of launching DebugHost/Zellij UI from the agent.
- Product build/tests are not applicable to this plan-only change until implementation modifies product code.

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| None | None | None | None | None | Not needed | Clear | Continue |

## Flat Done Ledger

| Done | Evidence |
| --- | --- |
| Read repo workflow and docs-only validation instructions. | `AGENTS.md`, `worktree-flow`, and `docs/playbooks/docs-maintenance.md` inspected. |
| Created plan-only task worktree. | Worktree `/home/operator/source/repos/worktrees/OpenCodeAvalonia-input-bar-plan`, branch `ai/input-bar-plan`. |
| Inspected current composer UI implementation. | `OpenCodeControl.axaml`, `OpenCodeControl.Styles.axaml`, `OpenCodeControl.XamlHelpers.cs`, `OpenCodeModelDisplayFormatter.cs`, and existing controls tests inspected. |
| Captured requested implementation scope without editing product code. | This plan records the four requested UI changes and validation expectations. |
| Ran max-confidence read-only review. | Four `investigate` lanes reviewed UX/accessibility, layout feasibility, formatter/test compatibility, and validation/repo-boundary coverage; synthesized findings are recorded above. |
| Implemented icon-only Attach and chevron run-target affordances. | `OpenCodeControl.axaml` now uses local stroked `Path` icons, keeps `Attach prompt file` automation naming, and adds an Attach tooltip. |
| Implemented compact prompt-visible secondary layout order. | `ComposerPromptLayoutPanel` now measures/arranges Attach+Agent before RunTarget with ordered wrapping fallbacks. |
| Implemented shared middle-dot model display grammar. | `OpenCodeModelDisplayFormatter` now renders `provider · model · variant`; run-target and completed-turn footer expectations were updated. |
| Updated contract docs for display grammar. | `docs/reference/control-contract.md` now documents middle-dot run-target/completed-footer display text while preserving provider/model/variant identity wording elsewhere. |
| Updated focused controls tests. | Composer affordance/layout/tab-order tests, run-target/model formatter tests, and transcript footer tests now cover the implemented behavior. |
| Ran targeted controls validation. | `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~ComposerBottomControlsUseComposerLocalDensityResources|FullyQualifiedName~ComposerMovesPrimaryActionsToRightRailWhenNarrow|FullyQualifiedName~ComposerCompactSecondaryActionsWrapWithoutOverlapWhenNarrow|FullyQualifiedName~ComposerCompactSecondaryActionsPreserveOrderWhenAttachAndAgentCannotFit|FullyQualifiedName~ModelDisplayFormatterUsesMiddleDotDisplayGrammar|FullyQualifiedName~ModelSelectorPreservesCurrentLowVariantWhenTargetModelSupportsIt|FullyQualifiedName~RunTargetFlyoutUsesCommittedTargetAndNoOpsOnOpenClose|FullyQualifiedName~CompletedAssistantTurnShowsAgentAndConnectorModelFooter|FullyQualifiedName~CompletedAssistantTurnFooterHandlesMissingFieldsAndExclusions|FullyQualifiedName~TranscriptCollapsesCompletedRuntimeWorkBoundaryToWorkingRow|FullyQualifiedName~TranscriptProjectsOverflowReplayCompactionBoundaryAsArchiveRow"` passed after removing unsupported `StrokeLineJoin` XAML properties. |
| Ran fast suite validation. | `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` passed. |
| Ran risk-targeted validation. | `dotnet test OpenCodeAvalonia.sln --filter "Risk=ControlRichSurface"` failed once in `UserPromptSideActionsStayBesideContentEdge` with Avalonia headless dispatcher ownership during solution-level execution; exact rerun passed, and `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "Risk=ControlRichSurface"` passed. |
| Preserved manual UI boundary. | No DebugHost, Zellij, sample, GUI, or app launch command was run. |

## Current Implementation State

- Product code, controls tests, contract docs, and this active plan were changed in `/home/operator/source/repos/worktrees/OpenCodeAvalonia-input-bar-plan` on branch `ai/input-bar-plan`.
- Work is intentionally uncommitted because the implementation prompt explicitly reserved commit/review/validation handoff for a separate lane.
