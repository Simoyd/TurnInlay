# Target-Scoped Model Catalog And Workspace Default Plan

Date: 2026-06-04
Status: Planning record only; implementation not started.

## Problem

Zellij SampleHost currently keeps one shell-level startup model catalog, loaded from the primary workspace target. This works for same-target Windows/local workspaces, but mixed Windows and managed WSL workspaces can create fresh panes with no catalog-backed `PreferredModel`. Those panes are configuration-blocked before runtime startup with:

> Start blocked for OpenCodeAvalonia until a catalog-backed workspace default model is selected.

This is not evidence that shared sidecar leasing is broken. Runtime sidecar sharing is already target-keyed; the SampleHost catalog/default layer is too app-wide for mixed targets.

## Current Understanding

- Sidecar sharing should remain app-process shared and target-keyed.
- A model catalog is target/config/credential-sensitive, not only OpenCode-version-sensitive.
- Same packaged OpenCode version on Windows and WSL does not guarantee the same available provider/model/default catalog.
- The current SampleHost startup catalog is loaded from the primary workspace target and repaired into compatible workspaces only.
- Windows/current-RID defaults are intentionally not blindly copied into managed WSL workspaces.
- Fresh panes require a catalog-backed `PreferredModel` before startup; otherwise startup is blocked before sidecar acquisition/start.

## Target Behavior

Make SampleHost model catalog/default state target-scoped, not app-wide and not strictly workspace-path-wide.

Target compatibility key should start with:

- acquisition kind: built-in current RID, managed WSL, or external endpoint
- runtime target kind
- WSL distro/authority for managed WSL
- external endpoint identity for external runtime targets
- optional later extension for host-owned config/env policy if provider config can vary within the same runtime target

Expected behavior:

- Two Windows/local tabs share the Windows target catalog/default and Windows sidecar.
- Two managed WSL tabs in the same distro share the WSL target catalog/default and WSL sidecar.
- A Windows tab with a WSL pane uses or loads the WSL target catalog/default for that pane.
- Different WSL distros use separate target catalogs/defaults.
- External endpoint catalogs/defaults are scoped to that endpoint/target.
- Unused target sidecars become releasable once no pane/session/catalog operation still holds a lease.

## Model Selection Policy On Target Switch

When a workspace or pane switches targets, treat the old model selection as a preference, not as authority:

1. Load or reuse the new target catalog.
2. Try to resolve the previous provider/model/variant against the new target catalog.
3. If the same selection exists, apply that catalog-backed selection for the new target.
4. If it does not exist, use the new target catalog default.
5. If no default exists, use the first selectable row only if the existing SampleHost default/fallback policy allows it; otherwise require explicit user selection.

This keeps the safety invariant: every fresh pane startup uses a selection backed by the target it will actually run on.

## Implementation Shape

1. Add a small SampleHost-owned target catalog/default cache keyed by normalized catalog target.
2. Replace single `_modelCatalog` startup assumptions with target lookup/loading for the pane/workspace being started or retargeted.
3. Keep sharing defaults between workspaces whose normalized catalog target matches.
4. On add-workspace/add-pane/start-pane, ensure the pane target has a resolved catalog-backed default before startup.
5. On workspace/pane retarget, discard stale in-flight catalog results when the target changed, or cancel them where practical.
6. Dispose/release catalog-bootstrap leases after catalog load, and rely on runtime sidecar lease ref-counting for active sessions.
7. Preserve existing live-conversation safety: do not silently retarget an active conversation across Windows/WSL boundaries.
8. Persist workspace/pane defaults with enough target metadata to avoid replaying a stale Windows-backed default as WSL-backed state.

## Validation Plan

- Unit/headless tests for two Windows/local workspaces sharing one target catalog/default.
- Tests for first WSL workspace loading its own target catalog/default when primary is Windows/local.
- Tests for second WSL workspace in same distro reusing the first WSL catalog/default.
- Tests for different WSL distro not reusing the first WSL catalog/default.
- Tests for target switch preserving the old model only when it resolves in the new target catalog.
- Tests for target switch falling back to new target default when the old model is absent.
- Tests that stale catalog load completion does not overwrite a newer target/default.
- Risk-targeted runtime/sidecar lease tests only if runtime lease behavior is changed; otherwise product runtime tests are not required for a SampleHost-only catalog cache.
- Manual UI validation remains required for real Windows/WSL startup UX and sidecar shutdown observation.

## Out Of Scope For This Plan

- Provider/account/settings UI.
- Credential synchronization between Windows and WSL.
- Changing OpenCode runtime sidecar lease keys unless implementation proves a runtime gap.
- Cross-process sidecar sharing.
- Retargeting live conversations without explicit safety affordances.
- Productizing SampleHost as the canonical ADE shell.

## Flat Done Ledger

- 2026-06-04: Investigated the reported WSL second-tab block as a read-only source review with three subagent lanes; concluded the immediate issue is SampleHost app-wide catalog/default state, not broken sidecar sharing.
- 2026-06-04: User accepted the direction to attempt old model reuse only after validating it against the new target catalog, otherwise fall back to the new target catalog default.
- 2026-06-04: Recorded this target-scoped catalog/default implementation plan; no implementation started.

## Manual Blocker And Bypass Ledger

- No current blocker for implementation planning.
- Manual Windows/WSL UI validation will be required after implementation because agents should not launch the interactive SampleHost without explicit authorization for that exact launch.
- If the product later chooses a single host-owned provider/model configuration shared across Windows and WSL, this plan should be narrowed so target catalogs validate availability but do not own independent user-facing defaults.
