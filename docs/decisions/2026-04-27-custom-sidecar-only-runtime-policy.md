# Custom Sidecar Only Runtime Policy

Date: 2026-04-27

## Decision

OpenCodeAvalonia's built-in runtime path must use the repo-recorded custom OpenCode fork sidecar only.

Supersession note: `docs/decisions/2026-07-16-exact-dev-sidecar-immutable-launch.md` selects only stamped dev `1.18.20-avalonia.dev` at the exact repo-pinned source commit. Earlier selected identities and the explicit source-launch lane are historical and no longer accepted.

Official `anomalyco/opencode` sidecars are no longer a supported fallback, compatibility path, cache download target, or acceptable app-local/override artifact for this repository's built-in runtime. If a valid custom sidecar cannot be resolved, startup must fail loudly.

This policy is now narrowed by `docs/decisions/2026-05-03-repo-sidecar-version-lock-policy.md`: the built-in runtime is 1:1 version-locked to this repo's selected custom sidecar identity. A custom version prefix is a family marker, not support for arbitrary custom sidecar suffixes or dynamic sidecar compatibility.

## Required Barriers

- Resolver metadata must identify the custom fork artifact line and must not point at `anomalyco/opencode` as a default release source.
- Resolved sidecar binaries must carry the exact repo-selected stamped development identity `1.18.20-avalonia.dev`; custom-family prefixes, arbitrary suffixes, release-version-only artifacts, and version output do not establish support.
- The exact official version `1.16.2` is invalid even when an executable exists in override, app-local, or old cache-shaped locations.
- The runtime must not download official assets or reuse official runtime caches.
- Selected dev sidecars must have `opencode-dev-sidecar.stamp.json` with matching RID, version, parent gitlink, upstream commit, and executable hash before launch.
- The DebugHost Debug build remains the normal development path for producing the app-local custom sidecar from the repo-recorded `upstream/opencode` gitlink.
- Source launch behind `OPENCODE_AVALONIA_ENABLE_DEV_SOURCE_LAUNCH` is removed from the built-in runtime. Source is an input to SidecarEnsure artifact production and source tests, never a launch fallback.
- `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT` is an override for the repo-selected custom fork artifact, not a generic escape hatch to run arbitrary custom, official, or standalone `opencode` binaries.
- Host-supplied `OpenCodeRuntimeConfiguration.ServerEndpoint` is an advanced external-server mode outside the built-in sidecar resolver. The sample/default path must not use it to bypass custom sidecar enforcement.
- The promoted shared app/process sidecar manager must apply the same barriers. It may share one validated custom sidecar across compatible built-in controls, but it must not share, discover, or attach to official sidecars, old caches, ambient `PATH` executables, or arbitrary external endpoints as the normal path.

## Consequences

Until a published multi-RID custom release exists, the clean built-in runtime path is app-local or override custom sidecar resolution. Missing custom artifacts are blockers, not reasons to download official OpenCode.

Historical plans and tests that proved official packaged-sidecar behavior remain useful execution records, but they no longer define current runtime policy.

The shared sidecar topology decision in `docs/decisions/2026-05-03-shared-app-process-sidecar-topology.md` changes process ownership direction for multi-control hosts; it does not change the custom-only artifact boundary.
