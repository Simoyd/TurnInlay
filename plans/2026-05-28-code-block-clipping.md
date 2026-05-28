# Code Block Clipping UI Bug Plan

Date: 2026-05-28

Task branch: `ai/codeblock-clipping`

Task worktree: `/home/operator/source/repos/worktrees/OpenCodeAvalonia-codeblock-clipping`

Mode: implementation in the assigned task worktree after setup.

## Scope

- Set up this thread's exclusive WSL task worktree from fetched `origin/dev`.
- Create this dated plan/ledger file for the later UI bug-fix work.
- Leave product, sample, and test code untouched during setup.
- Likely starting area for later investigation, from repo map only: `src/OpenCodeAvalonia.Controls`; matching control tests may be under `tests/OpenCodeAvalonia.*.Tests`.
- Implement the minimal shared-control fenced-code clipping fix under `src/OpenCodeAvalonia.Controls` with matching control regression tests.

## Done Ledger

- [x] Read `/home/operator/source/repos/OpenCodeAvalonia/AGENTS.md`.
- [x] Loaded and followed the `worktree-flow` skill for setup routing.
- [x] Verified protected root path is `/home/operator/source/repos/OpenCodeAvalonia`.
- [x] Verified protected root branch is `dev`.
- [x] Verified protected root `git status --short` was clean before worktree creation.
- [x] Verified worktree parent `/home/operator/source/repos/worktrees` exists.
- [x] Confirmed no existing listed worktree at `/home/operator/source/repos/worktrees/OpenCodeAvalonia-codeblock-clipping` before creation.
- [x] Confirmed no local `ai/codeblock-clipping` branch output before creation.
- [x] Ran `git fetch origin` from the protected root as write-mode workflow bookkeeping.
- [x] Created task worktree `/home/operator/source/repos/worktrees/OpenCodeAvalonia-codeblock-clipping` on branch `ai/codeblock-clipping` from `origin/dev`.
- [x] Verified task worktree path, branch, and clean pre-plan status.
- [x] Created this plan/ledger file in the task worktree.
- [x] Later implementation agent investigated the code-block clipping root cause and confirmed the fix remains the shared code-block ScrollViewer content gutter, not markdown parsing, outer transcript scrolling, or line metrics.
- [x] Later implementation agent edited only in this task worktree.
- [x] Later implementation agent ran appropriate validation and recorded results below.
- [x] Later implementation agent created local task-branch handoff commit `8f9a332 fix: reserve code block scrollbar gutter`.
- [x] Updated `OpenCodeControlCodeBlockContentPadding` from `6` to `6,6,6,22` so the bottom gutter reserves the existing 14px horizontal scrollbar row plus clearance.
- [x] Moved the code-block content padding from the `ScrollViewer` chrome to an inner content `Border` after targeted validation showed `ScrollViewer.Padding` alone left the final code token overlapped by the visible horizontal scrollbar.
- [x] Strengthened `ControlScrollSurfacesReserveScrollbarGutters` with a wide fenced-code fixture, actual horizontal scrollbar discovery, and a spatial assertion that the final code token bottom keeps at least one visible scrollbar-height row of clearance above the scrollbar.
- [x] Updated the transcript density resource expectation for the new code-block content padding.
- [x] Validation `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~ControlScrollSurfacesReserveScrollbarGutters|FullyQualifiedName~TranscriptBubbleDensityResourcesApplyToRepresentativeBorders"` initially failed with `ScrollViewer.Padding` because final token clearance was `-6` against the visible horizontal scrollbar.
- [x] Validation rerun of the same targeted command passed after moving padding to the inner content `Border`: 2 passed, 0 failed.
- [x] Validation `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` passed: Core 16, LspBroker 13, Controls 248, ZellijSampleHost 132, Runtime 375, DebugHost 25; 0 failed.
- [x] Dedicated validation lane `git diff --check` passed with no output.
- [x] Dedicated validation lane `git diff --name-only --diff-filter=U` passed with no unresolved conflict files.
- [x] Dedicated validation lane conflict-marker scan `^(<<<<<<<|=======|>>>>>>>)` over `*.cs`, `*.axaml`, and `*.md` passed with no matches.
- [x] Dedicated validation lane `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~ControlScrollSurfacesReserveScrollbarGutters|FullyQualifiedName~TranscriptBubbleDensityResourcesApplyToRepresentativeBorders"` passed: 2 passed, 0 failed, 0 skipped.
- [x] Dedicated validation lane `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` passed: 809 passed, 0 failed.
- [x] Dedicated validation lane `dotnet test OpenCodeAvalonia.sln --filter "Risk=TranscriptRendering"` passed: 9 passed in controls tests; no matching tests in other assemblies.
- [x] Dedicated validation lane recorded manual GUI validation as not run because it is operator-owned/manual UI validation only unless explicitly delegated.

## Manual Blocker And Bypass Ledger

- No setup blocker recorded.
- Setup-only validation notes were superseded by the implementation validation recorded above.
- Build/test validation was run through targeted controls tests and the fast non-slow solution suite; GUI launch remains intentionally not run.
- Manual UI validation remains not run and operator-owned unless a later prompt explicitly authorizes that exact launch or manual validation route.
- Local task-branch handoff commit `8f9a332 fix: reserve code block scrollbar gutter` was created after implementation validation.
- Push, merge, cleanup, and staging unrelated files remain not run/out of scope for this implementation handoff.
- Manual implementation blocker status: no blocker remains for the code/test fix or local task-branch handoff commit.
- Dedicated validation review gap was limited to missing plan evidence; the dedicated validation results are now recorded above.
- No bypass, fake shim, placeholder, public API expansion, sample-only workaround, or GUI launch was used for the implementation.

## Risks

- Manual GUI validation was not run by design; automated headless control tests prove the shared control layout regression.
- Push, merge, cleanup, and manual GUI validation remain not run/out of scope; the code/test/plan implementation is locally committed at `8f9a332`.
