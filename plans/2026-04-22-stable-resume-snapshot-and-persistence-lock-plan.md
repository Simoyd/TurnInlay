# 2026-04-22 Stable Resume Snapshot And Persistence Lock Plan

## Status
Completed

## Why This Plan Exists
The active remaining-work plan identifies stable-resume snapshot and persistence as work piece `3`.

This separate plan narrows that work piece so it can be executed with much higher confidence and lower snapshot-contract churn.

This plan is the focused execution authority for work piece `3`.

## Authority Inputs
- `AGENTS.md`
- `docs/architecture/current-state.md`
- `docs/architecture/product-boundary.md`
- `docs/architecture/repo-map.md`
- `docs/reference/control-contract.md`
- `plans/2026-04-22-remaining-work-replan.md`
- current code in `src/OpenCodeAvalonia.Core`, `src/OpenCodeAvalonia.Runtime`, `src/OpenCodeAvalonia.Controls`, and relevant tests

## Scope
In scope:
- storage-root and persistence-option inputs for the built-in black-box path
- stable-resume snapshot schema and restore rules
- runtime-owned snapshot export/import implementation
- autosave behavior at recoverable boundaries
- pending approval/question restore behavior
- workspace/file checkpoint reference persistence when available
- snapshot migration/version gating rules
- restore-focused tests and durable docs

Out of scope:
- exact in-flight runtime continuation
- archived-history recall after compaction
- runtime packaging proof or RID hardening
- transcript virtualization/rendering work
- sample orchestration or sample host
- broad advanced-mode snapshot support beyond keeping the contracts honest

## Confidence
- overall confidence for this work piece with the locked decisions below: `87%`
- persistence inputs and autosave defaults: `96%`
- snapshot envelope and restore rules: `89%`
- runtime-owned export/import implementation: `90%`
- pending approval/question restore behavior: `83%`
- workspace/file checkpoint refs: `79%`
- migration/version gating: `85%`
- restore-focused tests: `91%`

The main remaining uncertainty is implementation complexity around best-effort checkpoint refs and conditional pending-interaction restore, not planning ambiguity.

## Locked Decisions

### 1. Built-In Black-Box Path First
- This pass implements stable resume for the built-in black-box runtime path first.
- Control snapshot methods remain convenience passthroughs over runtime-owned snapshot behavior.
- The preview/deferred `Session` path does not need full snapshot hardening in this pass.

### 2. Persistence Is Opt-In
- Even when the host provides a storage root, autosave is not implied.
- Persistence remains opt-in through host-owned persistence options.
- If persistence is disabled, snapshot export/import may still be used explicitly if supported, but automatic save behavior must remain off.

### 3. Stable Resume, Not Exact Continuation
- Restore must target the last recoverable stable boundary.
- Do not attempt exact continuation of arbitrary in-flight runtime internals.
- Running/cancelling states restore from the last recoverable boundary, not a raw in-flight stream position.

### 4. Pending Approval/Question Restore Policy
- Default goal: restore pending approvals/questions as pending when the snapshot contains a fully self-contained, directly representable request payload.
- Fallback rule: if restoring them as live pending would require extra runtime invariants, hidden context, or complex corner-case logic, downgrade to interrupted/ready with a visible interruption marker/notice instead.
- This work piece must implement one deterministic rule set and document it explicitly.

### 5. Include Workspace/File Checkpoint References Best-Effort
- The first stable-resume implementation should persist workspace/file checkpoint references when they are available.
- These refs are best-effort and may be local-cache/root dependent.
- Import must still succeed if checkpoint refs are missing or unusable, but restore fidelity may downgrade gracefully.

### 6. Shared Persistence Boundary Stays Locked
- Host owns:
  - enablement
  - storage root
  - autosave policy
  - retention policy
- Product owns inside that approved root:
  - snapshot schema
  - cache/manifest layout
  - restore/import mechanics
  - cleanup rules for product-owned persistence artifacts

### 7. Snapshot Format Direction
- Use a versioned runtime-owned snapshot envelope rather than a UI-owned format.
- Prefer a manifest-first shape with room for optional local cache sidecars rather than baking everything into fragile UI state.
- The exact on-disk layout can be finalized during implementation, but it must support schema-version checks and graceful missing-cache downgrade.

## Implementation Shape

### Required contract work
- `OpenCodeRuntimeConfiguration` or related built-in inputs:
  - add storage-root input
  - add persistence-options input for enablement/autosave/retention
- `OpenCodeSessionSnapshot`:
  - replace the minimal skeleton with a real versioned snapshot envelope
- `IOpenCodeSnapshotSession`:
  - keep runtime ownership of snapshot semantics
- control surface:
  - keep control methods as passthrough only

### Required runtime work
- implement `IOpenCodeSnapshotSession` on the built-in runtime session
- export a stable-resume envelope containing, at minimum:
  - schema version
  - capture time
  - session identity
  - transcript/messages and normalized parts
  - current model/variant/agent metadata
  - diagnostics and tool activity state needed for restore
  - pending approval/question payloads or explicit downgrade markers
  - recoverable-boundary metadata
  - best-effort workspace/file checkpoint refs when available
- import from that envelope into the built-in runtime path
- autosave on recoverable boundaries only when enabled

### Required restore behavior
- quiescent sessions restore to `Ready`
- interrupted running/cancelling sessions restore to the last recoverable stable point
- pending approvals/questions follow the locked conditional policy above
- missing/unusable checkpoint refs do not fail import; they reduce restore fidelity gracefully
- unsupported snapshot versions must fail clearly and honestly

### Avoid in this pass
- exact continuation of active streams
- archived-history recall implementation
- packaging proof
- advanced-mode snapshot parity work
- transcript virtualization/rendering changes except any tiny adjustments directly required for interruption markers

## Tests Required
- snapshot round-trip for a quiescent session
- interrupted run downgrade to a stable restorable state
- autosave disabled means no automatic writes
- autosave enabled writes at recoverable boundaries only
- pending approval restore when payload is fully restorable
- pending approval/question downgrade path when live restore is not safe
- missing/unusable checkpoint refs degrade gracefully instead of failing import
- unsupported schema version fails clearly

## Docs Required
- `docs/reference/control-contract.md`
  - storage/persistence inputs
  - stable-resume semantics
  - snapshot ownership and restore rules
  - pending approval/question restore policy
  - checkpoint-ref best-effort semantics
- `docs/architecture/product-boundary.md`
  - shared persistence boundary wording
  - stable-resume wording
- `docs/architecture/current-state.md`
  - live restore/persistence truth after implementation
- `plans/2026-04-22-remaining-work-replan.md`
  - work piece 3 confidence and execution authority note

## Outcome
- `OpenCodeControl` now exposes `StorageRoot` and `PersistenceOptions` for the built-in black-box path while keeping snapshot methods as passthrough-only convenience APIs.
- `OpenCodeRuntimeSession` now owns a real versioned stable-resume envelope through `OpenCodeSessionSnapshot`, with schema-version gating, recoverable-boundary export, and deterministic import behavior.
- Autosave now writes only when the built-in runtime reaches a recoverable boundary and only when persistence is enabled plus autosave is turned on.
- Pending approvals/questions now restore as local pending state only when their payload is fully self-contained; otherwise they downgrade to `Ready` with a visible restore notice.
- Workspace/file checkpoint refs are now captured best-effort and missing/unusable refs degrade gracefully instead of failing restore.
- Focused contract/runtime tests now cover JSON envelope round-trip, quiescent import/export, interrupted downgrade, autosave policy, pending-interaction restore/downgrade, missing checkpoint refs, and unsupported schema versions.

## Work Board
- [x] status: completed | owner: root | file scope: `src/OpenCodeAvalonia.Core`, `src/OpenCodeAvalonia.Controls`, docs | deliverable: storage/persistence inputs and snapshot contract expansion | verification: build + contract tests | blocker: none | done-when: snapshot contract is no longer a skeleton
- [x] status: completed | owner: root | file scope: `src/OpenCodeAvalonia.Runtime`, runtime tests | deliverable: runtime-owned export/import and autosave at recoverable boundaries | verification: restore-focused runtime tests | blocker: none | done-when: built-in path supports real stable resume
- [x] status: completed | owner: root | file scope: core/runtime/control docs and remaining-work plan | deliverable: durable docs for stable-resume behavior and fallback rules | verification: doc review against code/tests | blocker: none | done-when: docs match the implemented restore behavior

## Done When
- the built-in black-box path supports real runtime-owned snapshot export/import
- autosave is host-controlled and opt-in only
- stable resume restores from a recoverable boundary instead of promising exact in-flight continuation
- pending approvals/questions either restore as live pending when safely representable or deterministically downgrade with an interruption marker
- workspace/file checkpoint refs are persisted best-effort and missing refs degrade gracefully
- snapshot schema versioning and unsupported-version failure rules are explicit
- restore-focused tests cover round-trip, downgrade, autosave policy, and missing-checkpoint behavior
