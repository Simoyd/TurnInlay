# Match Composer Stop Send Button Widths Plan

Date: 2026-05-29

Worktree: `/home/operator/source/repos/worktrees/OpenCodeAvalonia-match-composer-button-widths`

Branch: `ai/match-composer-button-widths`

Integration authority: `origin/dev`

Base commit: `88bb74224b2cbe7f83722a915340391814785511` (`fix: tighten composer primary actions`)

Mode: focused follow-up write implementation for Avalonia control visual consistency.

## Scope

Make the compact composer Stop and Send primary action buttons render at the same width while preserving the already-approved compact height and corner radius.

Out of scope: GUI app/manual smoke launches, runtime/contracts/sample-host behavior, font-size changes, height retuning, fake shims/placeholders/temp APIs, and broad visual rewrites.

## Done Ledger

- [x] Read current repo instructions before substantive workflow or implementation work.
- [x] Loaded and followed the `worktree-flow` skill from the active instruction context.
- [x] Loaded Avalonia UI implementation guidance from the active instruction context.
- [x] Fetched `origin` for write-mode worktree creation from current `origin/dev`.
- [x] Created exclusive task worktree `/home/operator/source/repos/worktrees/OpenCodeAvalonia-match-composer-button-widths` on branch `ai/match-composer-button-widths` from `origin/dev`.
- [x] Verified task worktree path, branch, and clean status before edits.
- [x] Inspected composer primary action resources, styles, compact layout helper, and existing composer tests.
- [x] Fixed composer primary action width consistency without changing height, padding, corner radius, or font size.
- [x] Extended focused composer tests to guard equal explicit primary action widths in compact and disabled compact states.
- [x] Run focused validation and record exact results.
- [x] Run required repo validation and record exact results.
- [ ] Complete local task-branch handoff commit if safe and required by repo workflow.

## Implementation Evidence

- `src/OpenCodeAvalonia.Controls/OpenCodeControl.Styles.axaml`: `Button.ocaChrome.composerPrimaryAction` now sets `Width` from `OpenCodeControlComposerPrimaryActionMinWidth`, so Stop and Send share the same visual width instead of relying on content-driven desired width.
- `tests/OpenCodeAvalonia.Controls.Tests/OpenCodeControlTests.Composer.cs`: primary action style assertions now verify both buttons receive the shared width, and compact rail assertions verify enabled and disabled Stop/Send bounds match the shared primary action width.

## Validation Evidence

- Passed: `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~ComposerPrimaryActionsUseCompactDensityResourcesInWideLayout|FullyQualifiedName~ComposerMovesPrimaryActionsToRightRailWhenNarrow"` -> 2 passed, 0 failed.
- Timed out after an out-of-scope DebugHost headless teardown failure: `dotnet test OpenCodeAvalonia.sln -m:1 --filter "Speed!=Slow"` with a 120s timeout. Core, Runtime, and Controls passed before DebugHost reported `Avalonia.Headless.HeadlessUnitTestSession.Dispose` null-reference cleanup failures and the command timed out while continuing into later projects.
- Passed on DebugHost rerun: `dotnet test tests/OpenCodeAvalonia.DebugHost.Tests/OpenCodeAvalonia.DebugHost.Tests.csproj --filter "Speed!=Slow"` -> 25 passed, 0 failed.
- Passed on final serial non-slow solution rerun: `dotnet test OpenCodeAvalonia.sln -m:1 --filter "Speed!=Slow"` -> Core 16 passed, Runtime 399 passed, Controls 250 passed, DebugHost 25 passed, Zellij SampleHost 135 passed, LspBroker 13 passed; 838 total passed, 0 failed.
- Passed: `git diff --check` -> no output.
- Passed: conflict-marker scan with `rg -n "^(<<<<<<<|=======|>>>>>>>)" . --glob '!**/bin/**' --glob '!**/obj/**' --glob '!artifacts/**' --glob '!upstream/**'` -> no matches.

## Manual Blocker And Bypass Ledger

- Manual UI validation is intentionally not run unless explicitly authorized because repo policy blocks agent-launched GUI app/manual smoke by default. Bypass: use headless control layout tests and non-slow automated validation.
- The initial serial non-slow solution run hit known out-of-scope Avalonia headless teardown behavior in DebugHost and timed out while continuing. Bypass: DebugHost passed on direct rerun and the final serial non-slow solution rerun passed.
- No credentials, provider accounts, custom sidecar artifact proof, external service access, runtime sidecar proof, fake shims, placeholders, temporary APIs, pushes, merges, cleanup, runtime/contracts changes, sample-host changes, font-size changes, or height retuning are needed for this focused visual-width task.
