# Shared Managed WSL Workspace UI Plan

Date: 2026-06-02

## Status

- Phase: Zellij common-picker wiring and pane chrome retarget implementation slice is implemented and validated locally on `ai/wsl-windows-sidecar-investigation`; manual Windows picker proof and live WSL proof remain blocked/not run.
- Branch context: this plan lives directly on the WSL branch after `ai/wsl-picker-plan` was merged/pushed into `origin/ai/wsl-windows-sidecar-investigation`, the local WSL worktree was fast-forwarded to `33000ee5c3577a550fe6d8f6d482c0767a8a0b5f`, and the merged child picker worktree/branch was removed.
- User corrections: the prior DebugHost-first picker implementation is insufficient because Zellij SampleHost also needs the managed WSL distro picker and WSL UNC folder browse UX; the picker UI should be a common component rather than each host having a custom/special copy; and Zellij's pane chrome/session menu must keep a usable workspace-change affordance when a managed WSL pane is not started or has failed before a user prompt.
- Current recommendation: build one shared sample-host managed WSL workspace picker component backed by shared internal runtime semantics. DebugHost and Zellij should embed/adapt the same picker component, while each host still owns apply/cancel/start/switch lifecycle.
- Current confidence: high for shared sample-host UI plus internal shared runtime semantics after five read-only max-confidence lanes and the final validation lane; manual Windows picker proof remains required before stable native Browse WSL support claims.
- Human decisions after max-confidence synthesis: none. Conservative defaults are recorded below; if later scope requires a pane action to reset the global built-in sidecar fail-stop latch, that is a separate explicit product/sample-host decision.

## Human Decisions

Resolved by conversation:

- Both DebugHost and Zellij SampleHost should expose the managed WSL distro picker and WSL UNC browse UX.
- The distro/path/browse/check UI should be common rather than custom-special per host.
- Zellij's individual-pane chrome/menu workspace action must not strand a not-started/startup-failed managed WSL pane with no way to change distro/path again.
- Work should continue directly on `ai/wsl-windows-sidecar-investigation`.
- The merged picker child worktree/branch should be removed when safe; this was completed before this plan was written.

Defaults retained from xhigh investigation unless superseded by the user correction:

- Share non-visual WSL workspace semantics and make the picker UI common, but do not let the common component own host-specific apply/start/switch/cancel policy.
- Keep first-slice distro support aligned with current runtime: `Ubuntu` and `Ubuntu-*` only, plus WSL2/non-root/Ubuntu identity validation.
- Do not expose a public `OpenCodeControl` or public runtime API for WSL picker UX.

## Goal

Make the managed Ubuntu WSL workspace picker/browse UX work consistently in both sample hosts:

1. Preserve the already-implemented DebugHost behavior.
2. Add equivalent Zellij SampleHost behavior in all relevant workspace dialogs.
3. Replace custom-special picker UI with one shared sample-host picker component that both hosts use.
4. Avoid duplicating fragile WSL command/path parsing logic between sample hosts.
5. Fix Zellij pane chrome/session-menu workspace change availability so not-started/startup-failed managed WSL panes can be retargeted.
6. Preserve host-owned apply/start/switch workflow and the reusable control/runtime product boundary.

## Non-Goals

- Do not create `samples/OpenCodeAvalonia.SampleOrchestration` or any equivalent sample orchestration layer.
- Do not let the shared picker component become a sample orchestration engine. It may own picker state, browse/check actions, status text, and validated output; it must not own pane/session lifecycle, runtime startup, workspace persistence, shell recovery, or pane switching policy.
- Do not expose sidecar endpoint/auth/process/cache internals.
- Do not add public `OpenCodeControl` APIs, public DTOs, or public runtime contracts for picker UX.
- Do not build a full custom Linux file picker/tree browser.
- Do not broaden managed WSL distro policy to arbitrary imported/renamed Ubuntu distros.
- Do not claim stable native WSL UNC picker support before manual Windows proof.

## Xhigh Investigation

Read-only xhigh investigation used before this plan:

| Lens | Session | Finding |
| --- | --- | --- |
| Shared WSL workspace UI architecture | `session-id-0528` | Put shared non-visual managed WSL workspace semantics in internal runtime support, keep Avalonia folder picker and visual layout host-owned, do not create a shared visual `UserControl` yet, and implement Zellij's add/edit/pane-override dialog flows explicitly. User later clarified that the picker UI should also be common, so the plan now supersedes the no-common-visual default with a shared sample-host picker component that still leaves apply/start/switch lifecycle host-owned. |
| Zellij pane chrome workspace action investigation | local source inspection | The pane chrome/session menu builds `Change workspace...` from `UpdatePaneToolbarDetail`; both visibility and enablement depend on `IsWorkspaceSwitchAvailable`, which currently requires `pane.IsStarted` and no recorded user prompt. `ChangePaneWorkspaceAsync` blocks on the same predicate. This hides or disables the only pane-level retargeting affordance for not-started/startup-failed managed WSL panes, exactly matching the screenshot. |
| Product boundary and placement | `session-id-0527` | Internal runtime helpers plus a narrow sample-host common picker component are boundary-safe; avoid product `OpenCodeControl`/`OpenCodeWorkspaceSelector` surface growth and avoid sample orchestration. |
| Avalonia UI and testability | `session-id-0526` | Prefer one real sample-common `UserControl`, a result/status-shaped fakeable folder picker boundary, explicit accessibility metadata, and separate Zellij predicates. Flagged global runtime fail-stop reset as a scope decision if required. |
| Managed WSL runtime/security semantics | `session-id-0525` | Keep picker discovery/path checks separate from sidecar provisioning/resolution, reuse hardened WSL executable/environment defaults, and do not turn pane retargeting into an implicit global fail-stop reset. |
| Zellij pane/workspace state | `session-id-0524` | Retarget not-started/startup-failed/configuration-blocked panes by updating target/config state while preserving exact-session safety; use the pane's owning tab, not `ActiveTab`, when opening/applying pane workspace dialogs. |
| Validation/docs/handoff | `session-id-0523` | Keep manual Windows/WSL proof as blockers, condition `Risk=RuntimeSidecar` on whether sidecar acquisition/provisioning seams are touched, update repo-map/current-state/product-boundary as needed, and add a supersession note to the prior picker plan. |

Key synthesis:

- The original DebugHost-only work was not wrong for the prior DebugHost-first default, but it does not satisfy the corrected user outcome.
- A common visual UI is now the desired user outcome, but it must stay as a bounded sample-host picker component. It should not own Zellij pane/session semantics or DebugHost startup semantics.
- Shared internal logic is justified because WSL distro/path/UNC parsing and process validation are fragile and should not drift between DebugHost and Zellij.
- This shared logic should remain internal/non-public and must not become downstream host API by accident.
- Zellij's current pane workspace action conflates two separate concepts: whether the pane chrome should offer workspace editing, and whether a started pane can be immediately switched without losing a recorded user conversation. The fix must separate those concerns.
- The max-confidence default is **no implicit global fail-stop reset** from pane chrome. Retargeting a startup-failed pane means the operator can correct pane target/configuration state and see clear guidance; a latched built-in sidecar manager startup failure still requires an explicit host-level reset path or app restart unless a later user decision promotes reset UX.
- If a sample-common project is added, prefer one narrow friend assembly path for runtime internals over broad friend access to both sample hosts. Keep the component's own public surface sample DTOs/simple result types, not runtime-internal helper types.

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

Avoid sharing runtime internals broadly just to support the UI. Preferred implementation shape is runtime-internal non-visual helpers consumed by a narrow sample-common picker assembly, with sample hosts depending on the sample-common picker rather than each directly reaching into every internal helper. Runtime helpers must not reference Avalonia.

### Shared Sample-Host Picker UI

Create one common managed WSL workspace picker UI component for the two sample hosts.

Recommended shape:

- a sample-host shared Avalonia component such as `ManagedWslWorkspacePicker` with code-built UI or AXAML, whichever fits project conventions with the least ceremony,
- a thin state/result model for target kind, distro/authority, Linux path, browse/check status, warnings, and validation result,
- an injected/fakeable folder-picker boundary so tests do not require native UI,
- shared internal runtime helper calls for distro/path/UNC validation,
- no ownership of host apply/cancel/start/switch behavior.
- explicit accessibility metadata for distro/path fields, refresh/browse/check buttons, warnings, and status text,
- stale async protection so refresh/browse/check results cannot mutate a dialog after target mode, distro, path, pane, or dialog instance changed.

Location default:

- Prefer a small sample-host shared UI support project/folder, for example `samples/OpenCodeAvalonia.SampleHostCommon`, if implementation can keep it strictly UI-only.
- This is not `SampleOrchestration`: it must not contain session orchestration, runtime startup policy, shell persistence, workspace recovery, pane switching, or business workflow.
- If a new project proves too heavy for the slice, use shared source-included files under a clearly named sample-host common folder and document the compromise. Avoid duplicating the component separately in DebugHost and Zellij.
- Do not repurpose public product UI such as `OpenCodeWorkspaceSelector` for this picker.

### Host-Owned Lifecycle

Keep each sample host responsible for when and how a validated picker result is applied:

- DebugHost embeds the common picker in its startup panel and maps the picker result into its existing pending runtime configuration.
- Zellij embeds the common picker in add workspace, edit workspace, and pane override/start dialogs.
- Zellij decides whether a picker result changes a workspace default, adds a workspace, retargets a not-started pane, or switches/resets a started pane.
- Avalonia `StorageProvider`/folder picker calls may live in the shared picker component if kept fakeable and UI-only; WSL command/path semantics should use shared runtime helpers.

Do not put this picker component on `OpenCodeControl`, and do not expose it as a host-facing product API.

### Zellij SampleHost Surfaces

Implement all relevant managed WSL workspace dialog flows, not just the screenshot path:

- add workspace dialog,
- edit workspace dialog,
- pane workspace override/start dialog.

The old behavior disables Windows/local browse for managed WSL. The new behavior should keep Windows/local browse disabled for Windows paths but enable a managed WSL browse/check path beside the Linux workspace field.

### Zellij Pane Chrome / Workspace Selector Fix

The current pane chrome/session menu has a separate workspace detail surface with a `Change workspace...` button. This button is the only visible way to retarget an individual pane from the chrome/menu, but it is currently tied to `IsWorkspaceSwitchAvailable`:

- `UpdatePaneToolbarDetail` sets the button `IsVisible` and `IsEnabled` from `IsWorkspaceSwitchAvailable`.
- `IsWorkspaceSwitchAvailable` currently requires `!pane.IsOperationInProgress`, `!pane.HasRecordedUserPrompt`, and `pane.IsStarted`.
- `ChangePaneWorkspaceAsync` blocks on the same predicate.

This strands panes in common recovery/configuration states:

- not started,
- startup failed,
- configuration blocked,
- managed WSL target/path wrong before any user prompt,
- host-provided session state showing workspace details but no usable retarget button.

Fix direction:

- Separate **workspace edit affordance availability** from **immediate running-session switch eligibility**.
- Keep `Change workspace...` visible in the pane chrome/menu whenever the pane exists and workspace actions are not globally blocked by shutdown/removal; disable only during in-progress pane operations/removal, with clear status/help if necessary.
- Allow retargeting not-started/startup-failed/configuration-blocked panes before any recorded user prompt. This should update pane workspace override/reference/runtime configuration and clear relevant startup failure state without requiring a reset of a nonexistent running session.
- Preserve the safety rule for panes with recorded user prompts: do not silently switch a live conversation to a different workspace. The button should not disappear; it should either open a dialog that explains the restriction or show status directing the operator to `/new`/clear the pane before immediate switch.
- Started panes without recorded user prompts can keep the existing reset/start switch path.
- Existing tests that assert the button disappears after recorded user prompt or startup failure should be replaced with tests for visible-but-blocked or visible-and-retargetable behavior as appropriate.
- Not-started/startup-failed/configuration-blocked retargeting must not be implemented by simply relaxing `IsWorkspaceSwitchAvailable`, because the existing change path applies the target and starts the pane. Add a separate retarget path that can update the pane target/configuration and remain off when required.
- When a pane target changes before start, preserve exact-session safety by clearing stale restored session id, restored binding, persisted session run target, and current-run session facts that no longer match the target.
- Use the pane's owning workspace/tab for pane override dialogs and application, not the current active tab if the pane belongs elsewhere.
- Clear only pane-local failure/configuration state that the new validated target actually resolves. Do not call `OpenCodeRuntime.ResetBuiltInSidecarStartupFailure()` implicitly from this pane action and do not promise successful restart after a latched built-in sidecar manager fail-stop.
- Prompt-safety checks should include submitted/current-run activity where the sample tracks it, not only completed recorded prompts, unless implementation proves the narrower predicate is safe.

## Implementation Plan

1. Extract shared non-visual helpers.
   - Add internal runtime helper files for managed WSL workspace input, UNC path parsing/suggestion, discovery, and path validation.
   - Keep helpers non-public and documented as internal in-repo sample/runtime integration support.
   - Add or update `InternalsVisibleTo` only as needed for DebugHost, Zellij SampleHost, and tests.
2. Add the shared sample-host picker component.
   - Create one common managed WSL workspace picker UI component that exposes current target/distro/path state and a validated result.
   - Include distro selector/manual entry, refresh, Linux path entry, `Browse WSL...`, `Check path`, warnings, and recoverable status text.
   - Keep the component fakeable for folder picking and command/validation seams.
   - Keep the component lifecycle-neutral: it does not apply to a pane, start a runtime, save shell state, or decide whether a running pane may switch.
   - Include accessibility names/help/status semantics and stale async guards.
3. Refactor DebugHost.
   - Replace the DebugHost-specific picker widgets and helper usage with the shared picker component and shared internal helpers.
   - Preserve current DebugHost behavior and startup configuration mapping.
   - Keep existing DebugHost tests passing, moving pure helper tests to runtime/common picker tests if ownership moves.
4. Implement Zellij SampleHost UX.
   - Embed the common picker component in add workspace, edit workspace, and pane workspace override/start dialogs.
   - Convert picker results to Zellij workspace references and apply atomically only after validation.
   - If the selected UNC distro differs and is valid, update the authority/distro value.
   - Preserve unchanged fields on cancel, null local path, picker failure, invalid UNC, invalid distro, missing path, timeout, or stale async completion.
   - Validate manual typed distro/path entry before applying; do not require native browse as the only valid path.
5. Fix Zellij pane chrome workspace action availability.
   - Replace the single `IsWorkspaceSwitchAvailable` gate with narrower predicates, such as edit-affordance visibility, started-pane immediate-switch eligibility, and not-started-pane retarget eligibility.
   - Keep `Change workspace...` visible from the pane chrome/session menu for not-started and startup-failed panes.
   - Let not-started/startup-failed panes retarget without reset and without requiring `pane.IsStarted`.
   - Keep recorded-user-prompt safety explicit and visible rather than hiding the button.
   - For startup-failed panes, retarget state without implicitly resetting the global runtime fail-stop latch; surface guidance when a later start remains blocked by that latch.
   - Use the owning tab/workspace for pane dialog state and clear stale exact-session binding/run-target facts on target change.
6. Update docs and plans.
   - Update `docs/architecture/current-state.md` to say both sample hosts expose the managed WSL picker/browse convenience once implemented.
   - Update `docs/architecture/repo-map.md` if new runtime helper files need wayfinding.
   - Update `docs/architecture/product-boundary.md` if a new sample-common project changes documented sample placement/boundary wording.
   - Update the prior picker plan's done/blocker ledger if implementation changes its status.
   - Add a supersession note to the prior picker plan so it no longer implies DebugHost-first-only scope is sufficient.
7. Validate and commit.
   - Run focused runtime/helper, DebugHost, and Zellij tests.
   - Run full fast suite.
   - Keep manual Windows picker/live WSL proof as open blockers unless explicitly performed by an operator.

## Expected Files To Touch

Likely:

- `src/OpenCodeAvalonia.Runtime/*ManagedWsl*` new internal helper files or existing internal runtime WSL helper files.
- `src/OpenCodeAvalonia.Runtime/AssemblyInfo.cs` if friend access is needed.
- `samples/OpenCodeAvalonia.SampleHostCommon/*` or equivalent shared sample-host UI component files if a new sample-host common support project/folder is used.
- `samples/OpenCodeAvalonia.SampleHostCommon/OpenCodeAvalonia.SampleHostCommon.csproj` and solution/project references if a new project is used.
- `samples/OpenCodeAvalonia.DebugHost/DebugHostManagedWslInput.cs`.
- `samples/OpenCodeAvalonia.DebugHost/DebugHostManagedWslWorkspaceService.cs`.
- `samples/OpenCodeAvalonia.DebugHost/DebugHostWslUncPath.cs`.
- `samples/OpenCodeAvalonia.DebugHost/MainWindow.axaml.cs`.
- `samples/OpenCodeAvalonia.DebugHost/MainWindow.axaml` if embedding the shared component changes the startup panel markup.
- `samples/OpenCodeAvalonia.ZellijSampleHost/MainWindow.cs`.
- `samples/OpenCodeAvalonia.DebugHost/OpenCodeAvalonia.DebugHost.csproj` and `samples/OpenCodeAvalonia.ZellijSampleHost/OpenCodeAvalonia.ZellijSampleHost.csproj` if they reference a shared sample-host UI project or linked files.
- `tests/OpenCodeAvalonia.SampleHostCommon.Tests/*` if a common picker test project is added.
- `tests/OpenCodeAvalonia.Runtime.Tests/*ManagedWsl*` or equivalent focused helper tests.
- `tests/OpenCodeAvalonia.DebugHost.Tests/DebugHostManagedWslTests.cs`.
- `tests/OpenCodeAvalonia.ZellijSampleHost.Tests/ZellijSampleHostTests.cs`.
- `docs/architecture/current-state.md`.
- `docs/architecture/repo-map.md` if new helper paths are added.
- `OpenCodeAvalonia.sln` if a shared sample-host common project/test project is added.
- `plans/2026-06-02-managed-wsl-distro-picker-unc-browse-plan.md` and this plan.

Avoid unless a real blocker appears:

- `src/OpenCodeAvalonia.Controls` public surface.
- `src/OpenCodeAvalonia.Core` public DTOs/contracts.
- `docs/reference/control-contract.md`.
- `samples/OpenCodeAvalonia.SampleOrchestration` or equivalent shared sample orchestration layer.
- Any common component that owns pane/session lifecycle, runtime startup, shell-state persistence/recovery, model/provider behavior, or broader workspace management beyond the picker fields/actions.
- Any official/ambient sidecar fallback or manual WSL external-server route.

## Acceptance Criteria

- DebugHost keeps the current managed WSL picker/browse/check behavior after refactor.
- DebugHost and Zellij render/use the same managed WSL picker UI component or shared source component for distro/manual entry, refresh, Linux path, `Browse WSL...`, and `Check path`.
- Zellij SampleHost exposes managed WSL distro picker/manual authority fallback, `Browse WSL...`, and `Check path` in all three relevant workspace dialog flows.
- Zellij no longer treats managed WSL browse as disabled; existing tests asserting disabled browse are replaced with positive managed WSL browse behavior.
- Zellij pane chrome/session menu keeps `Change workspace...` visible for not-started and startup-failed panes and allows retargeting when there is no recorded user prompt.
- Zellij pane chrome/session menu does not silently switch a pane after a recorded user prompt; it keeps a visible affordance with clear blocked guidance or requires the existing `/new`/clear path before immediate switch.
- A not-started or configuration-blocked managed WSL pane with the wrong distro/path can be corrected from the pane chrome/menu without app restart.
- A startup-failed managed WSL pane keeps a visible retarget affordance and can update its pane target/configuration from the pane chrome/menu. If the failure latched the built-in sidecar manager fail-stop, the sample must not silently reset it; a later start remains blocked until explicit host-level reset/app restart, with clear guidance.
- Non-WSL UNC paths, drive paths, malformed paths, invalid distro names, WSL1, root default user, non-Ubuntu identity, missing directories, timeouts, cancel/null picker results, and picker exceptions preserve existing fields and show recoverable status.
- Valid `\\wsl.localhost\Ubuntu\home\user\repo`, `\\wsl$\Ubuntu-24.04\home\user\repo`, and accepted extended UNC inputs apply distro plus Linux path.
- Different valid distro selected through UNC updates the Zellij authority/distro field.
- Manual distro/path entry remains first-class in both hosts.
- No sidecar/provisioning path is used for discovery, browse, or path validation.
- Public control/runtime contracts do not change.

## Validation Strategy

Source validation:

- Shared helper tests for distro/input validation, UNC parser/suggestion, Linux path conversion, cancellation, command timeouts, WSL1/root/non-Ubuntu rejection, missing directory, canonicalization, and no sidecar/provisioning command use.
- Shared picker component tests for manual entry, distro selection/refresh, browse/check status, cancel/null/exception unchanged behavior, and fake validation result application.
- Shared picker component tests for accessibility names/help/status metadata and stale async browse/check/refresh behavior.
- DebugHost regression tests for existing picker/dropdown/browse/check/config mapping behavior.
- Zellij tests for add workspace, edit workspace, and pane override/start managed WSL dialogs.
- Zellij pane chrome/session menu tests for not-started retarget, startup-failed retarget, recorded-user-prompt visible blocked guidance, and started/no-prompt switch behavior.
- Stale async tests for Zellij browse/check/refresh flows.
- Zellij tests for owning-tab pane dialog behavior when the target pane is not in the active tab, stale exact-session binding/run-target clearing on target change, and fail-stop guidance without implicit global reset.
- `dotnet test tests/OpenCodeAvalonia.SampleHostCommon.Tests/OpenCodeAvalonia.SampleHostCommon.Tests.csproj -m:1` if a common picker test project is added.
- `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj -m:1` or narrower helper filter when added.
- `dotnet test tests/OpenCodeAvalonia.DebugHost.Tests/OpenCodeAvalonia.DebugHost.Tests.csproj -m:1`.
- `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj -m:1`.
- `dotnet build OpenCodeAvalonia.sln -m:1`.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1`.
- Run `Risk=RuntimeSidecar` only if implementation changes managed WSL acquisition/provisioning/sidecar startup seams; if the slice only extracts picker/input helpers and proves no sidecar/provisioning path is used, record `Risk=RuntimeSidecar` as not applicable for that slice.
- Docs validation: `git diff --check`, conflict-marker scan, and targeted stale wording scan for managed WSL picker/browse/manual-proof claims.

Manual proof before stable claim:

- Open DebugHost and Zellij SampleHost on Windows.
- Browse to an actual `\\wsl.localhost\<UbuntuDistro>\home\...` folder.
- Verify distro/path fields update correctly.
- Verify cancel/failure preserves fields.
- Verify managed WSL startup from selected Linux path after picker UX proof.

## Final Validation Evidence

Validation lane `session-id-0522` reported these final local results:

- `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~OpenCodeManagedWslWorkspaceSupportTests" -m:1`: passed, 8 tests.
- `dotnet test tests/OpenCodeAvalonia.DebugHost.Tests/OpenCodeAvalonia.DebugHost.Tests.csproj -m:1`: passed on final rerun, 69 tests.
- `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj -m:1`: initially failed with Avalonia headless dispatcher ownership errors, then passed after a scoped shared headless test harness fix, 187 tests.
- `dotnet build OpenCodeAvalonia.sln -m:1`: passed, 0 warnings, 0 errors.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1`: passed; Core 16, Runtime 468, Controls 316, DebugHost 69, Zellij SampleHost 187, LspBroker 13.
- `git diff --check`: passed.
- Conflict-marker scan for changed tracked source/docs files: passed.

Manual proof remains intentionally open:

- Native Windows picker behavior over WSL UNC in DebugHost and Zellij SampleHost: not run/blocked on operator GUI proof.
- Live WSL distro/path proof: not run/blocked on an available Windows + WSL2 Ubuntu environment and explicit operator validation.
- Stable native `Browse WSL...` support must not be claimed until the Windows picker proof passes.

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Native Windows picker behavior over WSL UNC in both hosts | Stable Browse WSL support claim | Manual Windows proof on target environment | Agents must not launch GUI/Windows picker by default and Linux CI cannot prove Shell provider behavior | Source/fake tests plus typed fallback until manual proof | Not accepted | Open manual proof; not run in final validation lane | Run manual DebugHost and Zellij picker smoke before claiming stable support. |
| Live WSL distro/path proof | Live distro accuracy and path validation | Installed WSL2 Ubuntu distro with non-root default user | App must not install WSL/Ubuntu; live proof is environment-specific | Fake command tests plus manual proof later | Existing managed WSL prerequisite accepted | External prerequisite; not run in final validation lane | Run live Windows + WSL2 Ubuntu proof only after explicit operator authorization and environment availability. |
| Shared helper location | Product boundary | None currently | xhigh default is internal runtime helper; public API would be a product decision | Use internal runtime helpers/friend access, not public contracts | Defaulted by investigation | Clear | Implement internal shared logic unless code review finds a blocker. |
| Shared picker UI location | Product boundary and sample orchestration risk | None currently | User wants common UI, but repo rejects broad sample orchestration | Create a narrow sample-host common picker component/project or shared-source component that owns only picker UI/state/actions, not pane/session orchestration | Accepted by conversation on 2026-06-02 | Clear | Implement common UI component and document it as sample-host picker support, not product API. |
| Pane workspace retarget after recorded user prompt | Conversation/workspace safety | None currently | Switching a live conversation workspace can violate session identity expectations | Keep action visible but block immediate switch with clear guidance unless pane is cleared/new; allow retarget for not-started/startup-failed panes with no recorded user prompt | Existing safety retained | Clear | Separate edit affordance from immediate switch eligibility in implementation. |
| Startup-failed pane global fail-stop reset | Runtime fail-stop safety and cross-pane side effects | Explicit user/product decision only if pane action must reset global built-in sidecar fail-stop | Resetting the built-in sidecar manager latch affects more than one pane and current docs say Zellij hides retry/reset after runtime startup failure | Default to retarget-only plus clear guidance; do not call `OpenCodeRuntime.ResetBuiltInSidecarStartupFailure()` implicitly | Not requested; conservative default chosen | Clear for current scope | Implement no implicit global reset. Ask only if later scope requires guaranteed retry after latched runtime failure. |

## Done Ledger

- [x] Confirmed the screenshot mismatch was Zellij SampleHost, not a bad merge.
- [x] Fast-forwarded local `ai/wsl-windows-sidecar-investigation` worktree to pushed WSL tip `33000ee5c3577a550fe6d8f6d482c0767a8a0b5f`.
- [x] Verified `ai/wsl-picker-plan` was contained in the WSL branch.
- [x] Removed the merged child picker worktree and deleted local branch `ai/wsl-picker-plan` after deinitializing its clean submodule checkout and using the documented force fallback for a submodule-containing worktree.
- [x] Ran xhigh read-only investigation `session-id-0528` for the proper shared/common implementation strategy.
- [x] Recorded the recommended shared-logic/host-owned-UI plan for the follow-up implementation.
- [x] Recorded user correction that the picker UI itself should be common, superseding the earlier no-common-visual default.
- [x] Investigated Zellij pane chrome/session menu workspace action gating: `UpdatePaneToolbarDetail` and `ChangePaneWorkspaceAsync` currently depend on `IsWorkspaceSwitchAvailable`, which requires `pane.IsStarted` and no recorded user prompt.
- [x] Added plan scope to fix Zellij workspace selector/change-workspace availability for not-started/startup-failed managed WSL panes and keep recorded-prompt safety visible instead of disappearing.
- [x] Ran five read-only max-confidence review lanes: product boundary/placement (`session-id-0527`), Avalonia UI/testability (`session-id-0526`), managed WSL runtime/security semantics (`session-id-0525`), Zellij pane/workspace state (`session-id-0524`), and validation/docs/handoff (`session-id-0523`).
- [x] Synthesized max-confidence findings into conservative defaults: shared UI is a narrow sample-common picker, runtime helpers stay internal and Avalonia-free, Zellij retarget does not imply global runtime fail-stop reset, owning-tab and exact-session binding safety are explicit implementation requirements, and manual Windows/WSL proof remains blocked.
- [x] First behavior-preserving slice extracted DebugHost-local non-visual managed WSL input/UNC/discovery/check/process semantics into internal Avalonia-free runtime helper support, added narrow `samples/OpenCodeAvalonia.SampleHostCommon` managed WSL picker UI support, refactored DebugHost to embed the common picker, and kept Zellij dialog/chrome wiring out of this slice.
- [x] Wired the common `ManagedWslWorkspacePicker` into Zellij add-workspace, workspace editor, and pane workspace dialogs with manual typed distro/path validation through the picker service before apply.
- [x] Split Zellij pane workspace edit affordance visibility from running-session switch eligibility and added inactive-pane retargeting that updates target/runtime configuration without starting the pane or resetting the global built-in sidecar fail-stop latch.
- [x] Updated focused Zellij tests for common picker presence, manual apply validation, visible prompt-block guidance, startup-failed retarget, and configuration-blocked managed WSL retarget/session-fact clearing.
- [x] Completed the shared-helper/common-picker implementation lane: internal Avalonia-free runtime managed WSL input/UNC/discovery/check helpers, narrow `samples/OpenCodeAvalonia.SampleHostCommon` picker support, and DebugHost refactor are present in the WSL branch working tree.
- [x] Completed the Zellij implementation lane: add/edit/pane workspace dialogs use the common managed WSL picker, and pane workspace action gating separates visible edit affordance from running-session switch eligibility.
- [x] Completed docs/architecture reconciliation lane for the implementation scope in the existing branch changes, including the sample-common boundary and current managed WSL picker state.
- [x] Addressed the environment allowlist review issue and re-review: managed WSL command paths remain constrained to the hardened WSL executable/process-runner shape, picker validation does not use sidecar/provisioning paths, and no stable native picker proof claim was added.
- [x] Final readiness review `session-id-0521` returned fix-required because this plan still said validation was pending and lacked final validation/headless harness ledger entries; this update records those items without changing product/source/test behavior.
- [x] Validation lane `session-id-0522` fixed the Avalonia headless dispatcher ownership test-harness issue after the initial Zellij SampleHost test failure, then reran the affected Zellij tests successfully.
- [x] Final validation lane `session-id-0522`: `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~OpenCodeManagedWslWorkspaceSupportTests" -m:1` passed, 8 tests.
- [x] Final validation lane `session-id-0522`: `dotnet test tests/OpenCodeAvalonia.DebugHost.Tests/OpenCodeAvalonia.DebugHost.Tests.csproj -m:1` passed on final rerun, 69 tests.
- [x] Final validation lane `session-id-0522`: `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj -m:1` passed after the scoped headless harness fix, 187 tests.
- [x] Final validation lane `session-id-0522`: `dotnet build OpenCodeAvalonia.sln -m:1` passed with 0 warnings and 0 errors.
- [x] Final validation lane `session-id-0522`: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` passed; Core 16, Runtime 468, Controls 316, DebugHost 69, Zellij SampleHost 187, LspBroker 13.
- [x] Final validation lane `session-id-0522`: `git diff --check` passed, and the conflict-marker scan for changed tracked source/docs files passed.
- [x] Manual Windows picker proof and live WSL distro/path proof remain open blockers; no stable native `Browse WSL...` support claim is made by this plan.
