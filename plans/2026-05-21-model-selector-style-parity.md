# 2026-05-21 Model Selector Style Parity

## Scope

Implement style parity between the fake model selector `RunTargetButton` and primary `AgentPicker` in the reusable `OpenCodeControl` composer. Work stays in the assigned WSL task worktree and does not launch interactive UI, change product/runtime contracts, push, merge, rebase, reset, or clean up the worktree.

## Done Ledger

- Created exclusive task worktree `/home/operator/source/repos/worktrees/OpenCodeAvalonia-model-selector-style` from fetched `origin/dev` on branch `ai/model-selector-style`.
- Read root `AGENTS.md` and loaded `worktree-flow` and `avalonia` skills before write edits.
- Inspected the composer XAML, selector styles, composer tests, UI snapshot runner, and UI snapshot playbook in the task worktree.
- Planned to remove the run-target-only closed chrome override and keep both selectors on the shared `composerSelector` styling path.
- Planned deterministic headless tests for normal and pointer-over parity between `AgentPicker` and `RunTargetButton`.
- Planned non-interactive UI snapshot targets for normal, agent-hover, and run-target-hover closed selector states.
- Removed the `runTargetSelector` class from `RunTargetButton` and deleted the run-target-only closed chrome override.
- Added template-part pointer-over style overrides for composer `Button` and `ComboBox` selectors so Fluent theme pointer-over visuals render the same dark background/border.
- Extended `ComposerBottomControlsUseComposerLocalDensityResources` to assert `AgentPicker` and `RunTargetButton` parity for normal styled properties and pointer-over rendered template chrome.
- Added UI snapshot targets `control-selector-parity-normal`, `control-selector-parity-agent-hover`, and `control-selector-parity-run-target-hover`, and documented them in the UI snapshot playbook.
- Ran focused control test `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter FullyQualifiedName~ComposerBottomControlsUseComposerLocalDensityResources`: passed.
- Ran selector parity snapshot capture `dotnet run --project tools/OpenCodeAvalonia.UiSnapshots -- --out .ui-snapshots --only control-selector-parity-normal,control-selector-parity-agent-hover,control-selector-parity-run-target-hover`: passed; generated ignored local PNGs and manifest under `.ui-snapshots/run-local/`.
- Visually reviewed the generated selector parity PNGs in this agent session; normal state shows both selectors without the old run-target pill, and hover captures show matching dark selector chrome on the hovered selector.
- Ran fast repo validation `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`: passed.
- Ran `git diff --check`: passed.

## Manual Blocker And Bypass Ledger

- Interactive DebugHost/ZellijSampleHost UI launch is out of scope by user instruction and repo policy; validation will use headless tests/snapshots only.
- Local task-branch commit is intentionally withheld because the user explicitly requested no commit in this implementation lane; a later handoff lane must create the durable task commit after review/validation.
- External AI/vision services are not used; visual evidence, if generated, will be local sanitized UI snapshot PNGs under ignored `.ui-snapshots/`.
