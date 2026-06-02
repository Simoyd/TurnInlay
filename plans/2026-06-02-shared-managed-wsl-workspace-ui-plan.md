# Shared Managed WSL Workspace UI Plan

Date: 2026-06-02

## Status

- Phase: planning / ready for implementation on `ai/wsl-windows-sidecar-investigation`.
- Branch context: this plan lives directly on the WSL branch after `ai/wsl-picker-plan` was merged/pushed into `origin/ai/wsl-windows-sidecar-investigation`, the local WSL worktree was fast-forwarded to `33000ee5c3577a550fe6d8f6d482c0767a8a0b5f`, and the merged child picker worktree/branch was removed.
- User correction: the prior DebugHost-first picker implementation is insufficient because Zellij SampleHost also needs the managed WSL distro picker and WSL UNC folder browse UX.
- Current recommendation: share fragile managed WSL workspace logic internally, keep visual layout host-owned, and implement the UX in Zellij SampleHost's workspace dialogs instead of creating a common visual control.
- Current confidence: high for internal shared logic plus host-owned UI; manual Windows picker proof remains required before stable native Browse WSL support claims.

## Human Decisions

Resolved by conversation:

- Both DebugHost and Zellij SampleHost should expose the managed WSL distro picker and WSL UNC browse UX.
- Work should continue directly on `ai/wsl-windows-sidecar-investigation`.
- The merged picker child worktree/branch should be removed when safe; this was completed before this plan was written.

Defaulted by xhigh investigation:

- Do not create a common visual Avalonia control for this slice. DebugHost has a persistent startup panel; Zellij has add/edit/pane-override workspace dialogs with different lifecycles.
- Share non-visual WSL workspace semantics, not shell layout.
- Keep first-slice distro support aligned with current runtime: `Ubuntu` and `Ubuntu-*` only, plus WSL2/non-root/Ubuntu identity validation.
- Do not expose a public `OpenCodeControl` or public runtime API for WSL picker UX.

## Goal

Make the managed Ubuntu WSL workspace picker/browse UX work consistently in both sample hosts:

1. Preserve the already-implemented DebugHost behavior.
2. Add equivalent Zellij SampleHost behavior in all relevant workspace dialogs.
3. Avoid duplicating fragile WSL command/path parsing logic between sample hosts.
4. Preserve host-owned layout/workflow and the reusable control/runtime product boundary.

## Non-Goals

- Do not create `samples/OpenCodeAvalonia.SampleOrchestration` or any equivalent sample orchestration layer.
- Do not expose sidecar endpoint/auth/process/cache internals.
- Do not add public `OpenCodeControl` APIs, public DTOs, or public runtime contracts for picker UX.
- Do not build a full custom Linux file picker/tree browser.
- Do not broaden managed WSL distro policy to arbitrary imported/renamed Ubuntu distros.
- Do not claim stable native WSL UNC picker support before manual Windows proof.

## Xhigh Investigation

Read-only xhigh investigation used before this plan:

| Lens | Session | Finding |
| --- | --- | --- |
| Shared WSL workspace UI architecture | `session-id-0528` | Put shared non-visual managed WSL workspace semantics in internal runtime support, keep Avalonia folder picker and visual layout host-owned, do not create a shared visual `UserControl` yet, and implement Zellij's add/edit/pane-override dialog flows explicitly. |

Key synthesis:

- The original DebugHost-only work was not wrong for the prior DebugHost-first default, but it does not satisfy the corrected user outcome.
- A common visual UI would overfit two different sample-host layouts and lifecycles.
- Shared internal logic is justified because WSL distro/path/UNC parsing and process validation are fragile and should not drift between DebugHost and Zellij.
- This shared logic should remain internal/non-public and must not become downstream host API by accident.

## Architecture Defaults

### Shared Logic

Move or extract the current DebugHost-local non-visual logic into internal runtime-owned helper code:

- distro name/input validation,
- WSL UNC parsing and Linux path conversion,
- WSL UNC suggestion creation,
- WSL distro discovery and validation command seam,
- Linux path validation command seam,
- process runner with hardened `wsl.exe` resolution, `ArgumentList`, output/time caps, cancellation cleanup, and no shell interpolation.

This should stay internal to the repo. If samples need access, use narrow `InternalsVisibleTo` for sample/test assemblies rather than public contracts.

### Host-Owned Visual UI

Keep each sample host responsible for its own layout and lifecycle:

- DebugHost keeps its startup panel fields/buttons and should be refactored to call the shared logic.
- Zellij SampleHost adds picker/browse/check behavior in its code-built workspace dialogs.
- Avalonia `StorageProvider`/folder picker calls remain host UI concerns, while WSL path parsing/validation is shared.

Do not build a shared `UserControl` in the first shared slice. Revisit only if both hosts converge on the same durable UI component after implementation.

### Zellij SampleHost Surfaces

Implement all relevant managed WSL workspace dialog flows, not just the screenshot path:

- add workspace dialog,
- edit workspace dialog,
- pane workspace override/start dialog.

The old behavior disables Windows/local browse for managed WSL. The new behavior should keep Windows/local browse disabled for Windows paths but enable a managed WSL browse/check path beside the Linux workspace field.

## Implementation Plan

1. Extract shared non-visual helpers.
   - Add internal runtime helper files for managed WSL workspace input, UNC path parsing/suggestion, discovery, and path validation.
   - Keep helpers non-public and documented as internal in-repo sample/runtime integration support.
   - Add or update `InternalsVisibleTo` only as needed for DebugHost, Zellij SampleHost, and tests.
2. Refactor DebugHost.
   - Replace DebugHost-local helper usage with shared internal helpers.
   - Preserve current DebugHost UI and behavior.
   - Keep existing DebugHost tests passing, moving pure helper tests to runtime tests if ownership moves.
3. Implement Zellij SampleHost UX.
   - Add discovered distro selector/refresh affordance while preserving manual authority entry.
   - Add `Browse WSL...` and `Check path` for managed WSL Linux workspace fields.
   - Use `StorageProvider.CanPickFolder` and best-effort WSL UNC start locations.
   - Convert picker results to Linux paths, validate through shared helper, and apply atomically only after validation.
   - If the selected UNC distro differs and is valid, update the authority/distro field.
   - Preserve unchanged fields on cancel, null local path, picker failure, invalid UNC, invalid distro, missing path, timeout, or stale async completion.
4. Update docs and plans.
   - Update `docs/architecture/current-state.md` to say both sample hosts expose the managed WSL picker/browse convenience once implemented.
   - Update `docs/architecture/repo-map.md` if new runtime helper files need wayfinding.
   - Update the prior picker plan's done/blocker ledger if implementation changes its status.
5. Validate and commit.
   - Run focused runtime/helper, DebugHost, and Zellij tests.
   - Run full fast suite.
   - Keep manual Windows picker/live WSL proof as open blockers unless explicitly performed by an operator.

## Expected Files To Touch

Likely:

- `src/OpenCodeAvalonia.Runtime/*ManagedWsl*` new internal helper files or existing internal runtime WSL helper files.
- `src/OpenCodeAvalonia.Runtime/AssemblyInfo.cs` if friend access is needed.
- `samples/OpenCodeAvalonia.DebugHost/DebugHostManagedWslInput.cs`.
- `samples/OpenCodeAvalonia.DebugHost/DebugHostManagedWslWorkspaceService.cs`.
- `samples/OpenCodeAvalonia.DebugHost/DebugHostWslUncPath.cs`.
- `samples/OpenCodeAvalonia.DebugHost/MainWindow.axaml.cs`.
- `samples/OpenCodeAvalonia.ZellijSampleHost/MainWindow.cs`.
- `tests/OpenCodeAvalonia.Runtime.Tests/*ManagedWsl*` or equivalent focused helper tests.
- `tests/OpenCodeAvalonia.DebugHost.Tests/DebugHostManagedWslTests.cs`.
- `tests/OpenCodeAvalonia.ZellijSampleHost.Tests/ZellijSampleHostTests.cs`.
- `docs/architecture/current-state.md`.
- `docs/architecture/repo-map.md` if new helper paths are added.
- `plans/2026-06-02-managed-wsl-distro-picker-unc-browse-plan.md` and this plan.

Avoid unless a real blocker appears:

- `src/OpenCodeAvalonia.Controls` public surface.
- `src/OpenCodeAvalonia.Core` public DTOs/contracts.
- `docs/reference/control-contract.md`.
- `samples/OpenCodeAvalonia.SampleOrchestration` or equivalent shared sample orchestration layer.
- Any official/ambient sidecar fallback or manual WSL external-server route.

## Acceptance Criteria

- DebugHost keeps the current managed WSL picker/browse/check behavior after refactor.
- Zellij SampleHost exposes managed WSL distro picker/manual authority fallback, `Browse WSL...`, and `Check path` in all three relevant workspace dialog flows.
- Zellij no longer treats managed WSL browse as disabled; existing tests asserting disabled browse are replaced with positive managed WSL browse behavior.
- Non-WSL UNC paths, drive paths, malformed paths, invalid distro names, WSL1, root default user, non-Ubuntu identity, missing directories, timeouts, cancel/null picker results, and picker exceptions preserve existing fields and show recoverable status.
- Valid `\\wsl.localhost\Ubuntu\home\user\repo`, `\\wsl$\Ubuntu-24.04\home\user\repo`, and accepted extended UNC inputs apply distro plus Linux path.
- Different valid distro selected through UNC updates the Zellij authority/distro field.
- Manual distro/path entry remains first-class in both hosts.
- No sidecar/provisioning path is used for discovery, browse, or path validation.
- Public control/runtime contracts do not change.

## Validation Strategy

Source validation:

- Shared helper tests for distro/input validation, UNC parser/suggestion, Linux path conversion, cancellation, command timeouts, WSL1/root/non-Ubuntu rejection, missing directory, canonicalization, and no sidecar/provisioning command use.
- DebugHost regression tests for existing picker/dropdown/browse/check/config mapping behavior.
- Zellij tests for add workspace, edit workspace, and pane override/start managed WSL dialogs.
- Stale async tests for Zellij browse/check/refresh flows.
- `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj -m:1` or narrower helper filter when added.
- `dotnet test tests/OpenCodeAvalonia.DebugHost.Tests/OpenCodeAvalonia.DebugHost.Tests.csproj -m:1`.
- `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj -m:1`.
- `dotnet build OpenCodeAvalonia.sln -m:1`.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1`.
- Docs validation: `git diff --check`, conflict-marker scan, and targeted stale wording scan for managed WSL picker/browse/manual-proof claims.

Manual proof before stable claim:

- Open DebugHost and Zellij SampleHost on Windows.
- Browse to an actual `\\wsl.localhost\<UbuntuDistro>\home\...` folder.
- Verify distro/path fields update correctly.
- Verify cancel/failure preserves fields.
- Verify managed WSL startup from selected Linux path after picker UX proof.

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Native Windows picker behavior over WSL UNC in both hosts | Stable Browse WSL support claim | Manual Windows proof on target environment | Agents must not launch GUI/Windows picker by default and Linux CI cannot prove Shell provider behavior | Source/fake tests plus typed fallback until manual proof | Not accepted | Open manual proof | Run manual DebugHost and Zellij picker smoke before claiming stable support. |
| Live WSL distro/path proof | Live distro accuracy and path validation | Installed WSL2 Ubuntu distro with non-root default user | App must not install WSL/Ubuntu; live proof is environment-specific | Fake command tests plus manual proof later | Existing managed WSL prerequisite accepted | External prerequisite | Validate source behavior first, manual WSL proof later. |
| Shared helper location | Product boundary | None currently | xhigh default is internal runtime helper; public API would be a product decision | Use internal runtime helpers/friend access, not public contracts | Defaulted by investigation | Clear | Implement internal shared logic unless code review finds a blocker. |

## Done Ledger

- [x] Confirmed the screenshot mismatch was Zellij SampleHost, not a bad merge.
- [x] Fast-forwarded local `ai/wsl-windows-sidecar-investigation` worktree to pushed WSL tip `33000ee5c3577a550fe6d8f6d482c0767a8a0b5f`.
- [x] Verified `ai/wsl-picker-plan` was contained in the WSL branch.
- [x] Removed the merged child picker worktree and deleted local branch `ai/wsl-picker-plan` after deinitializing its clean submodule checkout and using the documented force fallback for a submodule-containing worktree.
- [x] Ran xhigh read-only investigation `session-id-0528` for the proper shared/common implementation strategy.
- [x] Recorded the recommended shared-logic/host-owned-UI plan for the follow-up implementation.
