# Custom Sidecar Only Runtime Policy

Date: 2026-04-27

## Decision

OpenCodeAvalonia's built-in runtime path must use the repo-recorded custom OpenCode fork sidecar only.

Official `anomalyco/opencode` sidecars are no longer a supported fallback, compatibility path, cache download target, or acceptable app-local/override artifact for this repository's built-in runtime. If a valid custom sidecar cannot be resolved, startup must fail loudly.

## Required Barriers

- Resolver metadata must identify the custom fork artifact line and must not point at `anomalyco/opencode` as a default release source.
- Resolved sidecar binaries must report a custom version identity whose `--version` starts with `1.14.24-avalonia.`.
- The exact official version `1.14.24` is invalid even when an executable exists in override, app-local, or old cache-shaped locations.
- The runtime must not download official assets or reuse the old official `1.14.24/<rid>` runtime cache.
- App-local dev sidecars with `opencode-dev-sidecar.stamp.json` must have matching RID, version, parent gitlink, upstream commit, and executable hash before launch.
- The sample-host Debug build remains the normal development path for producing the app-local custom sidecar from the repo-recorded `upstream/opencode` gitlink.
- The explicit source-launch lane behind `OPENCODE_AVALONIA_ENABLE_DEV_SOURCE_LAUNCH=1` is development-only and must validate that the source checkout contains the custom fork seams; it is not an official runtime fallback.
- `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT` is an override for a custom fork artifact, not a generic escape hatch to run arbitrary or official `opencode` binaries.
- Host-supplied `OpenCodeRuntimeConfiguration.ServerEndpoint` is an advanced external-server mode outside the built-in sidecar resolver. The sample/default path must not use it to bypass custom sidecar enforcement.

## Consequences

Until a published multi-RID custom release exists, the clean built-in runtime path is app-local or override custom sidecar resolution. Missing custom artifacts are blockers, not reasons to download official OpenCode.

Historical plans and tests that proved official packaged-sidecar behavior remain useful execution records, but they no longer define current runtime policy.
