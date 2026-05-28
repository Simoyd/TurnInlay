# Code Block Tight Gutter Follow-Up Plan

Date: 2026-05-28

Worktree: `/home/operator/source/repos/worktrees/OpenCodeAvalonia-codeblock-tight-gutter`

Branch: `ai/codeblock-tight-gutter`

Integration authority: `origin/dev`

Base commit: `ea5b5c1f1b291888d3f74710f3b995a9bd87dd1c` (`docs: record code block clipping handoff`)

Mode: multi-agent write handoff setup plus focused implementation for the follow-up code-block tight layout fix.

## Scope

User-reported symptom: after the prior pushed code-block clipping fix, code-block text is no longer cut off, but code blocks now show a massive top and bottom margin. The follow-up should calculate the gutter properly, keep the block tight/proper rather than haphazard random space, match the rest of the app, and fit the text tightly.

Known prior pushed commits:

- `8f9a332 fix: reserve code block scrollbar gutter`
- `ea5b5c1 docs: record code block clipping handoff`

Likely starting paths for the implementing agent, based only on handoff context and not on fresh UI investigation in this setup pass:

- `src/OpenCodeAvalonia.Controls`
- `samples/OpenCodeAvalonia.ZellijSampleHost`
- `tests/OpenCodeAvalonia.*.Tests`
- Prior code-block padding/gutter changes that moved padding into an inner `Border` and used content padding `6,6,6,22`

Out of scope for this setup pass:

- UI bug investigation beyond recording the user-reported symptom and likely starting paths.
- Product, sample, or test code edits.
- Build, test, restore, or UI app launch.
- Stage, commit, push, merge, or cleanup.

## Setup Evidence

- Read `/home/operator/source/repos/OpenCodeAvalonia/AGENTS.md` in full and loaded the `worktree-flow` skill before substantive workflow work.
- Protected root preflight from `/home/operator/source/repos/OpenCodeAvalonia`:
- `git rev-parse --show-toplevel` -> `/home/operator/source/repos/OpenCodeAvalonia`
- `git branch --show-current` -> `dev`
- `git status --short` -> clean output
- Worktree parent `/home/operator/source/repos/worktrees` exists.
- Requested worktree path `/home/operator/source/repos/worktrees/OpenCodeAvalonia-codeblock-tight-gutter` was absent before creation.
- Requested branch `ai/codeblock-tight-gutter` was absent before creation.
- Ran `git fetch origin` from the protected root as allowed write-mode worktree bookkeeping.
- Created the task worktree with `git worktree add -b ai/codeblock-tight-gutter /home/operator/source/repos/worktrees/OpenCodeAvalonia-codeblock-tight-gutter origin/dev`.
- Task worktree post-create preflight:
- `git rev-parse --show-toplevel` -> `/home/operator/source/repos/worktrees/OpenCodeAvalonia-codeblock-tight-gutter`
- `git branch --show-current` -> `ai/codeblock-tight-gutter`
- `git status --short` -> clean output before this plan file
- `git rev-parse HEAD` -> `ea5b5c1f1b291888d3f74710f3b995a9bd87dd1c`

## Done Ledger

- [x] Read current repo instructions before substantive workflow setup.
- [x] Loaded and followed the `worktree-flow` skill for task worktree setup.
- [x] Verified the protected root path, branch, and clean status before creating the task worktree.
- [x] Verified the requested worktree parent exists.
- [x] Verified the requested task worktree path and branch were not already present before creation.
- [x] Fetched `origin` for write-mode worktree creation from current `origin/dev`.
- [x] Created exclusive task worktree `/home/operator/source/repos/worktrees/OpenCodeAvalonia-codeblock-tight-gutter` on branch `ai/codeblock-tight-gutter` from `origin/dev`.
- [x] Verified the task worktree path, branch, clean status, and base commit before writing this plan.
- [x] Created this dated plan/ledger file in the task worktree.
- [x] Implementing agent investigated the UI layout cause inside this task worktree.
- [x] Confirmed the excessive blank space came from `OpenCodeControlCodeBlockContentPadding` reserving a permanent 22px bottom inset inside the code-block `ScrollViewer` while the visible horizontal scrollbar already has its own chrome row.
- [x] Applied the minimal shared-control fix: changed `OpenCodeControlCodeBlockContentPadding` back to uniform `6` while leaving the padding on the inner content host and leaving the `ScrollViewer`/scrollbar styling unchanged.
- [x] Updated focused headless control tests to assert wide code still overflows horizontally, visible scrollbar content does not overlap, wide-code bottom clearance is no larger than base content padding, narrow code does not show a horizontal scrollbar, and narrow code keeps no extra bottom gutter.
- [x] Updated the representative density resource expectation from `6,6,6,22` to uniform `6` because the scrollbar row, not permanent content padding, reserves scrollbar chrome space.
- [x] Ran focused validation and recorded the exact result.
- [x] Ran repo non-slow validation, recorded the initial out-of-scope failure, exact failed-test rerun, and final successful full non-slow rerun evidence.
- [x] Ran dedicated final docs/safety validation and recorded the exact results.
- [ ] Local task-branch commit intentionally not performed in this implementation pass because the user explicitly requested no commit.

## Implementation Evidence

- `src/OpenCodeAvalonia.Controls/OpenCodeControl.Resources.axaml`: `OpenCodeControlCodeBlockContentPadding` is now uniform `6`; this makes the code-block box fit text tightly and lets Avalonia's non-auto-hide horizontal scrollbar row reserve its own space.
- `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml`: no structural change was needed; the content padding remains on the inner content `Border` inside the code-block `ScrollViewer`.
- `tests/OpenCodeAvalonia.Controls.Tests/OpenCodeControlTests.TranscriptScroll.cs`: `ControlScrollSurfacesReserveScrollbarGutters` now checks no overlap with the visible horizontal scrollbar and tight clearance bounded by `OpenCodeControlCodeBlockContentPadding.Bottom`, instead of requiring a full extra scrollbar-height blank row. The same test also verifies narrow code fits without a visible horizontal scrollbar or extra bottom gutter.
- `tests/OpenCodeAvalonia.Controls.Tests/OpenCodeControlTests.TranscriptRendering.cs`: `TranscriptBubbleDensityResourcesApplyToRepresentativeBorders` now expects uniform code content padding.

## Validation Evidence

- Passed: `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~ControlScrollSurfacesReserveScrollbarGutters|FullyQualifiedName~TranscriptBubbleDensityResourcesApplyToRepresentativeBorders"` -> 2 passed, 0 failed.
- Failed: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` -> product/control/runtime/core/LSP/debug-host tests passed, but `OpenCodeAvalonia.ZellijSampleHost.Tests.ZellijSampleHostTests.WorkspaceRemovalHoldCanCompleteFromKeyboard` failed once with Avalonia Headless cross-thread initialization (`The calling thread cannot access this object because a different thread owns it`). This is outside the touched shared-control code path.
- Passed on exact rerun: `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj --filter "FullyQualifiedName~WorkspaceRemovalHoldCanCompleteFromKeyboard"` -> 1 passed, 0 failed.
- Passed on final full non-slow rerun: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` -> 809 passed, 0 failed, 0 skipped across Core, LspBroker, Runtime, Controls, DebugHost, and ZellijSampleHost tests. The prior Zellij sample-host threading failure did not reproduce and remains classified as out-of-scope/flaky, not related to the code-block gutter change.
- Passed: `git diff --check` -> no output.
- Passed: `git diff --name-only --diff-filter=U` -> no unresolved conflict files.
- Passed: conflict-marker scan over changed files -> no markers found.

## Manual Blocker And Bypass Ledger

- Manual UI validation remains not run because the user explicitly excluded GUI app launches and the repo requires manual/operator authorization for app smoke. Bypass: headless control tests and the full non-slow suite covered automated behavior; visual/manual smoke remains operator-owned.
- Product validation is no longer setup-only: focused control tests passed; the repo non-slow suite passed on final rerun after one earlier out-of-scope Zellij sample-host headless threading failure passed on exact rerun and did not reproduce.
- No credentials, provider accounts, custom sidecar artifact proof, or external service access were needed for this setup/implementation pass.
- No fake shims, placeholders, temporary APIs, or runtime bypasses were introduced.
- No commit, push, merge, stage, cleanup, GUI launch, sample-only workaround, public API, fake shim, placeholder, or broad markdown-rendering rewrite was performed.

## Next Action

Subsequent agents should work from `/home/operator/source/repos/worktrees/OpenCodeAvalonia-codeblock-tight-gutter` on branch `ai/codeblock-tight-gutter`, not from the protected root. The next action is final pre-commit status, diff, staged-diff, conflict, secret/safety, and validation-evidence checks followed by a local task-branch commit if safe.
