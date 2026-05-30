# Zellij Workspace Tab Interaction Cleanup Plan

Date: 2026-05-29
Status: Review-approved implementation is ready for local task-branch handoff after final automated validation; manual GUI/UI validation was not run by instruction.

## Requested Outcome

Clean up the Zellij SampleHost workspace tabs after the Chrome-inspired tab pass:

- Remove extra separators between workspace tabs in the left/vertical rail. The tab shapes and spacing are enough; the added separator lines are visual noise.
- Stop showing a second/inner hover affordance over the title/select button. Hover should highlight the whole inactive tab surface only, not the words/button inside it.
- Make clicking anywhere on the workspace tab body select that tab, except for the close `X` target.
- Preserve the close `X` as a separate close/hold target that does not accidentally select the tab.
- Preserve keyboard access, context menus, focus restore, and existing workspace menu behavior.

## Scope Boundaries

- Target scope is sample-local Zellij SampleHost behavior/visual polish under `samples/OpenCodeAvalonia.ZellijSampleHost` and matching tests under `tests/OpenCodeAvalonia.ZellijSampleHost.Tests`.
- Do not change reusable `src/` control/runtime/contracts unless implementation proves a real reusable gap. None is expected.
- Do not replace the current hand-built workspace tab strip with `TabControl`.
- Do not introduce nested buttons, sample orchestration, or broad reusable tab abstractions.
- Do not launch interactive UI/app smoke commands from an agent unless explicitly authorized for that exact launch.

## Current Code Evidence

- `samples/OpenCodeAvalonia.ZellijSampleHost/MainWindow.cs` builds workspace tabs in `BuildWorkspaceHeaderItem(...)` with a visual `Border` (`zellijWorkspaceTab`) containing a `Grid` with a select `Button` and a sibling `HoldToCloseButton`.
- Selection currently happens through `selectButton.Click += ...`; the outer `Border` is non-focusable and has no pointer selection handler, so blank tab padding/shoulders may be a dead zone.
- The workspace context menu is currently attached to the select button, so right-click on blank tab surface may not open the same workspace menu.
- `ShouldShowWorkspaceDividerAfter(...)` currently does not check `_workspaceHeadersOnLeft`, so the `zellijWorkspaceDividerAfter` class can be applied in vertical layout.
- `ZellijSampleChrome.Styles.axaml` currently has a vertical divider style for `Border.zellijWorkspaceTab.zellijWorkspaceVerticalTab.zellijWorkspaceDividerAfter` and parent-hover descendant styles that brighten `Button.zellijWorkspaceSelect`, `Button.zellijWorkspaceHoldClose`, and `PathIcon.zellijWorkspaceIcon`.
- `Button.zellijChromeButton:pointerover` also brightens the workspace select button and can create an inner button hover plate unless workspace-specific selectors neutralize it.

## Investigation Lanes

Three read-only `investigate` subagents were used. They were instructed not to mutate files, git state, package state, worktrees, builds, tests, staging, commits, pushes, merges, or cleanup.

| Lane | Task id | Scope | Synthesis |
| --- | --- | --- | --- |
| Avalonia tab hit areas | `session-id-0667` | Composite tab hit target without nested button pitfalls | Keep the current visual `Border` shell with sibling select/close controls. Add a left-primary pointer fallback on the tab shell/background only, ignore close-button sources, focus the select button, then select. Reject nested buttons and `TabControl` rewrite. |
| Tab visual states | `session-id-0666` | No vertical separators and no double/inner hover state | Only add divider classes when headers are horizontal. Remove parent-hover child-brightening selectors and neutralize workspace select button pointer-over/template hover so inactive hover is tab-surface-only. |
| UX/accessibility review | `session-id-0665` | Desktop/browser-like interaction, accessibility, context menu | Whole visible tab should select except close target. Keep select button as keyboard/automation action, keep close as separate focusable control, add context menu to tab body with a separate menu instance, and keep the tab border non-focusable to avoid duplicate keyboard stops. |

## Max-Confidence Review Synthesis

Four additional read-only `investigate` lanes reviewed this plan under the `max-confidence` procedure. No lane mutated files or ran validation.

| Lane | Task id | Scope | Material synthesis |
| --- | --- | --- | --- |
| Hit testing review | `session-id-0659` | Pointer routing, close target exclusion, context menu, focus | Keep the shell pointer fallback, but guard close exclusion by visual ancestry and bounds/slot because disabled close buttons may not be the event source. Explicitly prevent close-target context requests from opening the parent tab menu. Preserve focus visuals when neutralizing hover. |
| Visual states review | `session-id-0658` | Hover selectors, template precedence, stacked-tab overlap | Scope hover neutralizers to workspace-header tabs because stacked pane tabs also use `zellijWorkspaceSelect`. Keep top dividers, remove left dividers, remove parent-hover child brightening, and keep direct close hover stronger/red. |
| Tests/validation review | `session-id-0657` | Headless proof strategy and regression coverage | Use real Avalonia headless pointer input rather than direct `Button.ClickEvent` for whole-tab body and close-target tests. Add shell context-menu ownership/targeting proof and template presenter hover assertions where practical. |
| UX/accessibility review | `session-id-0656` | User outcome, keyboard/menu behavior, human decisions | No human decisions needed. Keep sample-local scope, non-focusable tab shell, keyboard/automation select button, sibling close button, no parent close hover brightening, and explicit close-menu exclusion. |

Max-confidence outcome: no true blockers and no human-needed decisions. The plan is ready for implementation with the tightened defaults below.

## Recommended Implementation Shape

### 1. Keep the current composite structure

Do not restructure into nested buttons. Keep:

- outer `Border.zellijWorkspaceTab` as the visual tab shell and pointer hit fallback,
- inner `Button.zellijWorkspaceSelect` as the keyboard/automation/select action,
- sibling `HoldToCloseButton.zellijWorkspaceHoldClose` as the close action.

Rejected alternatives:

- **Nested whole-tab `Button` containing close button**: creates event routing, focus, and automation ambiguity.
- **`TabControl` rewrite**: too much behavior churn; current code owns workspace lifecycle, context menus, close hold, top/left placement, persistence, and focus restore.
- **Custom templated control**: unnecessary surface area for sample-local polish.
- **Overlay select button behind close button**: viable but more layout/test churn than adding a pointer fallback to the existing visual shell.

### 2. Add whole-tab pointer selection without stealing close clicks

Add a pointer handler to the tab `Border` or its child `Grid` in `BuildWorkspaceHeaderItem(...)`:

- Handle only primary/left `PointerPressed` events.
- Do not register with `handledEventsToo`; child buttons should keep their own input.
- Ignore events whose original/source visual is inside `HoldToCloseButton`.
- Also exclude the close-button visual slot by bounds when possible, because a disabled `HoldToCloseButton` may not become the pointer event source even though the user clicked the visible `X` area.
- Prefer ignoring pointer events that originate from any child `Button`; the shell fallback should cover blank tab surface/padding/shoulders, while select and close buttons keep their own input behavior.
- If the workspace is removal-pending/disabled, do not select.
- Focus the existing select button before `SelectTabById(tabId)` so focus restore works after render.
- Mark the event handled only after the tab shell fallback actually selects.

Suggested helper names:

- `IsPointerFromCloseButton(object? source)` or `HasVisualAncestor<T>(object? source)` near existing focus helpers.
- `SelectWorkspaceFromTabShell(string tabId, Button selectButton)` as a tiny local function inside `BuildWorkspaceHeaderItem(...)` if this stays single-use.

### 3. Add tab-body context menu without reusing the same instance

Keep `selectButton.ContextMenu = CreateWorkspaceContextMenu(tab)` for keyboard/menu key behavior.

Also attach a separate `ContextMenu` instance to the outer tab `Border`:

```csharp
selectButton.ContextMenu = CreateWorkspaceContextMenu(tab);
item.ContextMenu = CreateWorkspaceContextMenu(tab);
```

Do not share a single `ContextMenu` instance between two owners. This lets right-click on blank tab surface open the workspace menu while preserving existing select-button keyboard access.

Default decision: right-click directly on the close `X` should remain a close target area and should not be required to open the tab menu. Implement this exclusion explicitly; do not assume a parent `ContextMenu` on the tab `Border` will skip descendant close-button context requests.

### 4. Remove left/vertical tab separators

Make `ShouldShowWorkspaceDividerAfter(...)` return `false` when `_workspaceHeadersOnLeft` is true, or only call it when rendering horizontal tabs.

Preferred implementation:

```csharp
private bool ShouldShowWorkspaceDividerAfter(int tabIndex)
{
    if (_workspaceHeadersOnLeft)
    {
        return false;
    }

    ...existing horizontal logic...
}
```

Then remove or leave unused the vertical divider style. If left unused, add a test that no vertical tab receives `zellijWorkspaceDividerAfter`; removing the style entirely is cleaner if no other code uses it.

### 5. Remove double/inner hover affordance

The desired hover behavior is: hovering inactive tab surface changes the whole tab background; it should not additionally make the words behave like a separate hoverable button.

Style recommendations:

- Keep `Border.zellijWorkspaceTab.zellijWorkspaceTabInactive:pointerover` as the primary hover background.
- Remove parent-hover descendant brightening for `Button.zellijWorkspaceSelect` and `PathIcon.zellijWorkspaceIcon` if the goal is tab-surface-only hover.
- Remove parent-hover brightening for `Button.zellijWorkspaceHoldClose`; keep direct `X` hover stronger/red because it is a distinct destructive close affordance.
- Scope workspace select hover neutralizers to workspace-header tabs, not every `Button.zellijWorkspaceSelect`, because stacked pane subtabs also use `zellijWorkspaceSelect`.
- Override workspace header select button pointer-over so the generic `Button.zellijChromeButton:pointerover` does not create an inner hover plate:
  - `Button.zellijWorkspaceSelect:pointerover` should set `Foreground`, `Background`, and `BorderBrush` to the non-hover workspace-select values.
  - Active-tab hover should preserve the active foreground rather than dimming to inactive text color.
  - Focused select buttons must still show a visible focus cue while pointer-over is neutralized; do not mask the focus border with a later transparent `BorderBrush` setter.
  - Add a template-part override for Fluent content presenter hover if needed:
    `Button.zellijWorkspaceSelect:pointerover /template/ ContentPresenter#PART_ContentPresenter` with transparent background/border.

Important: Avalonia style order and selector specificity matter. Put workspace-select hover neutralizers after the generic `Button.zellijChromeButton:pointerover` style.

## Acceptance Criteria

- In left/vertical layout, no workspace tab item has `zellijWorkspaceDividerAfter`, and no extra horizontal separator lines appear between vertical tabs.
- In top/horizontal layout, existing inactive-tab divider behavior remains unless separately changed.
- Hovering an inactive workspace tab shows only the tab-level surface hover; the select/title text area does not show a separate hover button affordance.
- Clicking blank tab body/padding/shoulders selects the workspace.
- Clicking the title/select button still selects the workspace and remains keyboard/automation accessible.
- Clicking/holding the close `X` does not first select the inactive workspace as a side effect.
- Clicking the disabled close `X` area, if visible, also does not select the inactive workspace as a side effect.
- Right-clicking blank tab body opens the same workspace menu as right-clicking the select button.
- Right-clicking the close `X` target does not open the tab-body workspace menu unless a later explicit UX decision changes that default.
- `Apps`/`Shift+F10` on the focused select button still opens the workspace menu.
- Tab border remains non-focusable so keyboard users do not get duplicate stops for the same selection action.
- Existing workspace rename/path/default-model/icon/remove/add behavior is preserved.

## Test Plan For Implementation

Update `tests/OpenCodeAvalonia.ZellijSampleHost.Tests/ZellijSampleHostTests.cs`:

- In `WorkspaceHeaderToggleMovesHeadersToLeftRailAndPreservesPaneState`, replace the current vertical inactive-tab expectation from `Contains("zellijWorkspaceDividerAfter")` to `DoesNotContain(...)`, and assert no child `Border` in the left header buttons has the divider class.
- Add a top-mode or left-mode test for whole-tab shell click:
  - find an inactive workspace item `Border`, use Avalonia Headless mouse input at a point inside the tab shell but outside the select and close buttons, and assert `window.ActiveTab.Title` changes.
  - assert focus restores to the target workspace select button.
- Add/keep coverage that close button remains a separate `HoldToCloseButton`, and pointer input on the close target does not select or remove unless a real hold completes.
- Include a disabled-close-target case if practical, because disabled controls may not be the routed event source.
- Add a context-menu assertion for the outer tab shell if context menu is attached there, verifying menu item labels match the select button menu and target the clicked workspace without selecting it.
- Add proof that the outer tab shell menu is a separate `ContextMenu` instance from the select button menu.
- Add proof that the close target does not invoke the parent tab context menu by default.
- Add style/resource assertions where practical:
  - no vertical divider class in left mode,
  - workspace header select pointer-over neutralizer exists indirectly through style behavior if test infrastructure can inspect it reliably,
  - Fluent `PART_ContentPresenter` hover plate remains transparent for workspace header select buttons,
  - stacked pane subtab hover behavior is not unintentionally removed by broad `zellijWorkspaceSelect` selectors.

Validation commands after implementation:

- Focused Zellij tests around compact workspace bar, header placement, context menu, and workspace remove/select behavior.
- Full Zellij SampleHost tests:
  - `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj -m:1`
- Repo fast suite:
  - `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`
- Docs/diff checks:
  - `git diff --check`
  - conflict-marker scan over changed files.

Manual UI validation remains recommended for hover feel, hit target feel, context menu behavior, and close-button separation, but must not be claimed unless an operator runs/accepts it.

## Human Decisions And Defaults

- **Right-click on close `X`**: default is to treat the close `X` as excluded from tab-body selection/menu fallback.
- **Close target size**: default is to keep the current compact `HoldToCloseButton.CompactSize`; increasing it is accessibility-positive but changes density and is not required by this request.
- **Close direct hover color**: default is to keep direct close `X` hover stronger/red, but remove parent tab hover brightening of the close glyph unless implementation/user review prefers the browser-style close glyph brightening.
- **Exact hover colors**: implementation can choose conservative existing colors; final taste remains manual screenshot review.
- **Human decisions after max-confidence review**: none. All implementation choices above have safe conservative defaults.

## Flat Done Ledger

- [x] Created exclusive task worktree `/home/operator/source/repos/worktrees/OpenCodeAvalonia-zellij-tab-interaction-plan` on branch `ai/zellij-tab-interaction-plan`.
- [x] Dispatched three read-only investigate subagents for Avalonia hit areas, tab visual states, and UX/accessibility.
- [x] Ran four additional read-only max-confidence review lanes covering hit testing, visual states, validation, and UX/accessibility.
- [x] Synthesized max-confidence findings into this plan.
- [x] Inspected current workspace tab implementation, styles, and tests.
- [x] Recorded this implementation plan and validation route.
- [x] Implemented sample-local tab shell pointer selection, close-target exclusion, shell context menu, vertical-divider removal, and workspace-header hover neutralization.
- [x] Updated Zellij SampleHost tests for vertical divider removal, whole-tab shell click, close-target exclusion, shell context menu ownership/targeting, separate context menu instances, and practical style assertions.
- [x] Ran focused implementation validation: `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj -m:1 --filter "FullyQualifiedName~WorkspaceTabShellClick|FullyQualifiedName~WorkspaceHeaderSelectHover|FullyQualifiedName~WorkspaceSelectSurfaceContextMenu|FullyQualifiedName~WorkspaceTabShellContextRequest|FullyQualifiedName~WorkspaceHeaderToggleMovesHeadersToLeftRailAndPreservesPaneState|FullyQualifiedName~MainWindowRendersStackedLayoutAsPaneLocalSubTabsWithoutRealSidecar"` passed on 2026-05-29.
- [x] Addressed review changes-requested items: preserved focused workspace select cue while hover is neutralized, fixed shell-click focus-restore assertion so it no longer mutates focus, and added direct headless blank-shell right-click/context-menu proof.
- [x] Ran focused review-fix validation: `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj -m:1 --filter "FullyQualifiedName~WorkspaceTabShellClickSelectsBlankTabSurfaceAndRestoresSelectFocus|FullyQualifiedName~WorkspaceHeaderSelectHoverIsNeutralizedWhileCloseHoverStaysDistinct|FullyQualifiedName~WorkspaceSelectSurfaceContextMenuExposesWorkspaceActionsInOrderWithoutRejectedRows|FullyQualifiedName~WorkspaceTabShellContextRequestExcludesCloseTarget"` passed on 2026-05-29.
- [x] Final review verdict was approve after review changes-requested items were addressed.
- [x] Ran full Zellij SampleHost tests: `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj -m:1` passed on 2026-05-29 with 141 passed.
- [x] Ran repo fast suite: initial `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` failed once in `StartupCleansOnlyStaleSampleOwnedTempFilesUnderLock` with an Avalonia headless thread ownership error after the isolated project had passed; exact failing test rerun passed with 1 passed, then `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` passed on rerun. Treat as transient/unreproduced.
- [x] Ran `git diff --check`; passed on 2026-05-29.
- [x] Ran conflict-marker scan over changed files; passed on 2026-05-29.
- [x] Handoff lane verified final scope/safety checks; the local task-branch commit hash is reported in the handoff response because it cannot be known before commit creation.
- [ ] Manual UI validation has not run.

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Manual visual acceptance | Subjective tab hover and whole-tab hit feel | Operator screenshot/manual UI review | UI launch is not authorized for this implementation task | Used headless structural/pointer/style tests during implementation and report manual UI as not run | Not requested | Pending/not run | Ask for/operator-run visual review after implementation if needed. |
| Exact close hover behavior | Whether parent tab hover should brighten close glyph or only direct close hover should | None needed before implementation | Safe conservative default exists | Default to no parent close brightening; keep direct close hover stronger | Not needed | Defaulted | Implement default unless user redirects. |
| Runtime/sidecar proof | None | None | Not applicable | None | Not needed | Not applicable | No action. |
| Bypasses used | Manual UI proof only | Operator review | User explicitly prohibited GUI/sample app launch | Automated headless tests, diff checks, and review evidence were used; manual UI remains not run | Accepted by prompt scope | Automated validation passed after transient fast-suite rerun; manual UI not run | Create local task-branch handoff commit, then optionally ask for/operator-run visual review later if needed. |
