# Managed WSL SampleHost Error Surfacing Investigation

Date: 2026-06-02

## Status

- Phase: investigation recorded; no implementation has been performed in this branch.
- Worktree: `/home/operator/source/repos/worktrees/OpenCodeAvalonia-wsl-error-surfacing-audit`.
- Branch: `ai/wsl-error-surfacing-investigation`.
- Parent branch: `ai/wsl-windows-sidecar-investigation` at `79f17b425a12ca02b15320a574274995c7c9315b`.
- User symptom: after changing a Zellij SampleHost pane to a Managed Ubuntu WSL workspace, the pane briefly tried to start and then reverted to the generic embedded-control overlay: `OpenCode not started` / `Use the host start control when you are ready to bring this session online.` No failure modal or Copy Details surface appeared.
- Investigation conclusion: the reported path is very likely a real SampleHost error-surfacing gap. `ChangePaneWorkspaceAsync(...)` records a runtime startup failure after a workspace-switch start failure, but it does not call the modal/details path used by manual start/add-pane/seeded-start failures. The underlying `OpenCodeControl` returns to `Uninitialized`, so the visible surface becomes the generic host-managed startup overlay.
- Validation status: source/build/runtime validation not run. This was a write-mode documentation handoff plus read-only source investigation only; no GUI, WSL, build, test, restore, or app launch was run.

## Subagent Review Lanes

Read-only `investigate` lanes used on 2026-06-02:

| Lane | Session | Scope |
| --- | --- | --- |
| 1 | `session-id-0540` | Zellij SampleHost workspace-switch failure state and missing modal/details path. |
| 2 | `session-id-0539` | Zellij SampleHost startup, seeded startup, catalog/model bootstrap, reset, shutdown, workspace-removal, and runtime error surfacing coverage. |
| 3 | `session-id-0538` | Reusable `OpenCodeControl` lifecycle and error-state behavior independent of SampleHost. |
| 4 | `session-id-0537` | Managed WSL runtime/provisioner/SidecarEnsure diagnostics, first-run failure categories, and visibility through hosts. |

All lanes were instructed not to mutate files, not to fetch/build/test/restore, not to initialize submodules, and not to launch GUI/app/WSL runtime processes.

## Primary Reproduction Hypothesis

The reported screenshot is consistent with this sequence:

1. The pane is already started, so pane-level workspace switching is available.
2. The user selects `Managed Ubuntu WSL` and a Linux workspace path.
3. `ChangePaneWorkspaceAsync(ZellijSamplePane, ZellijSampleWorkspaceReference)` begins a `SwitchingWorkspace` operation, saves previous pane state, resets the existing control, applies the new managed WSL runtime configuration, then calls `pane.StartControlAsync(...)`.
4. Managed WSL startup fails during sidecar package/provisioning/launch/runtime validation.
5. The catch block marks the pane as `RuntimeStartupFailed`, stores `LastStartupErrorDetails`, and sets `_statusText = "Failed to switch ...: <exception>"`, but it does not call `ShowPaneStartupFailureAsync(...)`.
6. `OpenCodeControl.StartAsync(...)` has already cleared its `IsStarting` flag and rethrown, leaving the control state `Uninitialized`.
7. The mounted host-managed control renders the normal startup overlay title/detail, which reads `OpenCode not started` / `Use the host start control...`.

Key evidence:

- `samples/OpenCodeAvalonia.ZellijSampleHost/MainWindow.cs:3827-3970`: workspace-switch flow.
- `samples/OpenCodeAvalonia.ZellijSampleHost/MainWindow.cs:3933-3934`: applies new runtime configuration then starts the control.
- `samples/OpenCodeAvalonia.ZellijSampleHost/MainWindow.cs:3950-3963`: startup-failure catch marks runtime startup failed and writes status text only; no modal/details call.
- `samples/OpenCodeAvalonia.ZellijSampleHost/MainWindow.cs:5180-5188`: runtime failures are recorded in `LastStartupErrorDetails` and classified as `RuntimeStartupFailed` when `ServerEndpoint is null`, which includes managed WSL.
- `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml.cs:596-666`: explicit `StartAsync(...)` clears startup progress and rethrows without preserving a failed-start state in the control.
- `src/OpenCodeAvalonia.Controls/OpenCodeControlViewModel.cs:472-483`: an uninitialized non-starting control shows the generic `OpenCode not started` startup overlay.

## Failure Surfacing Matrix

| Area | Current behavior | Evidence | Gap / risk |
| --- | --- | --- | --- |
| Manual pane start from overlay | Shows status plus `ShowPaneStartupFailureAsync(...)` modal/details when `StartPaneAsync(..., showFailureDialog: true)` catches a runtime startup exception. | `MainWindow.cs:3083-3190`, `3193-3204`, `4986-5000`. | Works better than workspace switch. |
| Add-pane auto-start | Shows failure modal/details after catch. | `MainWindow.cs:764-824`. | Covered path; should be used as UX model. |
| Default/seeded runtime startup failures | Aggregates failed panes and shows modal/details. | `MainWindow.cs:3065-3070`, `3206-3225`. | Covered for runtime failures; not for pure catalog/config blocks. |
| Workspace switch start failure | Status-only; no modal/details; control remains mounted and can show generic `OpenCode not started`. | `MainWindow.cs:3950-3963`. | Primary reported bug. |
| Workspace switch reset failure | Rolls back previous started pane, status-only, no modal/details. | `MainWindow.cs:3890-3910`. | Less severe because old pane is kept, but still easy to miss. |
| Workspace-switch guard failures | Status-only for unavailable switch, invalid target, removal/shutdown/in-progress guards. | `MainWindow.cs:3832-3856`, `3444-3464`, `5816-5862`. | Probably acceptable for simple guards, but should be deliberate. |
| Catalog/model default blocks during default startup | Status-only; internal failure details may be recorded, but no modal/details. | `MainWindow.cs:2971-3012`, `3044-3062`, `5155-5169`. | Operators can miss why panes are blocked. |
| Deferred async catalog failure | May be misclassified as `ConfigurationBlocked` because deferred panes call `MarkPaneConfigurationBlocked(...)` instead of `MarkPaneCatalogBootstrapBlocked(...)`. | `MainWindow.cs:3009-3012`, `5155-5169`. | Can hide runtime/external startup failure identity after delayed catalog failure. |
| Reset pane failure | Status-only. | `MainWindow.cs:3290-3351`. | If reset fails during operator action, no details modal. |
| Workspace removal shutdown failure | Status-only. | `MainWindow.cs:624-761`, especially `690-696`. | Destructive/close-adjacent failure should likely be more visible. |
| Window close cleanup/save failures | Modal exists, but several have no details textbox. | `MainWindow.cs:910-967`, `5481-5504`, `5631-5650`. | Less relevant to WSL startup but inconsistent details surface. |
| Runtime `ErrorRaised` after running session | Badge/help only; no modal/status update by default. | `MainWindow.cs:5059-5070`, `2488-2532`. | Should be explicit policy: badge-only vs modal/status. |

## Control-Level Findings

- Explicit/host-managed `OpenCodeControl.StartAsync(...)` failure does not set a control-level failed-start state or raise `ErrorRaised`; it clears startup progress, applies current property state, disposes any late-created owned session, and rethrows.
- Because `State` remains `Uninitialized`, the visible host-managed control falls back to the generic startup overlay.
- Automatic startup has better failure surfacing: it stores `Startup failed`, sets `ErrorText` to the exception message, and raises `ErrorRaised`, but it still exposes only message text.
- `OpenCodeErrorRaisedEventArgs` currently contains only `Message`, so black-box host consumers do not get exception/source/classification fields.
- `ResetAsync(...)` and `ShutdownAsync(...)` reset visible UI state before owned-session disposal can fail. The awaiting host gets the exception if it awaits, but the control surface can already be generic `Not started` and no `ErrorRaised` is raised.

Key evidence:

- `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml.cs:596-666`: explicit startup failure rethrows without control error state.
- `src/OpenCodeAvalonia.Controls/OpenCodeControl.AutomaticStartup.cs:215-263`: automatic startup stores error text and raises `ErrorRaised`.
- `src/OpenCodeAvalonia.Controls/OpenCodeControl.SessionTypes.cs:73-80`: `OpenCodeErrorRaisedEventArgs` has message only.
- `src/OpenCodeAvalonia.Controls/OpenCodeControl.SessionLifecycle.cs:542-558`: `RaiseError(Exception)` forwards message only.
- `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml.cs:673-756`: shutdown/reset dispose after visible reset.

## Managed WSL Diagnostics Findings

The managed WSL runtime/provisioner mostly has source-tested fail-closed behavior, but some first-run diagnostics can still be improved.

| Category | Current diagnostic posture | Gap / risk |
| --- | --- | --- |
| Missing/stale packaged WSL sidecar | Generally actionable; names expected app-output layout and dev override path. | Visibility depends on host path; workspace-switch path currently hides the modal/details. |
| Missing WSL executable | Safe no-ambient-`PATH` resolution. | Message can be clearer about installing/enabling WSL. |
| WSL 1 | Runtime/SidecarEnsure messages state WSL 2 is required. | Mostly acceptable. |
| Non-Ubuntu or root default user | SidecarEnsure messages are clear; runtime preflight can surface raw marker-style output such as `__OCA_NOT_UBUNTU__` or `__OCA_ROOT_USER__`. | Translate runtime markers into user-facing messages. |
| Missing Bun/toolchain | SidecarEnsure clearly says WSL-side Bun/tooling is required and not bootstrapped. | Usually happens before app launch; if users run from launcher, launcher output may be the only surface. |
| Invalid Linux workspace path | Current validation requires an absolute Linux path, not existence inside distro. | A bad path likely fails later as generic runtime/OpenCode behavior; consider WSL-side directory preflight or explicit policy. |
| WSL command timeout | Linked cancellation can flow as generic launch resolution cancellation. | Wrap with operation/distro-specific timeout wording. |
| Readiness timeout / early exit | Runtime captures redacted output and exit/timeout details. | Needs UI path to show details. |
| Credential redaction | No obvious leak found; redaction tests exist. | Preserve this when adding details surfaces. |

Key evidence:

- `src/OpenCodeAvalonia.Runtime/OpenCodeManagedWslSidecarProvisioner.cs:96-107`: WSL process timeout/cancellation runner path.
- `src/OpenCodeAvalonia.Runtime/OpenCodeManagedWslSidecarProvisioner.cs:179-195`: runtime preflight failure shaping.
- `src/OpenCodeAvalonia.Runtime/OpenCodeManagedWslSidecarProvisioner.cs:207-224`: missing packaged asset wording.
- `src/OpenCodeAvalonia.Runtime/OpenCodeManagedWslSidecarProvisioner.cs:425-435`: preflight marker output.
- `tools/OpenCodeAvalonia.SidecarEnsure/Program.cs:639-704`: clearer build-time Ubuntu/root/Bun messages.
- `src/OpenCodeAvalonia.Runtime/OpenCodeServerProcess.cs:290-369`, `411-445`: readiness/early-exit output handling.
- `src/OpenCodeAvalonia.Runtime/OpenCodeSidecarConnectionSecurity.cs:255-300`: redaction logic.

## Recommended Implementation Direction

This is not implemented in this investigation branch, but the next implementation slice should be small and targeted.

### P0: Fix the reported workspace-switch failure surface

- In `ChangePaneWorkspaceAsync(...)` startup-failure catch after `MarkPaneRuntimeStartupFailed(pane, ex)`, show a modal/details surface equivalent to `ShowPaneStartupFailureAsync(pane)` or a switch-specific variant.
- Preserve `LastStartupErrorDetails` as the modal details source.
- Use switch-specific body text so users understand the workspace target changed, startup failed, and the pane is off.
- Keep generated endpoint/auth/process details redacted; rely on existing `CreateStartupFailureDetails(...)` and runtime redaction behavior.
- Consider an explicit `RequestRender("pane workspace switch failed")` after the failure if needed for badge/toolbar refresh.

### P1: Make generic control failed-start state less misleading

- Either let `OpenCodeControl.StartAsync(...)` own non-cancellation startup failure surfacing, or keep host-owned modal behavior but add a view-model failed-start overlay state when explicit startup fails.
- Preferred minimal SampleHost-first fix: keep control contract unchanged for now, fix SampleHost modal coverage first.
- Broader control/API changes need compatibility review because public event args/status surfaces are contract changes.

### P2: Improve catalog/bootstrap and WSL diagnostic clarity

- Include `_modelCatalog.ErrorMessage` in built-in sidecar catalog-blocked pane details/status.
- Use `MarkPaneCatalogBootstrapBlocked(...)` for deferred catalog failure paths that currently call `MarkPaneConfigurationBlocked(...)`.
- Translate runtime WSL preflight markers into user-facing non-Ubuntu/root-user/missing-os-release messages.
- Wrap WSL command timeouts with operation and distro names.
- Decide whether WSL workspace path existence should be preflighted inside the distro before launch, or documented as a runtime/OpenCode failure.

## Recommended Test Additions

### Zellij SampleHost tests

- Started pane switches to Managed Ubuntu WSL and `StartControlAsync` throws: assert modal/details are shown, `StartupFailureKind.RuntimeStartupFailed`, `LastStartupErrorDetails` includes runtime acquisition/target/path and exception details, the pane is off, and status is actionable.
- Started pane workspace-switch reset throws: decide whether modal/details are required; if yes, assert details and previous started state rollback.
- Deferred catalog failure after `_modelCatalog.Status == Loading`: assert runtime/external failure remains classified correctly and error details include the catalog error message.
- Runtime startup failure through model catalog bootstrap: assert built-in managed WSL root cause is included in pane details, not only generic reset guidance.
- Workspace removal shutdown failure and reset failure: decide modal/detail expectations and add tests if promoted.

### Control tests

- Host-managed `StartAsync(...)` factory failure raises or preserves a visible failed-start state if the control-level fix is promoted.
- Host-managed startup failure does not collapse to an indistinguishable `OpenCode not started` overlay if there is no host modal.
- `OpenCodeErrorRaisedEventArgs` richer detail tests only if a public contract change is accepted.

### Runtime/managed WSL diagnostics tests

- Missing WSL executable, WSL 1, non-Ubuntu, root default user, missing packaged asset, provenance mismatch, readiness timeout, command timeout, and invalid Linux workspace path visibility through Zellij/DebugHost details surfaces.
- Redaction regression tests for any new details/modal text that includes runtime exception strings.

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Live reproduction details | Exact managed WSL failure root cause from the user's run | Copy Details/modal text or runtime logs from a reproduced run | Current UI path did not show details; agents must not run GUI/WSL without explicit authorization | Source investigation identified the likely missing modal path | User reported no failure modal after auto-start attempt | Blocked for exact runtime root cause | Implement modal surfacing, then rerun manual WSL startup to capture real details. |
| Windows/WSL live validation | Claim that all Managed WSL first-run errors are visible in SampleHost | Operator-authorized Windows GUI + Ubuntu WSL environment | Current task is investigation-only and no GUI/WSL launch was authorized | Source/path audit only | Not accepted as validation | Not run | After implementation, run manual cold/warm Windows launcher and managed WSL startup checks. |
| Control public error contract | Whether `OpenCodeControl` should expose richer failed-start/error details beyond host-owned modal patterns | Product/API compatibility decision | Adding event args/properties changes public contract | Recommend SampleHost-first fix; defer control contract change unless promoted | Not decided | Open | Ask before changing public control contract. |
| WSL workspace existence preflight | Whether runtime should preflight Linux directory existence inside distro | Product/runtime behavior decision | Could add WSL command overhead and needs live proof | Current behavior requires absolute Linux path only | Not decided | Open | Decide during implementation planning if bad-path UX remains weak. |

## Done Ledger

- [x] Created exclusive child worktree `/home/operator/source/repos/worktrees/OpenCodeAvalonia-wsl-error-surfacing-audit` on branch `ai/wsl-error-surfacing-investigation` from parent branch `ai/wsl-windows-sidecar-investigation` without editing the parent WSL branch/worktree.
- [x] Ran read-only preflight on the child worktree and confirmed it started clean.
- [x] Dispatched four read-only investigation lanes covering workspace switch, SampleHost startup coverage, reusable control lifecycle, and managed WSL diagnostics.
- [x] Recorded the likely cause of the user-visible symptom: workspace-switch start failure does not show the modal/details path while the control falls back to generic `OpenCode not started`.
- [x] Recorded additional SampleHost, control, and managed WSL diagnostic gaps discovered during the audit.
- [x] Recorded implementation recommendations and test recommendations without changing product code.
- [x] Recorded manual blockers and validation limits.
