# Tighten Composer Stop Send Buttons Plan

Date: 2026-05-29

Worktree: `/home/operator/source/repos/worktrees/OpenCodeAvalonia-tighten-composer-buttons`

Branch: `ai/tighten-composer-buttons`

Integration authority: `origin/dev`

Base commit: `c2a8e195666bba30cb1843e1bf69e260a6094222` (`feat: make transcript text selectable`)

Mode: multi-agent write implementation for focused Avalonia control layout cleanup.

## Scope

Tighten the reusable `OpenCodeControl` compact composer primary action buttons so the folded Stop/Send rail fits the Pixel Perfect two-line prompt height. Keep the change product-control focused, minimal, and automated-test guarded where feasible.

Out of scope: GUI app/manual smoke launches, pushes, runtime/contracts/sample-host behavior, fake shims/placeholders/temp APIs, and broad visual rewrites.

## Done Ledger

- [x] Read current repo instructions before substantive workflow or implementation work.
- [x] Loaded and followed the `worktree-flow` skill.
- [x] Loaded Avalonia UI implementation guidance for this Avalonia control task.
- [x] Verified protected root path, branch, and clean status before task worktree creation.
- [x] Verified `/home/operator/source/repos/worktrees` exists and the requested task worktree path was absent.
- [x] Fetched `origin` for write-mode worktree creation from current `origin/dev`.
- [x] Created exclusive task worktree `/home/operator/source/repos/worktrees/OpenCodeAvalonia-tighten-composer-buttons` on branch `ai/tighten-composer-buttons` from `origin/dev`.
- [x] Verified task worktree path, branch, clean status, and base commit before edits.
- [x] Inspected composer resources, styles, AXAML, compact layout helper, and existing composer tests.
- [x] Created this dated plan/ledger file before product edits.
- [x] Tighten composer primary action padding/min-height/rail gap and corner radius.
- [x] Add or extend focused tests for compact two-line rail height and style resources.
- [x] Run focused validation and record exact results.
- [x] Run required repo validation and record exact results.
- [x] Complete local task-branch handoff commit if safe and required by repo workflow.

## Implementation Evidence

- `src/OpenCodeAvalonia.Controls/OpenCodeControl.Resources.axaml`: changed `OpenCodeControlComposerPrimaryActionPadding` from `6,1` to `5,0`, `OpenCodeControlComposerPrimaryActionMinHeight` from `24` to `20`, and `OpenCodeControlComposerPrimaryRailGap` from `4` to `2` so the compact rail budget is `20 + 2 + 20 = 42px` before rendering tolerance, below the two-line prompt target of about `44px`.
- `src/OpenCodeAvalonia.Controls/OpenCodeControl.Styles.axaml`: `Button.ocaChrome.composerPrimaryAction` now overrides the broad base `10px` radius with `OpenCodeControlComposerSurfaceCornerRadius` (`6px`) to match nearby composer controls.
- `tests/OpenCodeAvalonia.Controls.Tests/OpenCodeControlTests.Composer.cs`: primary action resource/style test now guards exact padding, min-height, and corner-radius values; compact rail test now checks the Stop/Send rail height fits within the computed two-line prompt height and does not inflate the compact prompt row.
- `tests/OpenCodeAvalonia.Controls.Tests/OpenCodeControlTests.BaselineLayout.cs`: updated the representative spacing-resource expectation for the tighter primary rail gap.

## Validation Evidence

- Passed: `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~ComposerPrimaryActionsUseCompactDensityResourcesInWideLayout|FullyQualifiedName~ComposerBottomControlsUseComposerLocalDensityResources|FullyQualifiedName~ComposerMovesPrimaryActionsToRightRailWhenNarrow|FullyQualifiedName~VerticalitySpacingResourcesAreAppliedToRepresentativeSurfaces"` -> 4 passed, 0 failed.
- Failed: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` -> failed in out-of-scope Avalonia headless lifecycle paths: Controls had a teardown cascade (`HeadlessUnitTestSession.Dispose` null reference, 250 failed/250 passed) and Zellij SampleHost had one cross-thread headless initialization failure (`ShutdownStartedPanesAggregatesFailuresAndContinuesToLaterPendingHiddenPanes`, 1 failed/134 passed). Runtime passed 399 tests and DebugHost passed 25 tests before the failed run completed. No failure was in the touched composer resource/style assertions.
- Passed on exact rerun: `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj --filter "FullyQualifiedName~ShutdownStartedPanesAggregatesFailuresAndContinuesToLaterPendingHiddenPanes"` -> 1 passed, 0 failed.
- Failed during overlapping headless rerun: `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "Speed!=Slow"` was run concurrently with the Zellij exact rerun and hit another out-of-scope Avalonia headless cross-thread initialization failure in `SessionMenuConstrainsToolbarDetailContentToFlyoutWidth` (1 failed/249 passed). This run is recorded as operator/agent validation procedure evidence, not product-change evidence.
- Passed on exact rerun: `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~SessionMenuConstrainsToolbarDetailContentToFlyoutWidth"` -> 1 passed, 0 failed.
- Passed serial controls rerun: `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "Speed!=Slow"` -> 250 passed, 0 failed.
- Passed final serial non-slow solution run: `dotnet test OpenCodeAvalonia.sln -m:1 --filter "Speed!=Slow"` -> Core 16 passed, Runtime 399 passed, Controls 250 passed, DebugHost 25 passed, Zellij SampleHost 135 passed, LspBroker 13 passed; 838 total passed, 0 failed.
- Passed final focused rerun after test cleanup: `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~ComposerPrimaryActionsUseCompactDensityResourcesInWideLayout|FullyQualifiedName~ComposerMovesPrimaryActionsToRightRailWhenNarrow"` -> 2 passed, 0 failed.
- Passed: `git diff --check` -> no output.
- Passed: `git diff --name-only --diff-filter=U` -> no unresolved conflict files.

## Manual Blocker And Bypass Ledger

- Manual UI validation is intentionally not run because the user excluded GUI app/manual smoke and repo policy requires explicit authorization for app launches. Bypass: use headless control tests and non-slow automated validation.
- Initial full non-slow validation was affected by Avalonia headless cross-thread/teardown flakiness when headless projects overlapped. Bypass: exact reruns passed, Controls passed in isolation, and the final full non-slow solution run passed with MSBuild concurrency limited via `-m:1`.
- No credentials, provider accounts, custom sidecar artifact proof, external service access, runtime sidecar proof, fake shims, placeholders, temporary APIs, pushes, merges, cleanup, runtime/contracts changes, or sample-host changes are needed for this focused control styling task.
