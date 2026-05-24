# First RC Current-RID Sidecar Scope

Date: 2026-04-28

## Status
Accepted. Supersession note: the 2026-05-24 OpenCode `v1.15.10` update branch changes the selected identities to release `1.15.10-avalonia.20260524.1` and stamped dev `1.15.10-avalonia.dev`; the current-RID-only RC scope remains unchanged.

## Context
The repo already contains RID-aware resolver seams, app-local `runtimes/<rid>/native` probing, override-path support, provenance stamp fields, and a documented future release need for published custom sidecar artifacts.

That can read like multi-RID sidecar publication is required for the first release candidate. It is not.

The immediate product need is to validate the reusable control and runtime foundation against one selected custom sidecar for the host machine's current RID, while preserving the existing RID-aware seams for later release packaging work.

## Decision
The first RC is single/current-RID only.

For first RC, runtime support means:

- the repo-selected validated custom sidecar identity is supplied through the app-local or override resolver path for the host's current RID; the current accepted identities are release `1.15.10-avalonia.20260524.1` and stamped dev `1.15.10-avalonia.dev`
- the built-in resolver rejects official `anomalyco/opencode` sidecars, old official caches, and ambient `PATH` executables
- route-backed capabilities are advertised only when the selected current-RID custom sidecar proves the route or behavior
- missing or unsupported sidecars fail closed

For first RC, this repo will not:

- publish a complete multi-RID custom sidecar artifact matrix
- download sidecars as package-managed release assets
- bundle sidecars in NuGet packages
- claim cross-RID sidecar availability
- validate every resolver RID
- implement checksum/signature or release cache identity for a multi-RID sidecar distribution

Existing RID-aware resolver code, app-local path shape, override support, and provenance stamp fields should remain in place as future seams. Obvious docs or small stubs that preserve those seams are allowed. Do not spend first-RC implementation effort building, publishing, testing, or proving sidecars for other RIDs.

The shared app/process sidecar topology target is orthogonal to this scope. If implemented for first RC, it must still use one validated current-RID custom sidecar and must not introduce multi-RID acquisition, download, bundling, or publication claims.

## Consequences
- Docs should say `current-RID` for first-RC sidecar support instead of `multi-RID` or broad `supported RID matrix` release claims.
- Validation can accept a current-RID custom sidecar proof for route/runtime slices, while release-grade multi-RID proof remains post-RC work.
- Release readiness should keep multi-RID sidecar publication and integrity policy as future work, not a first-RC blocker.
- Compatibility docs should explain that package version, sidecar version, and route capability expectations are still pre-release and current-RID scoped.
- Website/README copy must not imply OpenCodeAvalonia publishes, downloads, or bundles sidecars for all supported platforms in the first RC.
- Multi-control shared-sidecar copy must distinguish current-RID process sharing from multi-RID sidecar distribution.
