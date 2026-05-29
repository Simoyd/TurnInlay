# Control Workspace Type-First Startup Plan

Date: 2026-05-29

## Status

- Phase: implementation in progress in task worktree; coordinator handoff/commit remains separate.
- Last updated: 2026-05-29.
- Current confidence: high for implemented product shape after focused latest-review regressions and full fast-suite validation; manual UI acceptance remains coordinator/operator follow-up.
- Next action: coordinator review and handoff commit.

## Goal

Make a bare `OpenCodeControl` usable when dropped into a simple Avalonia host without an explicit host start button or user-visible `OpenCode is off` state.

Target operator experience:

- The control appears usable immediately with composer focus/typing available.
- The control resolves a default workspace to the user's home directory and starts the built-in runtime in the background after the control is safely attached/configured.
- The first send waits for the in-flight startup when necessary, then submits through the existing runtime lazy first-session path.
- The current workspace can be viewed/changed from the control session/header menu, not from a large mandatory startup popup.
- Zellij SampleHost keeps its host-owned workspace/tab/pane/model policy while using the reusable pieces where they fit.
- DebugHost remains a diagnostic/proof host unless explicitly changed later; the bare-control scenario is proved directly with control tests/docs.

## Scope

- Add a narrow reusable workspace selector/menu component under `src/OpenCodeAvalonia.Controls`.
- Add a default automatic startup path for `OpenCodeControl` when no host-managed startup/session is supplied.
- Remove or bypass the user-visible default off overlay for the automatic path.
- Keep an explicit host-managed startup mode for DebugHost, Zellij SampleHost, and advanced hosts that already own startup choreography.
- Rework first-send startup sequencing so send/Enter can await runtime startup before submitting.
- Update Zellij SampleHost startup/workspace flows so panes do not depend on a center off affordance for normal operation.
- Update tests and docs that currently encode explicit host start and `OpenCode is off` as the default.

## Out Of Scope

- Implementing or validating the in-progress WSL workspace/path selector branch.
- Auto-converting WSL, UNC, `/mnt/c`, drive-letter, or distro paths.
- Adding recents, workspace persistence, workspace tabs, primary-workspace policy, default-model policy, archive/delete/retention, or Zellij layout behavior to `OpenCodeControl`.
- Exposing managed sidecar endpoints/auth/process internals or a public sidecar manager.
- Adding pane-level built-in sidecar reset/retry UI for fail-stop runtime failures.
- Changing first prompt semantics to eagerly create an upstream session before the first real prompt.
- Running manual Windows UI smoke from an agent.

## Authority Inputs

- `AGENTS.md` product boundary and planning/ledger requirements.
- `docs/architecture/product-boundary.md` for host-owned shell/workspace policy and control-owned one-session surface.
- `docs/reference/control-contract.md` for current public control inputs, lifecycle, and integration modes.
- `docs/architecture/current-state.md` for current SampleHost/runtime truth.
- Existing implementation in `src/OpenCodeAvalonia.Controls`, `src/OpenCodeAvalonia.Runtime`, `samples/OpenCodeAvalonia.DebugHost`, and `samples/OpenCodeAvalonia.ZellijSampleHost`.
- Existing planning-only Zellij catalog startup record `plans/2026-05-29-parallel-catalog-pane-startup-plan.md`, now treated as a narrower predecessor absorbed by this broader plan.

## Max-Confidence Review Lanes

All lanes were read-only `investigate`/xhigh review lanes. Subagents did not edit files, run builds/tests, stage, commit, or update this plan.

| Lane | Task id | Lens | Synthesis |
| --- | --- | --- | --- |
| 1 | `session-id-0690` | Control startup UX/composer/state machine | Automatic mode needs a shared ensure-start task; first send should await startup, not create a prompt queue; slash/shell handling must ensure startup before parsing runtime-capability commands. |
| 2 | `session-id-0689` | DebugHost and Zellij SampleHost flows | Zellij must opt out of control-owned default-home autostart and keep host pane/model policy; bare-control use should be proved directly, not by stripping DebugHost. |
| 3 | `session-id-0688` | Runtime/background startup/fail-stop | Do not reinterpret workspace as sidecar process CWD; respect shared fail-stop latch; no timer retries or implicit sidecar reset. |
| 4 | `session-id-0687` | Public API/product boundary/docs | This is a deliberate public contract change; add an explicit startup mode and update control contract/product docs/API tests. |
| 5 | `session-id-0686` | Workspace selector UI/accessibility | Put workspace editing in the existing session flyout; keep menu width/focus/accessibility constraints; do not add a persistent header child. |
| 6 | `session-id-0685` | Tests/acceptance/validation | Existing off-overlay/API/SampleHost tests will break; focused controls/debughost/zellij tests and fast-suite validation are required. |

## Human Decisions

None for this implementation plan. The conversation already promoted the product direction: default `OpenCodeControl` should be type-first/no-off, default to the user's home workspace, start in the background, and expose workspace change from the control menu.

Recorded implementation defaults below are conservative guardrails around that accepted direction.

## Defaults And Decisions Made

- Product default changes to a simple automatic mode for bare controls.
- Add a public startup mode property named `StartupMode`, with values:
  - `Automatic`: default; control resolves workspace, starts runtime in background, first send awaits startup.
  - `HostManaged`: explicit hosts own `RuntimeConfiguration`, `StartAsync`, and any startup retry UI.
- Add a control workspace path surface named `WorkspacePath`, used by `Automatic` mode and displayed/edited in the workspace menu.
- Default workspace precedence is user home first, then process current directory only as fallback when home is unavailable or invalid.
- `RuntimeConfiguration` remains authoritative when supplied by a host; automatic default-home configuration must not silently overwrite an explicit configuration.
- Host-provided `Session` disables automatic startup and keeps advanced mode semantics.
- `CreateSessionOnStart` remains false by default; automatic startup initializes the runtime and capabilities but does not create an upstream conversation until first prompt/attach/command requires one.
- No WSL path conversion is implemented in this slice; future WSL providers must plug in without changing initial local-path semantics.
- No automatic retry after built-in runtime fail-stop; display the failure and require app restart or explicit host-level reset outside this control menu.
- DebugHost stays host-managed/diagnostic by default.
- Zellij SampleHost stays host-managed for panes and retains sample-owned workspace/model/layout policy.

## Current Plan

### 1. Startup mode and workspace state

- Add `OpenCodeControlStartupMode` under `src/OpenCodeAvalonia.Controls`.
- Add `OpenCodeControl.StartupMode` as a `DirectProperty`, default `Automatic`.
- Add `OpenCodeControl.WorkspacePath` as a `DirectProperty`, defaulting through a local resolver to the user profile/home directory.
- Suppress automatic startup in Avalonia design mode and after `ShutdownAsync()`.
- In `HostManaged`, preserve current explicit host startup path, but remove `OpenCode is off` wording from visible UI.
- In `Automatic`, never show the center off/power overlay as the default state.

### 2. Internal startup coordinator

- Add a private idempotent ensure-start path for automatic mode.
- Trigger background startup after attach/loaded using the UI dispatcher so hosts can set properties before the startup snapshots configuration.
- The ensure path must share one in-flight task for background startup and first-send startup.
- It must not call public `StartAsync()` a second time after another call already bound a session, because same-control `StartAsync()` is serialized but not idempotent after bind.
- All background startup exceptions must be observed, surfaced in control state, and raised through existing error reporting instead of becoming unobserved task failures.
- Shutdown cancels any in-flight automatic startup and remains terminal.

### 3. Type-first composer behavior

- Keep composer text input available in automatic mode before runtime is ready.
- Send/Enter should be reachable while startup is pending when a non-empty draft exists.
- On send:
  1. capture the draft/submission transaction;
  2. ensure workspace still exists;
  3. await the shared startup task or start one if needed;
  4. execute the existing prompt/slash/shell path against the initialized session;
  5. restore the draft on startup/submit failure only when the operator has not already edited a newer draft.
- Ensure startup before runtime slash-command and shell-command execution decisions so first `/` or `!` submissions do not degrade into plain prompts because capabilities were not loaded yet.
- Avoid a general local prompt queue in this slice. Only the current explicit send action waits for startup.

### 4. Workspace menu and reusable selector

- Add a reusable workspace selector surface under `src/OpenCodeAvalonia.Controls`.
- Use it inside `OpenCodeControl`'s existing session flyout/menu, not as a large mandatory popup and not as a new persistent header child.
- The flyout section shows:
  - current workspace path, trimmed with tooltip/help text;
  - `Change workspace...` or inline edit affordance;
  - optional `Home` shortcut;
  - optional `Browse` using Avalonia `StorageProvider.OpenFolderPickerAsync` only when available;
  - inline validation/error text.
- A native folder picker is allowed only when the operator explicitly chooses browse; it is not the default startup experience.
- The selector validates local path existence at apply/start/send time. If the selected path was deleted after selection, show an inline/header/menu error directing the user back to the workspace menu.
- Add automation names/help text and keyboard focus behavior for workspace section, path field, browse/apply/cancel, and validation status.
- Do not bake WSL provider or recents APIs into this first slice.

### 5. Workspace switching rules

- In automatic mode, workspace changes are allowed when:
  - no startup/submission/workspace operation is in progress; and
  - no active session is bound, or the active session has no recorded user message.
- If an empty runtime session is already started, applying a new workspace preserves draft text, resets the control, updates `WorkspacePath`, restarts automatically, and restores the draft.
- If a recorded user message exists, disable workspace change with an explanation that a new control/session is required or the current conversation must be cleared first.
- `/new` remains conversation-scoped; it does not retarget the runtime workspace.
- In `HostManaged`, the control-owned workspace selector is disabled or read-only unless the host explicitly delegates to it later. Hosts can continue using `ToolbarDetailContent` or the reusable selector as host content.

### 6. Zellij SampleHost adaptation

- Set pane controls to `StartupMode = HostManaged` before they can attach/render.
- Keep Zellij ownership of workspace tabs, pane overrides, primary workspace, default model policy, shell-state persistence, layout, hold-to-close, and failure aggregation.
- Reuse the new workspace selector component only as a view/control for path editing where it simplifies existing Zellij workspace dialogs/menu rows; Zellij still decides what the selected workspace means.
- Replace any normal reliance on the center off/start affordance with host-owned menu/status/retry actions.
- Preserve runtime fail-stop behavior: runtime-failed panes remain failed/off-equivalent at host level and do not offer pane-level sidecar retry.
- Absorb the earlier parallel catalog/pane startup plan: start catalog loading and already-startable pane startup concurrently where safe; only fresh panes that truly require catalog/default-model repair should remain configuration-blocked.
- Keep model-default blocks distinct from runtime startup failures.

### 7. DebugHost and bare-control proof

- Keep DebugHost as a diagnostic/proof host with explicit configuration buttons by setting `StartupMode = HostManaged`.
- Do not remove DebugHost's right-side controls in this slice.
- Prove the simple one-control use case with focused control tests and docs/snippet that instantiate `OpenCodeControl` alone.
- If a visual simple host is desired later, add it as a separate promoted sample decision rather than turning DebugHost into a non-diagnostic shell in this slice.

### 8. Docs and API records

- Update `docs/reference/control-contract.md` for:
  - automatic default startup mode;
  - host-managed mode;
  - default workspace path behavior;
  - first-send await-start semantics;
  - workspace menu/switching rules;
  - removal of default `OpenCode is off` wording.
- Update `docs/architecture/product-boundary.md` to clarify that the control may own a narrow single-control workspace chooser/default for simple startup, while host apps still own shell/workspace policy beyond the one active control.
- Update `docs/architecture/current-state.md` after implementation lands.
- Update `README.md` quick-start/simple embedding language if the default experience changes.
- Update `docs/reference/compatibility-versioning.md` if new public properties/types are added to the visible API surface.
- Update `plans/README.md` routing so this plan is the current broader route for control workspace/type-first startup, with the parallel-catalog plan historical/narrower.

## Synthesized Review Findings

- This is a real public behavior change, not a cosmetic overlay rename.
- Automatic mode must be explicitly represented so host-managed samples are not broken by construction-time default-home startup.
- The existing full-surface startup overlay is incompatible with type-first composer UX and must be bypassed in automatic mode.
- Same-control startup is serialized but not idempotent after bind, so a separate shared ensure-start task is required for background plus first-send paths.
- Runtime lazy first-session creation already supports the desired first-message flow once the runtime reaches `Ready`.
- Slash/shell/control command paths must be included in first-send startup handling, not only ordinary prompt submission.
- Startup failures currently rethrow to the caller; automatic mode needs visible control-local error handling because a bare host may not subscribe to events.
- Zellij's workspace/model/pane policy is deliberately host-owned and must opt out of automatic default-home control startup.
- The workspace selector should live in the existing finite-width session menu and must respect current header/menu layout constraints.
- WSL selection should remain future/provider-shaped; no current slice should hard-code path conversion or persistence around unfinished WSL work.

## Gaps, Concerns, And Blockers

- No hard blocker found for planning.
- Planned public names are `StartupMode`, `OpenCodeControlStartupMode.Automatic`, `OpenCodeControlStartupMode.HostManaged`, and `WorkspacePath`; implementation should change them only if direct source/API conflicts are discovered and recorded.
- Manual visual acceptance is still required later for the new default UX, but agents must not launch UI without explicit authorization.
- WSL path selection is intentionally not planned beyond keeping this selector extensible; the in-progress WSL branch/worktree was not inspected or touched.
- The current startup overlay tests, API tests, DebugHost tests, and Zellij retry/startup tests will fail until deliberately rewritten.
- Design-time and test contexts must not accidentally launch real sidecars; implementation should suppress auto-start in design mode and tests should set `HostManaged` or inject fake startup delegates where needed.

## Acceptance Criteria

- A bare `new OpenCodeControl()` hosted in a simple window does not show `OpenCode is off` and allows typing immediately.
- The bare control resolves user home as default workspace and starts the built-in runtime automatically after attach without creating an upstream session until first prompt/command requires one.
- First send before startup completion awaits startup and then submits exactly once.
- Startup failure is visible in the control and preserves the draft when safe.
- The session/menu workspace section displays current workspace and supports keyboard-accessible workspace change before recorded conversation content.
- Invalid/deleted workspace paths fail closed with an inline error directing the user to the workspace menu.
- Host-managed mode preserves explicit host startup and advanced host-provided `Session` mode.
- DebugHost remains diagnostic/host-managed unless a later task changes its role.
- Zellij SampleHost panes remain host-managed, preserve workspace/default-model/pane policy, and no normal path depends on the removed/default off affordance.
- Runtime fail-stop behavior is not retried or reset by automatic control UI.
- Docs and API tests reflect the new public surface and lifecycle defaults.

## Validation Strategy

Planning-only validation for this task:

- `git diff --check`.
- Conflict-marker scan on changed plan/index files.

Implementation validation later:

- Focused controls tests for:
  - default no-off automatic startup state;
  - composer focus/type-first behavior;
  - first-send awaits startup and submits once;
  - draft preservation on startup failure;
  - workspace menu display/change validation/accessibility;
  - host-managed mode retaining explicit start behavior;
  - reset/shutdown automatic-mode semantics;
  - host-provided `Session` suppressing automatic startup.
- Focused DebugHost tests proving it opts into host-managed/manual diagnostic startup.
- Focused Zellij SampleHost tests for:
  - host-managed pane controls;
  - workspace selector reuse without moving policy;
  - configuration-block retry path without center off reliance;
  - catalog/startable-pane concurrency from the narrower predecessor plan;
  - runtime failure fail-stop remains unretried.
- Public API tests for added properties/types and `EditorBrowsable` expectations.
- `dotnet build OpenCodeAvalonia.sln`.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`.
- Risk-targeted tests as touched areas require, likely `Risk=ControlRichSurface`; run runtime sidecar risk only if implementation changes runtime/coalescing claims beyond control startup sequencing.
- Docs-only checks from `docs/playbooks/docs-maintenance.md` for documentation changes.
- Manual Windows/UI smoke is operator-owned unless explicitly authorized.

## Implementation Handoff

Recommended sequence:

1. Add startup mode/workspace state and default resolver with tests that do not start a real sidecar.
2. Add internal automatic startup coordinator and first-send await-start path with fake session/start delegates.
3. Replace automatic-mode overlay behavior and add visible startup/error status.
4. Add workspace selector/menu surface and switching rules.
5. Adapt DebugHost to `HostManaged` and update diagnostic tests.
6. Adapt Zellij SampleHost to `HostManaged`, reuse selector where useful, and remove reliance on center off for normal retry/status paths.
7. Update docs/API records and plan routing.
8. Run focused tests, then build/fast suite/risk tests.

## Done Ledger

- [x] Created task worktree `OpenCodeAvalonia-control-workspace-autostart-plan` on branch `ai/control-workspace-autostart-plan` from `origin/dev`.
- [x] Loaded `worktree-flow`, `avalonia`, and `max-confidence` guidance for this planning task.
- [x] Ran six read-only max-confidence investigate lanes across control UX, sample hosts, runtime, API/docs, workspace UI, and validation.
- [x] Synthesized reviewer findings into implementation defaults, risks, and validation strategy.
- [x] Created this durable plan artifact.
- [x] Updated `plans/README.md` current routing for the broader control workspace/type-first startup route.
- [x] Passed planning-doc validation: `git diff --check` and changed-file conflict-marker scan over this plan plus `plans/README.md`.
- [x] Added `OpenCodeControlStartupMode`, `StartupMode`, and `WorkspacePath` public control API.
- [x] Implemented automatic bare-control background startup, shared first-operation await-start sequencing, workspace validation, background exception observation/surfacing, and shutdown cancellation.
- [x] Added session-menu workspace display/change/home/browse/apply/cancel affordances with local-path validation and pre-user-content switching gate.
- [x] Set DebugHost and Zellij SampleHost pane controls to `HostManaged` to preserve host-owned startup/workspace policy.
- [x] Updated focused control, DebugHost, and Zellij tests for API/defaults, automatic startup/first prompt, and sample HostManaged opt-outs.
- [x] Updated README, control contract, product-boundary, current-state, compatibility/versioning, and plan routing docs for the new public API and default behavior.
- [x] Passed local focused validation listed in this implementation record: serial solution build; focused controls API/startup tests; focused DebugHost and Zellij HostManaged tests.
- [x] Fixed review gap 1: first composer submit now clears/restores only when the submitted draft version is still current, so newer draft text typed while startup is pending is preserved while the captured draft submits once.
- [x] Fixed review gap 2: automatic startup failures remain surfaced as startup failures, raise `ErrorRaised`, and show actionable detail in the reusable workspace selector/menu status.
- [x] Fixed review gap 3: `/new` is enabled for automatic control-owned sessions through owned-session/interface/state gates instead of requiring public `RuntimeConfiguration`.
- [x] Fixed review gap 4: workspace menu UI is now backed by reusable public `OpenCodeWorkspaceSelector` under `src/OpenCodeAvalonia.Controls`, with current path, edit, home, browse, apply, cancel, status/error, focus, and accessibility names retained.
- [x] Fixed review gap 5: Zellij SampleHost default startup now begins catalog loading and catalog-independent seeded pane startup concurrently, deferring only fresh panes that still need catalog/default repair.
- [x] Passed focused follow-up validation for the review fixes: serial solution build; focused controls regression/API tests; focused Zellij seeded-startup concurrency tests.
- [x] Fixed latest review risk 1: prompt-history classification for submitted drafts now runs after automatic startup/capability resolution, with regression coverage for first automatic runtime slash command and runtime action submissions.
- [x] Fixed latest review risk 2: workspace folder browse now catches picker/path exceptions, keeps an actionable workspace-menu error visible, and raises the existing error event path.
- [x] Fixed latest review accessibility/style risk: workspace selector status now exposes help/tooltip text and visible error foreground/weight; Home/Browse/Cancel have help text.
- [x] Passed latest-review validation: focused controls regressions for autostart command/action history and selector error affordances; full fast suite with `dotnet test OpenCodeAvalonia.sln --no-build --filter "Speed!=Slow"`.
- [x] Fixed final review blocker 1: host-provided `Session` mode now makes the workspace selector read-only/disabled and rejects workspace apply/reset/autostart replacement attempts.
- [x] Fixed final review blocker 2: automatic control-owned sessions revalidate the workspace path at first submission/command/action send time after runtime-ready startup, fail closed with workspace-menu guidance, and do not submit when the directory disappeared.
- [x] Passed final-blocker focused validation: new host-provided session and deleted-workspace send-time regressions, plus related automatic startup lifecycle tests, with `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --no-restore --filter ...`.

## Manual Blocker And Bypass Ledger

- Implementation: performed in this task worktree; not committed by instruction.
- Build/tests: focused local implementation validation passed before review; follow-up focused validation passed after review fixes; latest-review focused controls regressions and full fast suite passed in this lane. Final-blocker focused controls validation passed in this lane. Risk-targeted slow groups were not rerun because the latest fixes stayed in control composer/workspace-selector behavior already covered by the fast control tests.
- Manual UI smoke: not run; agents were not authorized to launch DebugHost/Zellij GUI apps.
- Real current-RID sidecar proof: not run as a live app smoke; build refreshed/proved app-local sidecar ensure as part of normal build output, but no interactive runtime/provider proof is claimed.
- WSL selector/path work: not inspected or touched because it is in progress on another branch/worktree; this plan keeps WSL provider behavior out of current scope.
- Product decision bypasses: none. User direction in this conversation is recorded as accepting the default no-off/type-first/home-workspace control behavior.
