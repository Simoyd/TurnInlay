# Compatibility And Versioning

This note records the current compatibility posture for OpenCodeAvalonia consumers.

## Public API
- The normal supported integration path is the black-box `OpenCodeControl` with built-in runtime startup.
- Public control properties, methods, events, and core contracts are pre-release and may still change before a stable package release.
- Compatibility-sensitive removals should be made before a stable `1.0` package; after that, use SemVer and prefer additive optional contracts.
- The public `Session` property is an advanced preview escape hatch, not a hardened third-party adapter framework.

## Optional Session Interfaces
- Optional interfaces advertise capability only when paired with coherent `OpenCodeSessionCapabilities` data.
- Unsupported optional behavior should be absent or fail closed, not partially advertised.
- Host-provided sessions are host-owned for lifetime and must survive explicit reset/rebind rules documented in `docs/reference/control-contract.md`.

## Snapshots
- `OpenCodeSessionSnapshot` is versioned and must reject unsupported schema versions clearly.
- Snapshot evolution should be additive where possible and should preserve raw fallback behavior for unknown optional state.
- Snapshot restore carries normalized transcript/operator state, not arbitrary raw upstream in-flight execution internals.

## Runtime Sidecars
- The built-in resolver supports only custom `1.14.24-avalonia.*` sidecars.
- Official `anomalyco/opencode` sidecars, old official runtime caches, and ambient `PATH` executables are unsupported fallbacks.
- App-local dev sidecars use provenance stamps when present; release-grade multi-RID custom artifacts, checksum/signature policy, and cache/download identity remain incomplete.
- For the first RC, compatibility is scoped to a validated custom sidecar for the host's current RID, selected through the existing app-local or override resolver path.
- RID-specific probing and provenance fields are preserved as compatibility seams for future multi-RID packaging, but RC consumers should not expect package-managed sidecar acquisition or a published multi-RID artifact matrix.
- Fork-only or future route seams must be capability-gated and fail closed unless the selected custom sidecar artifact is proven to expose them through the supported launch path.

## Packages
- Product assemblies currently use pre-release package metadata.
- NuGet packages do not bundle a runnable OpenCode sidecar for the first RC; host/sample workflows must provide a validated app-local or override custom sidecar for the current RID.
- Package versioning and sidecar versioning are related but distinct: a package can expose a contract that remains unavailable until a compatible custom sidecar is selected and validated.

## Current Status
- Compatibility guidance is now documented, but stable-package compatibility is not claimed.
- CI and pack smoke are present as readiness scaffolding, while release publication and sidecar integrity remain incomplete.
- First RC does not claim stable runtime compatibility until package version, sidecar version, and route capability expectations are pinned together.
