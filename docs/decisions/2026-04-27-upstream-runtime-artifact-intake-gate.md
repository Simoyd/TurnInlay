# Upstream Runtime Artifact Intake Gate

Date: 2026-04-27

## Decision
Upstream OpenCode source truth and OpenCodeAvalonia runtime artifact truth must not drift silently.

This gate is scoped by `docs/decisions/2026-05-03-repo-sidecar-version-lock-policy.md`: artifact proof is for this repo's selected custom sidecar identity, not dynamic compatibility with arbitrary OpenCode sidecar versions.

Supersession note: `docs/decisions/2026-07-16-exact-dev-sidecar-immutable-launch.md` removes release-version-only and explicit source-launch acceptance. Current built-in execution requires the exact stamped development identity and a one-shot immutable launch ticket.

Any change that adds or modifies upstream OpenCode source and is consumed by `OpenCodeAvalonia.Runtime`, the reusable control, DebugHost, or a future sample host is incomplete until one of these is true:

- the supported custom runnable sidecar artifact used by `OpenCodeRuntimeSidecarResolver` is updated to include the upstream commit and the task records the artifact provenance
- an app-local or override custom sidecar path is intentionally documented as the supported artifact for that feature and validated as the running artifact
- the feature is unavailable/fail-closed until the repo-selected custom sidecar for this repo version contains the upstream change

The `upstream/opencode` submodule gitlink is necessary for source provenance, but it is not proof that the default product runtime uses that source.

The supported runtime launch boundary is intentionally narrow: resolve the exact stamped repo-selected development artifact, bind its verified bytes into a one-shot immutable launch ticket, and consume that ticket at process creation. Source-launch, official-sidecar, ambient-`PATH`, release-version-only, and mutable verified-path fallbacks are rejected because they make route availability or executed-byte identity machine-dependent and untraceable.

## Rationale
The default black-box runtime path launches a custom OpenCode sidecar, not the repo-local `upstream/opencode` TypeScript checkout. A source commit in the submodule can therefore be present in the repository while absent from the executable that DebugHost and the reusable control actually run.

Source-level tests, Bun tests, and fake-server .NET tests are useful, but they only prove source shape and adapter shape. They do not prove that the supported runtime artifact exposes the route, event, or behavior.

## Required Artifact Matrix
Every plan or commit that introduces an upstream-runtime seam must record:

- upstream OpenCode commit hash
- upstream base tag or release line used for the fork change
- parent OpenCodeAvalonia gitlink commit
- exact stamped development artifact path class and version
- whether the supported sidecar artifact contains the upstream commit
- runtime cache key or install path when it affects repeatability
- custom-sidecar capability gate or unsupported-artifact behavior
- live validation command proving the running artifact exposes the seam

## Rules
- Do not claim an upstream version bump is complete unless fork changes are rebased or ported onto that intended version, or the divergence is explicitly documented as non-runtime-affecting.
- Do not hardcode `Supports* = true` for a feature added only in the upstream source checkout unless the selected supported sidecar artifact is proven to contain it.
- If a runtime route or event can be absent from the repo-selected custom sidecar, fail closed with a clear operator-visible unsupported-runtime error and fix the repo sidecar/source alignment in the task that changes that seam. Do not add dynamic route negotiation solely to support unknown sidecar versions.
- Do not treat a reachable upstream submodule commit as a runnable artifact. Reachability prevents unfetchable gitlinks; it does not prove runtime availability.
- Do not mark product runtime features as fully implemented from source-only proof. Keep the control/sample affordance disabled until the exact stamped selected artifact proves the seam.
- New upstream runtime seams require validation against the same launch path the product uses by default, not only source tests or fake server tests.
- Do not add fallback layers that change the runtime binary source without recording artifact provenance; ambient user-machine executables are not a supported compatibility mechanism.

## Required Final Response Language
For upstream-runtime work, final responses must distinguish these states:

- source change committed and gitlink recorded
- supported sidecar artifact updated and validated
- feature disabled/fail-closed for unsupported sidecars
- artifact intake blocked or deferred

Do not use unqualified success language such as `No problems` for a runtime seam when supported artifact intake is incomplete.
