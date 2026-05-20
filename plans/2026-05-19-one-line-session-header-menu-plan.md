# One-Line Session Header Menu Plan

Date: 2026-05-19

## Status

- Phase: implementation/test-failure triage lane validated; product, sample, focused tests, docs, and stale-test fixes changed in the assigned task worktree. This lane must not commit, push, merge, or clean up.
- User request: reduce the visible session header to one line: status dot, session name, vertical three-dot menu immediately after the name, and the close `X` at the top right. Move the current extra header content into the vertical three-dot menu in some form.
- Requested review lane: one read-only investigate/xhigh lane reviewed the current implementation and menu approach. Agent session: `session-id-1023`.
- Max-confidence review lanes: four additional read-only investigate/xhigh lanes reviewed UX/accessibility (`session-id-1018`), architecture/contracts (`session-id-1017`), implementation coupling (`session-id-1016`), and validation/proof (`session-id-1015`).
- Current confidence: high for a future implementation using a reusable-control rich flyout, preserved host slots, command-palette reuse, and focused layout/menu tests. The remaining confidence gap is visual/operator acceptance after implementation.

## Target Visual Contract

For the normal Zellij SampleHost pane state, the visible built-in `OpenCodeControl` header should be exactly one compact row:

1. Left-aligned status dot.
2. Session title/name, trimmed when space is tight.
3. Vertical ellipsis button (`⋮`) immediately after the title, still part of the left identity cluster rather than pushed to the right.
4. Existing top-right host action slot, which the Zellij SampleHost fills with the hold-to-close `X` button.

Everything currently adding extra inline/header rows should move into the ellipsis menu/flyout. The normal row should no longer show the runtime status chip, `Commands` button, workspace path/`WS` row, active tool chips, child-session buttons, or task-progress card inline.

## Current Evidence

- `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml` currently renders the header in `ToolbarPanel` with:
  - `HeaderStatusDot` and `HeaderTitleTextBlock` in `HeaderIdentityCluster`.
  - `StatusChip` / `StatusTextBlock` inline after the title.
  - `CommandPaletteButton` inline in the title row.
  - `ToolbarPresenter` as the host action slot; Zellij fills it with the close button.
  - `ToolbarDetailPresenter` as a second row; Zellij fills it with workspace path plus `WS` button.
  - `ToolActivityItems`, `ChildSessionItems`, and `TaskProgressPanel` as optional rows below the title/detail rows.
- `samples/OpenCodeAvalonia.ZellijSampleHost/MainWindow.cs` sets:
  - `pane.Control.ToolbarContent = closeButton` in `BuildPaneControl(...)`.
  - `pane.Control.ToolbarDetailContent = toolbarDetail` in `UpdatePaneToolbarDetail(...)`, containing workspace path text and the sample-owned `WS` workspace switch action.
- `samples/OpenCodeAvalonia.ZellijSampleHost/MainWindow.cs` already has a small vertical-ellipsis plus `ContextMenu` pattern for workspace header items in `BuildWorkspaceHeaderItem(...)` and `CreateWorkspaceContextMenu(...)`.
- `src/OpenCodeAvalonia.Controls/OpenCodeControl.CommandPalette.cs` already owns command palette item construction and execution for focus composer, stop, retry, and runtime actions. The menu should reuse this behavior rather than duplicate action logic.
- `docs/reference/control-contract.md` currently describes `ToolbarContent` as rendered immediately after `Commands` and `ToolbarDetailContent` as rendered under the title/status row. Any implementation that moves those visible placements into a menu must update this contract doc in the same implementation task.

## Product Boundary

In scope for the future implementation:

- Reusable `OpenCodeControl` header layout and overflow/menu behavior under `src/OpenCodeAvalonia.Controls`.
- Zellij SampleHost wiring only where it supplies content to the reusable control slots, such as workspace detail and close action.
- Focused control and sample tests for the new header/menu shape.
- Contract docs describing the changed placement of header actions/details.

Out of scope:

- Runtime, sidecar, provider/account, archive/reopen, recovery, retention, destructive close/delete, final Zellij parity, or sidecar validation changes.
- Creating `samples/OpenCodeAvalonia.SampleOrchestration` or any shared sample orchestration layer.
- Replacing the command palette feature. The ellipsis menu may open or project the command palette actions, but `Ctrl+P` and command-palette behavior should remain intact.
- Changing the public meaning of `HeaderContent` in the first slice. `HeaderContent` is a host-owned optional top content slot; the normal built-in header should be one line when no host explicitly supplies extra top content.

## Recommended Menu Shape

Use a vertical-ellipsis button in the title identity cluster and attach a menu/flyout that can host both simple actions and rich existing content. Prefer an Avalonia `Flyout` or menu-flyout-style surface over a plain `ContextMenu` if rich controls need to be preserved, because the moved content includes existing `ContentPresenter` output, chip lists, and task-progress UI rather than only flat `MenuItem`s.

Recommended visible row structure:

- `ToolbarTitleRow`: two columns, left identity/menu cluster and right host action slot.
- `HeaderIdentityCluster`: status dot, title text, and ellipsis button in that order.
- `ToolbarPresenter`: remains right-aligned for the host primary action; in Zellij this is the hold-to-close `X`.
- Title text should trim before it pushes the ellipsis away from the name or overlaps the close action. The ellipsis adjacency is a hard layout target: a naive star-sized title column can incorrectly pin the ellipsis far from short titles, so implementation should use measured/constrained layout similar to the existing side-action layout pattern or another header-specific equivalent.

Recommended flyout groups:

1. **Session**
   - Status text currently shown by `StatusChip`.
   - Optional title/session metadata if useful.
   - Status should also remain available via status-dot tooltip/automation text so state is not color-only.
2. **Actions**
   - `Command palette...` as the smallest safe first step, opening the existing command palette.
   - Optionally include direct rows for the same currently available command palette actions: `Focus composer`, `Stop current run`, `Retry last turn`, and capability-backed runtime actions. If direct rows are added, refactor command-palette item building/execution so menu and palette share one source of truth.
3. **Workspace**
   - Move Zellij `ToolbarDetailContent` into this area: effective workspace path plus a clearer `Change workspace...` action instead of relying only on the `WS` abbreviation.
   - Keep this host/sample-owned content as content, not reusable runtime policy. In reusable-control code, avoid hard-coding workspace semantics; label the generic section as host/session details or let host-supplied content label itself.
4. **Active tools**
   - Move `ToolActivityItems` chips here when active.
5. **Child sessions**
   - Move current child-session navigation buttons here. Clicking them should still raise `SessionNavigationRequested` through the existing handler path.
6. **Task progress**
   - Move `TaskProgressPanel` / todo chips here when the session exposes read-only task progress.

Empty groups should not render. The menu should remain compact enough for narrow panes but can scroll if all optional groups are visible.

## Proposed Implementation Sequence

1. Inspect current `OpenCodeControl.axaml`, `OpenCodeControl.axaml.cs`, command palette code, control tests, and Zellij tests immediately before editing to account for any newer header changes.
2. Add a header ellipsis button beside `HeaderTitleTextBlock` with automation name `Open session menu` and tooltip `Session details and actions`.
   - Bind status text to status-dot tooltip/automation help text so the closed one-line header is not color-only after the status chip moves into the menu.
   - Make Enter/Space open the menu and Escape/light-dismiss close it through normal Avalonia flyout behavior.
3. Restructure only the header rows needed for the one-line normal state:
   - Remove `StatusChip`, `CommandPaletteButton`, `ToolbarDetailPresenter`, `ToolActivityItems`, `ChildSessionItems`, and `TaskProgressPanel` from the visible inline toolbar rows.
   - Keep status dot, title, ellipsis, and `ToolbarPresenter` visible.
   - Preserve `HeaderContent` as a separate optional host-supplied top row unless a later explicit product decision changes that contract.
4. Create a session overflow flyout/menu surface owned by `OpenCodeControl`:
   - Reuse existing controls/templates where practical, but avoid assigning the same control instance to two visual parents.
   - If `ToolbarDetailContent` moves from `ToolbarDetailPresenter` into the flyout, ensure the content has exactly one presenter/parent and update property state accordingly.
   - Preserve the same feature-toggle/capability gates that currently control visibility for runtime actions, child sessions, task progress, and other optional surfaces.
5. Preserve command palette behavior:
   - Keep `Ctrl+P` opening the palette.
   - Add a menu action that opens the palette.
   - Close/dismiss the session menu before opening the command palette or launching host/sample dialogs from menu content.
   - If direct menu command rows are added, extract the command item projection/execution into one narrow shared helper in the control partial rather than duplicating enablement rules.
6. Update the Zellij SampleHost only where required:
   - Continue supplying close `X` through `ToolbarContent`.
   - Supply workspace path/change action through the content route that now appears in the session menu.
   - Consider changing the visible workspace action label in-menu from `WS` to `Change workspace...` while preserving existing automation names expected by tests where reasonable.
7. Update `docs/reference/control-contract.md` to state the new placement:
   - `ToolbarContent` remains the visible right-edge host primary action slot.
   - `ToolbarDetailContent` is presented in the session menu/details surface instead of an inline second row.
   - Built-in status/actions/tool/child/task details are reachable from the session menu rather than always inline.
   - Review all `Commands`, `ToolbarContent`, `ToolbarDetailContent`, and implemented-rich-built-ins wording in that doc, not only the public-input bullet list.
   - Update `docs/architecture/current-state.md` if implementation changes live Zellij/header truth. Do not update `docs/architecture/repo-map.md` unless paths/project layout change.
8. Update or add focused tests before broad validation.

## Acceptance Criteria

- Normal Zellij pane header is one visible row: status dot, session title, ellipsis immediately after title, and close `X` at top right.
- Runtime status chip, `Commands`, workspace path/`WS`, active tool chips, child-session buttons, and task progress are no longer visible inline in the normal header.
- Opening the ellipsis menu exposes the moved details/actions in usable form.
- `Ctrl+P` still opens the command palette.
- Zellij close `X` remains visible, top-right aligned, and hold-to-close behavior is unchanged.
- Workspace path and workspace-switch affordance remain available from the menu.
- Child-session navigation and task-progress display remain available when their capabilities/data exist.
- The one-line header trims safely in narrow panes without pushing the ellipsis away from the title or hiding the close `X`.
- Public docs match the new host-facing placement contract.

## Validation Plan For Future Implementation

- Focused control headless tests:
  - Header normal state shows status dot, title, session menu button, and host toolbar content only.
  - Header hidden/optional groups do not reserve visible rows when menu is closed.
  - Wide and narrow layouts keep the ellipsis adjacent to the rendered title while the close button remains right-aligned.
  - Status dot exposes status text through tooltip/automation/help text so status is not color-only.
  - Opening the menu/flyout shows status/details, command entry, toolbar detail content, tool activity, child sessions, and task progress when available.
  - `ToolbarDetailContent` replacement/opening does not create a two-visual-parent conflict and the latest assigned content appears in the menu.
  - `Ctrl+P` still opens the command palette and the menu command opens the same palette or equivalent shared command actions.
  - Child-session menu action still raises `SessionNavigationRequested`.
- Focused Zellij tests:
  - Pane header keeps close `X` visible and right-aligned.
  - Pane menu contains workspace path and `Change workspace...` / workspace switch affordance.
  - Narrow layout trims the title while keeping ellipsis adjacent and close visible.
- Because the implementation will touch product control XAML/resources/code-behind and public placement docs, run:
  - `dotnet build OpenCodeAvalonia.sln`
  - `dotnet test OpenCodeAvalonia.sln --filter "Risk=ControlRichSurface" -- RunConfiguration.MaxCpuCount=1`
  - `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -- RunConfiguration.MaxCpuCount=1`
- Run docs/code hygiene checks:
  - `git diff --check`
  - conflict-marker scan over edited files.
- Manual screenshot/operator acceptance remains required before claiming the screenshot-driven visual outcome is accepted.

## Read-Only Review Synthesis

The requested xhigh investigate lane agreed that this is primarily reusable `OpenCodeControl` header work with Zellij sample proof, not a sample-only workaround. It recommended:

- Keep the visible right slot for Zellij's `HoldToCloseButton`.
- Move current status, commands, toolbar detail, active tools, child sessions, and task progress into an overflow flyout/menu.
- Prefer a rich `Flyout` when preserving existing content, because a plain `ContextMenu` is better for flat `MenuItem`s than mixed content.
- Reuse command-palette behavior rather than duplicating direct action logic.
- Update docs/tests because existing tests and public docs currently assume inline header placement.

## Max-Confidence Review Synthesis

Four additional read-only investigate/xhigh lanes reviewed the plan after the initial menu review. Synthesis:

- Human-needed decisions: none. The plan has safe conservative defaults: reusable-control rich flyout, public API shape preserved, `HeaderContent` unchanged, `ToolbarContent` still visible at the right edge, `ToolbarDetailContent` moved into menu/details placement, command palette reused, and Zellij workspace wording kept sample-owned.
- True blockers: none found.
- Dangerous ambiguity to guard during implementation: the ellipsis must be immediately after the rendered title, not merely in the same left cluster. A normal `*,Auto` grid can leave the ellipsis far from short titles; implementation should use measured/constrained layout and tests for wide and narrow cases.
- Dangerous implementation risk to guard: host-supplied `ToolbarDetailContent` cannot have both hidden inline and flyout visual parents. Future implementation must move to one presenter/parent and test replacement/open behavior.
- Accessibility defaults: after removing the visible status chip, the status dot needs tooltip/automation/help text; the menu button needs an accessible name/tooltip and keyboard-open/light-dismiss behavior; moved actions must remain reachable without hover-only interaction.
- Contract/docs defaults: update all current `control-contract.md` wording that assumes inline `Commands`, `ToolbarContent`, or `ToolbarDetailContent`; update `current-state.md` only after implementation changes live truth; do not touch `repo-map.md` unless layout paths change.
- Validation defaults: focused control and Zellij tests should prove menu reachability, adjacency/right-align geometry, content-parent ownership, command palette behavior, child navigation, and workspace menu availability before build/risk/fast-suite validation.

## Implementation Notes

- Added a compact one-line `OpenCodeControl` header with status dot, title, adjacent session-menu ellipsis, and visible right-edge `ToolbarContent`.
- Moved status text, command-palette entry, `ToolbarDetailContent`, active tool chips, child-session navigation, and read-only task progress into a rich attached `Flyout` on the session-menu button.
- Preserved public API shape: `HeaderContent` remains an optional host-supplied top row, `ToolbarContent` remains visible at the right edge, and `ToolbarDetailContent` now has one active presenter in the session menu/details surface.
- Added status-dot tooltip and automation help text bound to session status so the closed header is not color-only.
- Added a narrow internal `HeaderIdentityPanel` so the ellipsis stays adjacent to the rendered title instead of being pinned away by a star title column.
- Preserved `Ctrl+P` command-palette behavior and changed the menu action to `Command palette...`, dismissing the session menu before opening the command palette.
- Updated Zellij SampleHost pane workspace detail content to remain sample-owned while showing `Change workspace...` inside the control session menu; the hold-to-close `X` stays in `ToolbarContent`.
- Fixed independent review finding `session-id-0975` by dismissing the session flyout before the Zellij pane `Change workspace...` menu action opens its dialog.
- Updated control contract/current-state docs and focused control/Zellij tests for the new placement.

## Test-Failure Triage Notes

- The reset/shutdown status failures, legacy status-normalization failures, and active-tool chip failures were stale test assumptions: the status text and tool chips now live inside the session flyout, and closed detached flyout content can have null/unapplied bindings.
- The active-tool narrow-layout assertion was also stale: chips are no longer inline toolbar content, so the proof now verifies effective visibility inside `ToolActivityMenuSection` rather than containment inside the control chrome.
- The provisional compaction replay dispatcher failure did not reproduce in the exact eight-test triage run before fixes or after fixes; no product dispatcher code change was made for that non-reproducible failure.
- No real status normalization, menu content, or tool-activity projection regression remained after the tests exercised the moved flyout surface.

## Flat Done Ledger

- [x] Read repo workflow authority from `AGENTS.md` in the active instruction stack.
- [x] Loaded `worktree-flow` before write work.
- [x] Loaded `avalonia` guidance for UI planning.
- [x] Created task worktree `/home/operator/source/repos/worktrees/OpenCodeAvalonia-header-menu-plan` on branch `ai/header-menu-plan` from `origin/dev`.
- [x] Ran one read-only investigate lane for the header/menu approach: `session-id-1023`.
- [x] Ran four max-confidence read-only investigate/xhigh lanes: UX/accessibility `session-id-1018`, architecture/contracts `session-id-1017`, implementation coupling `session-id-1016`, and validation/proof `session-id-1015`.
- [x] Synthesized max-confidence findings into this plan.
- [x] Inspected current header XAML, header content wiring, command palette code, Zellij workspace-menu pattern, and Zellij toolbar detail/close wiring.
- [x] Wrote this plan without implementing UI/code/test behavior.
- [x] Validated the docs-only plan update.
- [x] Commit the plan-only task branch.
- [x] Validate and commit the max-confidence plan update.
- [x] Resumed implementation in assigned worktree `/home/operator/source/repos/worktrees/OpenCodeAvalonia-header-menu-plan` on branch `ai/header-menu-plan` without creating another worktree.
- [x] Implemented the one-line session header/menu in `OpenCodeControl`.
- [x] Updated Zellij SampleHost pane workspace detail content for menu placement while preserving close `X` via `ToolbarContent`.
- [x] Updated focused control and Zellij tests for menu reachability, host slot placement, detail replacement, status accessibility, title/menu adjacency, task progress, command palette behavior, workspace detail availability, and close-button preservation.
- [x] Updated `docs/reference/control-contract.md`, `docs/architecture/current-state.md`, and this plan for implementation truth and validation evidence.
- [x] Applied review fix for `session-id-0975`: the Zellij pane workspace action now dismisses the session flyout before opening the pane workspace dialog, with a focused headless test proving the dialog path starts after the flyout content leaves the visual tree.
- [x] Resumed implementation/test-failure triage in assigned worktree `/home/operator/source/repos/worktrees/OpenCodeAvalonia-header-menu-plan` on branch `ai/header-menu-plan` without creating another worktree.
- [x] Reproduced the reported controls failures with the exact eight-test filter: seven stale closed-menu selector failures reproduced and the provisional compaction replay dispatcher failure passed.
- [x] Updated stale controls tests to open the session menu before asserting moved status/tool content and to verify active tool chips inside the menu section.
- [x] Reran the exact eight-test filter and the full fast suite after the stale-test fixes.

## Planning Validation Evidence

- Passed: `git diff --check` returned no whitespace errors.
- Passed: anchored conflict-marker scan over Markdown under `plans/` returned no files.
- Reviewed: `git status --short` showed only `plans/README.md` and this new plan file; `git diff --stat` and `git diff -- plans/README.md` showed only the plan index routing update before staging; this new plan file was separately read and reviewed before commit.
- Product build/tests: not applicable for this plan-only Markdown update because no product code, public contract text, build/test file, runtime behavior, sidecar expectation, or CI workflow is changed in this task.

Max-confidence update validation:

- Passed: `git diff --check` returned no whitespace errors after the max-confidence synthesis update.
- Passed: anchored conflict-marker scan over Markdown under `plans/` returned no files after the max-confidence synthesis update.
- Reviewed: `git status --short`, `git diff --stat`, and `git diff -- plans/2026-05-19-one-line-session-header-menu-plan.md` showed only this plan synthesis update before commit.

Implementation lane validation:

- Failed then superseded: `dotnet build OpenCodeAvalonia.sln` failed on a parallel Avalonia PDB file lock and sidecar ensure exit after sidecar ensure work had run; no product compile errors were reported before the infrastructure failure.
- Passed: `dotnet build OpenCodeAvalonia.sln --no-restore -m:1`.
- Passed: `dotnet build tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --no-restore -m:1`.
- Passed: focused control tests with filter `FullyQualifiedName~ControlRendersBaselineTranscriptApprovalAndToolState|FullyQualifiedName~ControlRendersReadOnlyTaskProgressWhenCapabilityIsEnabled|FullyQualifiedName~ControlHidesTaskProgressWhenUnsupportedOrDisabled|FullyQualifiedName~HostToolbarContentStaysVisibleAndDetailMovesIntoSessionMenu|FullyQualifiedName~HeaderUsesCompactNormalRowsAndDoesNotShowHiddenOptionalRows|FullyQualifiedName~HeaderMenuButtonStaysAdjacentToTitleAndToolbarContentRightAligned|FullyQualifiedName~CommandPalette` and `RunConfiguration.MaxCpuCount=1`.
- Passed: `dotnet build tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj --no-restore -m:1`.
- Passed: focused Zellij tests with filter `FullyQualifiedName~AddPaneAutoStartFailureKeepsRetryFallbackWithoutRealSidecar|FullyQualifiedName~WorkspaceButtonShowsAfterStartupFailureAndValidatesTypedPathBeforeApplying|FullyQualifiedName~WorkspaceButtonFollowsRecordedUserMessagesNotSessionCreation|FullyQualifiedName~StartupRequestedAndWorkspaceButtonsUpdateCurrentlyRenderedToolbarContent|FullyQualifiedName~PaneToolbarDetailUsesCompactGridAndCompactHeaderActions|FullyQualifiedName~HoldToCloseButtonHasAutomationNameDurationAndNormalClickDoesNotClose` and `RunConfiguration.MaxCpuCount=1`.
- Passed: `git diff --check` returned no whitespace errors.
- Passed: anchored conflict-marker scan `^(<<<<<<<|=======|>>>>>>>)` over `*.cs`, `*.axaml`, and `*.md` returned no files.

Review fix validation for `session-id-0975`:

- Passed: `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj --no-restore -m:1 --filter FullyQualifiedName~PaneWorkspaceMenuActionDismissesSessionFlyoutBeforeDialogOpens`.
- Passed: `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj --no-restore -m:1 --filter "FullyQualifiedName~PaneWorkspaceMenuActionDismissesSessionFlyoutBeforeDialogOpens|FullyQualifiedName~PaneToolbarDetailUsesCompactGridAndCompactHeaderActions"`.
- Passed: `git diff --check` returned no whitespace errors after the review fix.
- Passed: anchored conflict-marker scan `^(<<<<<<<|=======|>>>>>>>)` over `*.cs` and `*.md` returned no files after the review fix.

Implementation/test-failure triage validation:

- Failed then superseded: `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --no-restore -m:1 --filter "FullyQualifiedName~ShutdownAsyncDisposesOwnedSessionsAndClearsControlState|FullyQualifiedName~CompletedToolActivityDisappearsFromToolbarChips|FullyQualifiedName~ToolActivityRemainsVisibleForOwnedSessionPath|FullyQualifiedName~LegacyCompactionFallbackUsesLatestPostCompactionAssistantActivity|FullyQualifiedName~ActiveToolActivityChipsRemainVisibleWithModelControls|FullyQualifiedName~ResetAsyncDisposesOwnedSessionsAndClearsControlState|FullyQualifiedName~LegacyWaitingForFinalResponseStatusIsNormalizedBeforeDisplay|FullyQualifiedName~TranscriptProjectsProvisionalCompactionReplayMetadataWithOriginalPromptAndHiddenReplay" -- RunConfiguration.MaxCpuCount=1` reproduced seven stale closed-menu selector failures; `TranscriptProjectsProvisionalCompactionReplayMetadataWithOriginalPromptAndHiddenReplay` passed in that diagnostic run.
- Passed: `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --no-restore -m:1 --filter "FullyQualifiedName~ShutdownAsyncDisposesOwnedSessionsAndClearsControlState|FullyQualifiedName~CompletedToolActivityDisappearsFromToolbarChips|FullyQualifiedName~ToolActivityRemainsVisibleForOwnedSessionPath|FullyQualifiedName~LegacyCompactionFallbackUsesLatestPostCompactionAssistantActivity|FullyQualifiedName~ActiveToolActivityChipsRemainVisibleWithModelControls|FullyQualifiedName~ResetAsyncDisposesOwnedSessionsAndClearsControlState|FullyQualifiedName~LegacyWaitingForFinalResponseStatusIsNormalizedBeforeDisplay|FullyQualifiedName~TranscriptProjectsProvisionalCompactionReplayMetadataWithOriginalPromptAndHiddenReplay" -- RunConfiguration.MaxCpuCount=1`.
- Passed: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -- RunConfiguration.MaxCpuCount=1`.
- Passed: `git diff --check` returned no whitespace errors after the triage fixes.
- Passed: anchored conflict-marker scan `^(<<<<<<<|=======|>>>>>>>)` over `*.cs`, `*.axaml`, and `*.md` returned no files after the triage fixes.

Handoff and push-closeout validation:

- Passed: final validation before the local task-branch implementation commit ran `dotnet build OpenCodeAvalonia.sln -m:1`, `dotnet test OpenCodeAvalonia.sln --filter "Risk=ControlRichSurface" -- RunConfiguration.MaxCpuCount=1`, `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -- RunConfiguration.MaxCpuCount=1`, `git diff --check`, fallback conflict-marker scan, and unresolved-conflict scan. The fast suite passed 496/496 tests.
- Committed: implementation handoff commit `9f207956a85ee453b62b09853797230d242c0e37` on branch `ai/header-menu-plan`.
- Push closeout integration: initial fast-forward push was blocked because `origin/dev` had advanced to `11438f248dcd64182ba069dfc13092f20378d402`.
- Conflict resolution: merging `origin/dev` into this task branch produced a `plans/README.md` routing-row conflict. Two read-only investigate/xhigh conflict-intent lanes (`session-id-0974` for remote intent and `session-id-0973` for task intent) agreed on an additive resolution preserving remote plan routes and this plan's one-line session header/menu route.
- Passed post-merge: `dotnet build OpenCodeAvalonia.sln -m:1` completed with 0 warnings and 0 errors after integrating latest `origin/dev`.
- Passed post-merge: `dotnet test OpenCodeAvalonia.sln --filter "Risk=ControlRichSurface" -- RunConfiguration.MaxCpuCount=1` passed the matching controls tests 7/7, with other assemblies reporting no matching tests.
- Passed post-merge: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -- RunConfiguration.MaxCpuCount=1` passed all matching non-slow tests: 526 total across assemblies.
- Passed post-merge: `git diff --check`, `git diff --name-only --diff-filter=U`, and fallback conflict-marker scan found no whitespace errors, unresolved conflicts, or conflict markers.

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Implementation authorization | Avoid implementing when user requested plan only | Later explicit implementation request | User explicitly said `do not implement` for the earlier plan-only task | Implementation started only after explicit user `implement` request | User explicitly requested implementation | Clear | No further action. |
| Visual screenshot acceptance | Avoid claiming the new one-line header satisfies the screenshot feel from plan text alone | User/operator screenshot or manual smoke after implementation | Headless tests prove layout contracts but not subjective screenshot acceptance | No screenshot/manual smoke was run in this lane | Not supplied | Open, non-blocking for this implementation lane | Coordinator or later validation lane should run visual/operator acceptance before claiming screenshot acceptance. |
| Local task-branch commit | Repo workflow normally wants a local task-branch commit as durable handoff for completed write work | Coordinator commit after implementation lanes completed | Implementation subagents were told not to commit, but repo workflow requires coordinator durable handoff | Coordinator committed validated task changes on the task branch | User later requested implementation and then push closeout | Cleared | No action; implementation commit is `9f207956a85ee453b62b09853797230d242c0e37`. |
| Menu richness choice | Balance plain context menu vs rich flyout content | Product decision only if future implementation cannot satisfy moved content with the recommended flyout/menu shape | Planning can recommend but not prove exact UX fit without implementation | Default to rich flyout/menu owned by `OpenCodeControl`; use flat `MenuItem`s only for pure actions | Not separately requested | Clear default | Escalate only if future implementation must choose between losing rich content and adding a broader custom menu surface. |
