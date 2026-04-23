# 2026-04-22 Runtime Product Closure Lock Plan

## Status
Completed

## Why This Plan Exists
The active forward plan identifies `Runtime Product Closure` as the first remaining blocker between a repo-local working runtime and a downstream-usable product.

This separate plan narrows that work into one bounded execution unit so an implementation agent can move end-to-end without reopening settled control, restore, or sample boundary decisions.

This is the focused execution authority for forward-plan work piece `1`.

## Authority Inputs
- `AGENTS.md`
- `docs/architecture/current-state.md`
- `docs/architecture/product-boundary.md`
- `docs/architecture/repo-map.md`
- `docs/reference/control-contract.md`
- `plans/2026-04-22-post-workpiece-3-rebaseline-plan.md`
- current code in `src/OpenCodeAvalonia.Runtime`, `src/OpenCodeAvalonia.Core`, and relevant tests
- current upstream evidence under `upstream/opencode`

## Scope
In scope:
- define and prove the first supported packaged runtime path in `OpenCodeAvalonia.Runtime`
- lock the first cross-platform RID matrix
- separate the supported packaged path from the repo-local dev source-launch path
- remove supported-path dependence on repo-local `upstream/opencode`
- remove supported-path dependence on consumer-time Bun
- eliminate the Windows `openai` repair from the supported path
- add runtime-owned autosave discovery/restore from `StorageRoot`
- add workspace mismatch handling on snapshot import
- complete retention semantics across autosave/session directories
- add packaging/RID/runtime smoke validation
- update durable docs and the forward plan in the same turn

Out of scope:
- transcript virtualization/rendering work
- markdown contract/rendering work
- sample orchestration/sample host
- advanced-mode hardening
- broad upstream refactors unrelated to a proven packaging/runtime blocker

## Confidence
- overall confidence for this work piece with the defaults below: `82%`
- packaged runtime path definition: `80%`
- first cross-platform RID matrix implementation: `74%`
- removal of supported-path Bun/upstream dependency: `86%`
- Windows `openai` workaround elimination in supported path: `71%`
- autosave discovery/restore closure: `88%`
- retention semantics closure: `83%`
- packaging/RID/runtime smoke validation: `84%`

The main remaining uncertainty is platform packaging detail, not product-boundary ambiguity.

## Execution Notes
- This pass is locking the first supported runtime path to an upstream-release sidecar binary flow owned by `OpenCodeAvalonia.Runtime`.
- The supported path will prefer app-local packaged sidecar assets when present and otherwise install the matching release asset into a runtime-owned local cache.
- The repo-local `upstream/opencode` plus Bun source-launch path will remain available only behind an explicit dev-only opt-in.

## Assumptions And Unknowns
- Assumption: upstream CLI release assets for the current pinned version remain publicly downloadable from GitHub releases.
- Assumption: the Bun-built CLI binaries are self-contained enough that the supported path does not need the repo-local source tree, Bun, or the current Windows `openai` repair step.
- Assumption: the first supported RID matrix should align with the upstream desktop sidecar defaults unless repo-local validation proves a concrete mismatch.
- Unknown: whether the first package proof should embed sidecars directly into the runtime package immediately or keep the runtime-owned cache install as the first supported proof while preserving an app-local packaged-assets seam.
- Resolution for this pass: prefer a runtime-owned packaged sidecar path that already supports app-local packaged assets, prove it with runtime smoke validation, and avoid delaying closure on large binary check-ins.

## Outcome
- The supported runtime path now resolves a pinned upstream-release sidecar binary for the current RID, prefers app-local packaged assets when present, and otherwise installs the sidecar into a runtime-owned local cache.
- The repo-local `upstream/opencode` plus Bun source-launch path remains available only behind `OPENCODE_AVALONIA_ENABLE_DEV_SOURCE_LAUNCH=1`.
- The supported path no longer depends on the repo-local upstream layout, downstream Bun, or the prior Windows `openai` repair step.
- Runtime startup now restores the latest compatible autosave from `StorageRoot` when persistence is enabled, warns on workspace mismatch during import, and trims autosave retention across workspace session directories.
- Validation now covers supported packaged-sidecar startup, RID-matrix asset reachability, restore from autosave, workspace mismatch notice behavior, and workspace-wide retention.
- No upstream source changes were needed.

## Locked Decisions

### 1. Supported Path vs Dev Path Must Diverge Cleanly
- The repo-local source-launch path that uses `upstream/opencode` plus Bun remains valid for developer smoke/testing.
- It is not the supported downstream product path.
- This work piece must create a separate supported packaged runtime path and keep the dev path available only as a dev/test fallback.

### 2. Cross-Platform First
- The first supported packaged runtime proof should aim cross-platform first rather than Windows-only.
- The exact initial RID matrix still needs to be locked during execution, but the agent should optimize for a multi-platform shape from the start, not a Windows-only architecture that must be undone later.

Locked first RID matrix for this pass:
- `win-x64` -> `opencode-windows-x64-baseline.zip`
- `win-arm64` -> `opencode-windows-arm64.zip`
- `linux-x64` -> `opencode-linux-x64-baseline.tar.gz`
- `linux-arm64` -> `opencode-linux-arm64.tar.gz`
- `osx-x64` -> `opencode-darwin-x64-baseline.zip`
- `osx-arm64` -> `opencode-darwin-arm64.zip`

Reasoning:
- this matches the upstream desktop sidecar selection already used by the upstream repo for broadest x64 compatibility while still covering arm64 on all three major host families

### 3. Runtime Packaging Boundary Stays Outside The Control Package
- `OpenCodeAvalonia.Controls` must remain free of bundled runtime assets.
- Any packaged runtime artifacts, launch helpers, extraction logic, or asset resolution should remain inside `OpenCodeAvalonia.Runtime` or runtime-adjacent packaging metadata.

### 4. Consumer-Time Bun Must Not Be Part Of The Supported Path
- Bun remains acceptable for repo-local development and upstream source-backed testing.
- Bun must not remain a required dependency for downstream consumers on the supported packaged runtime path.

### 5. Runtime Product Closure Includes Persistence Closure Residuals
- This pass should close the remaining runtime-owned persistence gaps that were folded out of the stable-resume lane:
  - autosave discovery/restore from `StorageRoot`
  - workspace mismatch handling
  - retention semantics across session directories

### 6. Upstream Changes Are Still Gated
- Prefer repo-side runtime packaging/launch solutions first.
- If a concrete upstream blocker is discovered, the pass may land the smallest generic upstream seam needed.
- Any such seam must stay platform-neutral and tightly scoped to the proven blocker.

## Implementation Shape

### Required runtime work
- define one supported packaged runtime path distinct from source-launch mode
- add runtime asset resolution/launch behavior for the chosen RID matrix
- keep repo-local `upstream/opencode` launch available only as a development/test path
- make supported-path launch independent from Bun and repo-local upstream source layout
- integrate or replace the current Windows `openai` workaround so the supported path is self-contained and deterministic

### Required persistence closure
- add runtime-owned autosave discovery/load APIs from `StorageRoot`
- reject or clearly warn on workspace mismatch during import
- apply retention cleanup across session directories, not only inside the current session folder

### Required validation
- packaged runtime smoke validation for each supported RID
- restore-from-autosave validation through the supported runtime path
- validation that the supported path no longer depends on Bun or repo-local upstream layout

### Avoid in this pass
- transcript perf/render changes
- markdown work
- sample/reference host work
- preview/deferred advanced-mode hardening

## Execution Defaults
- preserve current repo-local upstream/Bun source-launch behavior for dev/test only
- prefer the smallest packaged runtime path that can honestly be called supported
- keep the runtime packaging story product-owned and explicit rather than silently relying on external preinstalls
- treat packaging proof as incomplete until smoke validation passes on the locked RID matrix

## Required Docs Changes
- `docs/architecture/current-state.md`
  - runtime product closure truth
  - supported runtime path vs dev source-launch path
- `docs/architecture/repo-map.md`
  - runtime project role wording if needed
- `docs/reference/control-contract.md`
  - only if runtime-facing persistence/restore discovery APIs become part of the public host story
- `plans/2026-04-22-post-workpiece-3-rebaseline-plan.md`
  - work piece `1` confidence and execution authority note

## Work Board
- [x] status: completed | owner: root | file scope: `src/OpenCodeAvalonia.Runtime`, runtime packaging metadata/docs | deliverable: first supported packaged runtime path and RID matrix | verification: packaged runtime smoke tests plus RID matrix asset coverage | blocker: none | done-when: supported path is distinct from dev source-launch path
- [x] status: completed | owner: root | file scope: `src/OpenCodeAvalonia.Runtime`, runtime tests | deliverable: supported path no longer depends on repo-local upstream/Bun and no longer needs the Windows repair workaround | verification: runtime smoke tests on supported path | blocker: none | done-when: supported path is deterministic and self-contained enough for downstream use
- [x] status: completed | owner: root | file scope: `src/OpenCodeAvalonia.Runtime`, core/runtime tests, docs | deliverable: autosave discovery/restore closure, workspace mismatch handling, and retention semantics | verification: restore/retention tests | blocker: none | done-when: runtime-owned persistence closure residuals are complete

## Done When
- the repo has one supported packaged runtime path in `OpenCodeAvalonia.Runtime`
- the supported path is distinct from the dev-only repo-local upstream/Bun source-launch path
- downstream use of the supported path does not require repo-local upstream source layout or Bun
- the supported path no longer relies on the current Windows `openai` repair workaround
- the first cross-platform RID matrix is explicit and validated
- runtime-owned autosave discovery/restore from `StorageRoot` is available
- workspace mismatch and retention semantics are handled honestly
- docs and the forward plan reflect the new runtime truth
