# Align Composer Bottom Row Baseline Plan

Date: 2026-05-29

Worktree: `/home/operator/source/repos/worktrees/OpenCodeAvalonia-align-composer-bottom-baseline`

Branch: `ai/align-composer-bottom-baseline`

Integration authority: `origin/dev`

Base commit: `9e76f2a9a938ace8c62c7ffe636b54fcf46ab060` (`fix: match composer primary action widths`)

Mode: focused Avalonia control visual alignment fix.

## Scope

Align the text baseline for the composer bottom-row selector controls so the agent selector and run-target selector text sits on the same visual line. Preserve the existing compact primary action height/width fixes, runtime behavior, contracts, and sample-host behavior.

Out of scope: GUI app/manual smoke launches, runtime/contracts/sample-host behavior, primary action height/width retuning, font-size changes, fake shims/placeholders/temp APIs, and broad visual rewrites.

## Done Ledger

- [x] Read current repo instructions before substantive workflow or implementation work.
- [x] Loaded and followed the `worktree-flow` skill from the active instruction context.
- [x] Loaded Avalonia UI implementation guidance from the active instruction context.
- [x] Fetched `origin` for write-mode worktree creation from current `origin/dev`.
- [x] Created exclusive task worktree `/home/operator/source/repos/worktrees/OpenCodeAvalonia-align-composer-bottom-baseline` on branch `ai/align-composer-bottom-baseline` from `origin/dev`.
- [x] Verified task worktree path, branch, and clean status before edits.
- [x] Inspected composer bottom-row AXAML, resource/style definitions, custom layout helper, and existing composer layout tests.
- [x] Confirmed the selected agent text rendered on a different text line box from the run-target text in headless layout (`build` text at a different top/height than run-target summary text).
- [x] Implemented the bottom-row selector text line-height alignment without changing font size or button heights.
- [x] Extended focused tests to guard matching selector text line-height and visual text-line bounds in wide and compact same-row layouts.
- [x] Run focused validation and record exact results.
- [x] Run required repo validation and record exact results.
- [x] Complete local task-branch handoff commit if safe and required by repo workflow.

## Implementation Evidence

- `src/OpenCodeAvalonia.Controls/OpenCodeControl.Resources.axaml`: added `OpenCodeControlComposerSelectorLineHeight` so composer selector text shares an explicit line box.
- `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml`: applied that line height to the agent picker item template and the run-target summary text.
- `tests/OpenCodeAvalonia.Controls.Tests/OpenCodeControlTests.Composer.cs`: added assertions that the visible agent and run-target text use the shared line height and have aligned text-line bounds in wide and compact same-row bottom layouts.

## Validation Evidence

- Passed: `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~ComposerBottomControlsUseComposerLocalDensityResources|FullyQualifiedName~ComposerCompactSecondaryActionsKeepAgentAndRunTargetTogetherWhenTheyFit"` -> 2 passed, 0 failed.
- Passed: `dotnet test OpenCodeAvalonia.sln -m:1 --filter "Speed!=Slow"` -> Core 16 passed, Runtime 399 passed, Controls 250 passed, DebugHost 25 passed, Zellij SampleHost 135 passed, LspBroker 13 passed; 838 total passed, 0 failed.
- Passed: `git diff --check` -> no output.
- Passed: conflict-marker scan with `rg -n "^(<<<<<<<|=======|>>>>>>>)" . --glob '!**/bin/**' --glob '!**/obj/**' --glob '!artifacts/**' --glob '!upstream/**'` -> no matches.
- Post-integration update: `origin/dev` moved to `19c7f32f172152688c45b9744cf641b8b8f2d09e` before push closeout, so it was merged cleanly into this task branch.
- Passed after merging latest `origin/dev`: `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~ComposerBottomControlsUseComposerLocalDensityResources|FullyQualifiedName~ComposerCompactSecondaryActionsKeepAgentAndRunTargetTogetherWhenTheyFit"` -> 2 passed, 0 failed.
- Passed after merging latest `origin/dev`: `dotnet test OpenCodeAvalonia.sln -m:1 --filter "Speed!=Slow"` -> Core 16 passed, Runtime 399 passed, Controls 250 passed, DebugHost 25 passed, Zellij SampleHost 137 passed, LspBroker 13 passed; 840 total passed, 0 failed.

## Manual Blocker And Bypass Ledger

- Manual UI validation is intentionally not run unless explicitly authorized because repo policy blocks agent-launched GUI app/manual smoke by default. Bypass: use headless control layout tests and non-slow automated validation.
- No credentials, provider accounts, custom sidecar artifact proof, external service access, runtime sidecar proof, fake shims, placeholders, temporary APIs, pushes, merges, cleanup, runtime/contracts changes, sample-host changes, font-size changes, or primary-action height/width retuning are needed for this focused visual alignment task.
