# Zellij SampleHost Button Density And Composer Stop/Send Visual Plan

## Status

- Phase: implementation-validated-for-local-handoff
- Last updated: 2026-05-31
- Current confidence: high for scope, sequencing, and validation shape; medium for exact visual tuning until a screenshot/manual pass confirms the pixels.
- Next action: local task-branch handoff commit, then coordinator review and manual/screenshot visual review.

## User Request

- Tighten the top-left SampleHost controls: workspace-header placement toggle, `+ Pane`, and Zellij layout selector.
- Make those controls visually closer to the compact Stop/Send composer buttons in `OpenCodeControl`.
- Investigate why Stop and Send appear to have different heights, especially the blurred top/bottom pixels on Stop.
- Do not change the already pixel-perfect composer height.
- Write this plan before implementation.

## Investigation Summary

### Top-left SampleHost controls

- The three controls are created by `BuildWorkspaceControls()` in `samples/OpenCodeAvalonia.ZellijSampleHost/MainWindow.cs`:
  - placement toggle: local `Button` with content `⇄`, `MinHeight = 26`, `Width = 24`, classes `zellijChromeButton zellijWorkspaceAction`;
  - add pane: `_addPaneButton`, content `+ Pane`, `MinHeight = 26`, class `zellijChromeButton`;
  - layout selector: `_layoutSelector`, `MinHeight = 26`, class `zellijChromeCombo`.
- Their sample-local styling is in `samples/OpenCodeAvalonia.ZellijSampleHost/ZellijSampleChrome.Styles.axaml`:
  - `Button.zellijChromeButton` currently uses `Padding="7,2"`, `MinHeight="26"`, and `CornerRadius="5"`.
  - `Button.zellijWorkspaceAction` overrides to `Padding="0"`, `Width="24"`, and `MinWidth="24"`.
  - `ComboBox.zellijChromeCombo` currently uses `Padding="6,0"`, `MinHeight="26"`, and `CornerRadius="5"`.
- The density target is the composer action style in `src/OpenCodeAvalonia.Controls/OpenCodeControl.Resources.axaml` and `OpenCodeControl.Styles.axaml`:
  - `OpenCodeControlComposerPrimaryActionPadding` is `5,0`.
  - `OpenCodeControlComposerPrimaryActionMinHeight` is `20`.
  - Composer primary actions have fixed `Width/MinWidth = 46`, centered content, and compact radius.
- The SampleHost controls should remain sample-local. There is no evidence that this needs a reusable `src/` style contract.

### Stop/Send apparent height mismatch

- Stop and Send are `CancelButton` and `SubmitButton` in `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml`.
- Both use `Classes="ocaChrome ... composerPrimaryAction"`, so both receive the same compact composer padding, min height, width, corner radius, and content alignment.
- Existing control tests already assert they use the same resource values and that enabled wide-layout Stop/Send rendered bounds are equal within tolerance; they do not yet explicitly assert disabled Stop-vs-Send height equality.
- The visible mismatch is therefore unlikely to be a layout height problem. The screenshot shows Stop in its disabled state (`IsEnabled="{Binding CanCancel}"` can be false while Send is enabled), so the blurred top/bottom pixels are likely from disabled-state painting/opacity/template behavior rather than different control bounds.
- Implementation must preserve `OpenCodeControlComposerPrimaryActionMinHeight = 20`; the fix should target disabled-state visual paint if needed, not control height.

## Proposed Implementation Direction

### 1. Tighten only the three requested SampleHost header controls

- Keep `WorkspaceChromeRowHeight = 26` and the current top/left layout structure.
- In `ZellijSampleChrome.Styles.axaml`, reduce the outer/content feel of the three controls without broad global restyling:
  - prefer a narrower class/selector for the control-row `+ Pane` action instead of changing the shared `Button.zellijChromeButton` base style;
  - make the control-row action padding closer to composer density, likely `5,1` or `5,0` after visual check;
  - leave `Button.zellijWorkspaceAction` square at `24px` with zero padding unless visual review shows the glyph itself needs centering adjustment;
  - reduce `ComboBox.zellijChromeCombo` padding from `6,0` toward `4,0` and keep its min height at `26`;
  - avoid changing workspace tab buttons, stacked-pane tab buttons, or add-workspace buttons unless a later explicit scope expansion accepts that visual impact.
- Preserve all automation names, tooltips, command behavior, keyboard behavior, and real `Button`/`ComboBox` semantics.

### 2. Fix Stop disabled-state visual blur without changing height

- First confirm in a focused headless/layout check that Stop and Send still have equal `Bounds.Height` in both enabled and disabled Stop states.
- If the issue reproduces as disabled-state paint, add the narrowest style override for composer primary action disabled visuals, likely scoped to `Button.ocaChrome.danger.composerPrimaryAction:disabled` and/or its template presenter, so the border/background render crisply at the same dimensions.
- Do not change:
  - `OpenCodeControlComposerPrimaryActionMinHeight`;
  - composer primary button width;
  - `ComposerPromptLayoutPanel` placement rules;
  - Send button enabled-state styling.

## Implementation Scope

- Expected files:
  - `samples/OpenCodeAvalonia.ZellijSampleHost/MainWindow.cs`
  - `samples/OpenCodeAvalonia.ZellijSampleHost/ZellijSampleChrome.Styles.axaml`
  - `tests/OpenCodeAvalonia.ZellijSampleHost.Tests/ZellijSampleHostTests.cs`
  - possibly `src/OpenCodeAvalonia.Controls/OpenCodeControl.Styles.axaml`
  - possibly `tests/OpenCodeAvalonia.Controls.Tests/OpenCodeControlTests.Composer.cs`
- Product/runtime contracts are not expected to change.
- No sample orchestration layer.
- No DebugHost, runtime, sidecar, provider/account, persistence/recovery, or final Zellij parity work.

## Validation Plan For Implementation

- Focused SampleHost tests proving the three controls keep the intended classes, dimensions, padding, automation names, and top/left behavior.
- Include regression assertions that non-target `zellijChromeButton` consumers, such as workspace selectors, stacked-pane tabs, and `+ Workspace`, are not unintentionally retuned by the new control-row density styling.
- Focused composer tests proving Stop/Send equal rendered height is preserved, including disabled Stop state if a disabled visual override is added.
- Composer coverage should explicitly check equal bounds for enabled and disabled Stop states before relying on any disabled paint override.
- `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj --filter "FullyQualifiedName~MainWindowUsesCompactWorkspaceBarWithoutLegacyHeaderChrome" -m:1`
- `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~ComposerPrimaryActionsUseCompactDensityResourcesInWideLayout" -m:1`
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` after code changes.
- Manual/screenshot review remains required before claiming the subjective visual issue is fully accepted.

## Acceptance Criteria

- The placement toggle, `+ Pane`, and layout selector look tighter and more intentional, with reduced internal margin compared with the current screenshot.
- Those three controls remain aligned to the existing 26px SampleHost chrome row and preserve current behavior.
- Stop and Send retain the current pixel-perfect composer height.
- Stop no longer appears visually shorter due to disabled-state top/bottom blur, or the implementation records exact evidence if the artifact cannot be removed without changing the approved height.
- No unrelated SampleHost workspace tab behavior or reusable control contract changes are introduced.

## Pitfalls To Avoid

- Do not lower the composer primary action height to chase a visual artifact.
- Do not globally restyle every sample button or ComboBox.
- Do not make the layout selector too short for its text/template content.
- Do not replace semantic controls with text-only visuals.
- Do not claim manual visual acceptance from headless tests alone.

## Max-Confidence Review Lanes

| Lane | Task/session | Scope | Material result |
| --- | --- | --- | --- |
| UX density/accessibility | `session-id-0640` | Visual-density outcome, pointer/keyboard affordance, screenshot acceptance risk | No human decision needed; preserve 26px SampleHost row, tune inner paint only, and manually review top/left/disabled/focus states. |
| Avalonia styling feasibility | `session-id-0639` | Selector scoping, template/disabled-state feasibility, broad style side effects | Recommended a new narrow sample-local scope for the three controls and a `#CancelButton`/class-scoped disabled Stop paint fix only if bounds prove equal. |
| Validation proof quality | `session-id-0638` | Headless-test proof, visual proof limits, acceptance criteria | Recommended actual padding/rendered-bounds assertions, disabled Stop-vs-Send equality coverage, and explicit manual visual acceptance separation. |
| Scope/sequencing/workflow | `session-id-0637` | Product/sample boundary, implementation sequencing, hidden coupling, handoff | Confirmed sample-local boundary; flagged `MainWindow.cs` as expected if adding a targeted class; found no blocker. |

## Max-Confidence Synthesis

- Human decisions: none before implementation. Exact visual acceptance remains an operator/manual screenshot checkpoint after implementation, not a design blocker.
- True blockers: none found.
- Defaulted scope decision: do not change the shared `Button.zellijChromeButton` base padding for this request. It is used by workspace tabs, `+ Workspace`, and stacked-pane tabs, so the safe route is a narrower control-row class/selector for the requested controls.
- Defaulted density decision: preserve SampleHost `WorkspaceChromeRowHeight = 26`; tune internal padding/paint only. Treat composer `5,0`/`20px` density as a visual reference, not as app-level resources or a target row height for SampleHost chrome.
- Defaulted Stop/Send decision: prove equal bounds in enabled and disabled states first. If bounds are equal, treat the issue as disabled paint/template opacity and use the narrowest disabled composer Stop override that preserves disabled affordance.
- Validation gap closed in plan: add explicit disabled Stop-vs-Send equality coverage and non-target SampleHost chrome regression assertions.
- Residual uncertainty: static inspection cannot prove the per-pixel Stop blur source or final visual acceptance; manual/screenshot review remains required before claiming subjective acceptance.

## Done Ledger

| Item | Status | Evidence |
| --- | --- | --- |
| Create task worktree | Complete | `/home/operator/source/repos/worktrees/OpenCodeAvalonia-button-spacing-plan` on `ai/sample-button-spacing-plan`. |
| Inspect SampleHost top-left controls | Complete | Reviewed `MainWindow.cs` `BuildWorkspaceControls()` and `ZellijSampleChrome.Styles.axaml`. |
| Inspect composer Stop/Send styling | Complete | Reviewed `OpenCodeControl.axaml`, `OpenCodeControl.Resources.axaml`, `OpenCodeControl.Styles.axaml`, and composer tests. |
| Create plan-only Markdown artifact | Complete | This file. |
| Commit initial planning handoff | Complete | Commit `cd34fcd` on `ai/sample-button-spacing-plan`. |
| Run max-confidence review | Complete | Four read-only investigate/xhigh lanes: `session-id-0640`, `session-id-0639`, `session-id-0638`, and `session-id-0637`. |
| Record max-confidence synthesis | Complete | Added lane table and synthesis defaults in this file. |
| Docs-only validation | Complete | `git diff --check` passed before and after max-confidence edits; changed Markdown conflict-marker scans passed; targeted stale/scope wording scans found only the explicit final-Zellij exclusion and the validation note naming it. |
| Local max-confidence handoff commit | Complete | This local handoff commit on `ai/sample-button-spacing-plan`; final hash reported in the handoff response. |
| Implement scoped SampleHost density | Complete | Added `zellijWorkspaceControls` on the existing workspace-controls `WrapPanel`, with descendant styles for only its `Button.zellijChromeButton` and `ComboBox.zellijChromeCombo` children. |
| Implement disabled Stop paint override | Complete | Added `Button#CancelButton.ocaChrome.danger.composerPrimaryAction:disabled` and template-presenter overrides that preserve compact dimensions and disabled affordance. |
| Focused implementation validation | Complete | `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj --filter "FullyQualifiedName~MainWindowUsesCompactWorkspaceBarWithoutLegacyHeaderChrome|FullyQualifiedName~Stacked" -m:1` passed: 16/16. `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~ComposerPrimaryActions" -m:1` passed: 3/3. |
| Fast suite attempt | Timed out | `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` timed out at 240s after Core 16/16, Runtime 399/399, Controls 262/262, and DebugHost 25/25 passed; timeout occurred while Zellij SampleHost tests were starting. |
| Validate hydration stabilization | Complete | Reproduced `PaneToolbarDetailUsesCompactGridAndCompactHeaderActions` failing with `ToolbarDetailContent == null`; fixed startup render ordering and reran `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj --filter "FullyQualifiedName~PaneToolbarDetailUsesCompactGridAndCompactHeaderActions|FullyQualifiedName~MainWindowUsesCompactWorkspaceBarWithoutLegacyHeaderChrome|FullyQualifiedName~AddPaneAutoStartFailureDoesNotAdvertiseCenterRetryWithoutRealSidecar|FullyQualifiedName~PaneStartAndResetHandlersSurfaceFailuresAndClearOperationGuard" -m:1`, passed 4/4. |
| Fast suite rerun after stabilization | Complete | `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` passed: Core 16/16, Runtime 399/399, Controls 262/262, DebugHost 25/25, Zellij SampleHost 161/161, LspBroker 13/13. |
| Final validation lane | Complete | Final lane verdict: validated. `git diff --check` passed with no output; `git diff --name-only --diff-filter=U` passed with no unresolved conflict files; changed-text conflict-marker scan passed with no output; targeted Zellij tests passed 19/19; targeted Controls composer tests passed 3/3; `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` passed 876/876. |
| Local implementation handoff commit | Complete | This local implementation handoff commit on `ai/sample-button-spacing-plan`; final hash reported in the handoff response. |

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Final subjective visual acceptance | The request is pixel/appearance-specific | User/operator screenshot review after implementation | Agent is not authorized to launch the Windows UI smoke path by default, and headless tests cannot prove subjective appearance | Use structural/headless tests plus final screenshot/manual review | Not requested for this handoff | Open, non-blocking for local handoff | Coordinator/operator can run screenshot/manual validation if subjective acceptance is required. |
| Stop disabled-state artifact source | Apparent height mismatch may come from theme disabled opacity/template rendering rather than dimensions | None before implementation | Static inspection cannot prove actual per-pixel rendering on the operator's display | Preserved dimensions and added a narrow disabled-state paint override after focused validation supported equal bounds | User explicitly said not to change height | Headless validation complete; subjective visual acceptance remains covered by the row above | No further agent action before local handoff. |

## Initial Planning Validation Evidence

- not applicable: product build/tests for this plan-only pass, because no product/sample code changed.
- passed: `git diff --check` returned no whitespace errors.
- passed: changed Markdown conflict-marker scan returned no matches.
- reviewed: targeted stale/scope wording scan found only the explicit `final Zellij parity` exclusion in this plan; no new implementation claim was added.
- passed after max-confidence update: `git diff --check` returned no whitespace errors.
- passed after max-confidence update: changed Markdown conflict-marker scan returned no matches.
- reviewed after max-confidence update: targeted stale/scope wording scan found only the explicit `final Zellij parity` exclusion and this validation note naming it; no new implementation claim was added.

## Final Handoff Validation Evidence

- passed: `git diff --check` returned no whitespace errors.
- passed: `git diff --name-only --diff-filter=U` returned no unresolved conflict files.
- passed: changed-text conflict-marker scan returned no matches.
- passed: targeted Zellij tests passed, 19 passed, 0 failed, 0 skipped.
- passed: targeted Controls composer tests passed, 3 passed, 0 failed, 0 skipped.
- passed: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` passed, 876 passed, 0 failed, 0 skipped.
- not run: manual UI/screenshot validation, because it was not explicitly authorized.
