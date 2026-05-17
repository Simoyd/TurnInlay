# Composer Toolbar Alignment Fix Plan

Date: 2026-05-17

## Scope

Fix the visibly misaligned composer toolbar row where the compact agent/model selectors sat high relative to the Stop and Send buttons.

## Approach

- Keep the fix inside the reusable control because the affected toolbar belongs to `OpenCodeControl`.
- Center the compact inline selector controls within the wrap-panel line instead of changing product behavior, command wiring, or public contracts.
- Add a headless layout assertion covering the selector centers relative to the Stop/Send buttons.

## Done Ledger

| Item | Status | Evidence |
| --- | --- | --- |
| Locate affected toolbar row | Complete | `OpenCodeControl.axaml` composer action row contains `AgentPicker`, `RunTargetButton`, `CancelButton`, and `SubmitButton`. |
| Fix inline selector vertical alignment | Complete | `Button.inlineSelector` and `ComboBox.inlineSelector` now set `VerticalAlignment=Center`. |
| Add regression coverage | Complete | `ComposerShowsAgentSelectorBeforeRunTargetSelector` now asserts selector center Y alignment against Stop/Send. |
| Validate change | Complete | Targeted composer layout test, controls build/tests, and solution build/fast tests passed with sidecar ensure disabled as recorded below. |
| Commit task branch | Complete | This task-branch commit preserves the validated alignment fix; final response reports the commit hash. |

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Visual screenshot proof | Pixel-perfect confirmation of the user's exact local window/theme | Manual app run or screenshot from the operator environment | This environment can run headless tests but not verify the user's pictured desktop pixels directly | Use headless layout geometry assertions and report manual screenshot proof as not run unless requested | Not requested | Non-blocking | Run the app manually if exact pixel confirmation is required. |
| Debug sample sidecar ensure | Unqualified solution build/test with Debug sample sidecar provisioning | `bun` on PATH, plus a clean single sidecar ensure path | The environment lacks `bun`; the first unqualified solution build also hit a transient parallel sample PDB access/submodule-init race before the sidecar check settled | Use `-p:OpenCodeAvaloniaEnsureDevSidecar=false` for this UI-only proof; sidecar artifact validation is unrelated to the composer alignment change | Not requested | Non-blocking for this task | Run full sidecar provisioning only in an environment with `bun` when runtime artifact proof is in scope. |

## Validation Plan

- `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter ComposerShowsAgentSelectorBeforeRunTargetSelector`
- `dotnet build OpenCodeAvalonia.sln`
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`

## Validation Evidence

- Passed: `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter ComposerShowsAgentSelectorBeforeRunTargetSelector` (1/1 passed).
- Failed/blocked for this UI-only scope: unqualified `dotnet build OpenCodeAvalonia.sln && dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` failed during Debug sample sidecar ensure because `bun` is not installed; the same attempt also reported a transient Zellij sample PDB access issue during parallel build and initialized the `upstream/opencode` submodule at the recorded gitlink without dirtying parent state.
- Passed: `dotnet build src/OpenCodeAvalonia.Controls/OpenCodeAvalonia.Controls.csproj`.
- Passed: `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "Speed!=Slow"` (170/170 passed).
- Passed with explicit sidecar-ensure bypass: `dotnet build OpenCodeAvalonia.sln -m:1 -p:OpenCodeAvaloniaEnsureDevSidecar=false`.
- Passed with explicit sidecar-ensure bypass: `dotnet test OpenCodeAvalonia.sln -m:1 -p:OpenCodeAvaloniaEnsureDevSidecar=false --filter "Speed!=Slow"` (448/448 passed).
- Passed: `git diff --check` returned no whitespace errors.
- Not run: manual screenshot/app smoke proof in the user's desktop environment.
