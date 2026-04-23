# 2026-04-22 Remaining Work Replan

## Status
Superseded

## Why This Plan Exists
The first five implementation steps are now landed.

The repo now needs one active execution plan for everything that still remains after:

1. solution and first-wave projects
2. thin runtime smoke path
3. minimum core contracts
4. control baseline
5. thin rich surfaces

This plan has been superseded by `plans/2026-04-22-post-workpiece-3-rebaseline-plan.md`.

It remains as the checkpoint plan that carried the repo through work pieces `1`, `2`, and `3`.

The broader roadmap remains in `plans/2026-04-22-opencode-avalonia-control-first-plan.md`.
The completed first-five execution record remains in `plans/2026-04-22-first-five-implementation-lock-plan.md`.

## Authority Inputs
- `AGENTS.md`
- `docs/architecture/current-state.md`
- `docs/architecture/product-boundary.md`
- `docs/architecture/repo-map.md`
- `docs/reference/control-contract.md`
- `docs/architecture/upstream-opencode-investigation.md`
- `plans/2026-04-22-opencode-avalonia-control-first-plan.md`
- `plans/2026-04-22-first-five-implementation-lock-plan.md`
- current code under `src/` and `tests/`

## What Is Complete
- `OpenCodeAvalonia.sln` exists
- first-wave product projects exist under `src/`
- first-wave test projects exist under `tests/`
- the black-box control path is implemented end to end
- work piece 1 contract/lifecycle hardening is landed with explicit `ResetAsync()`, preview/deferred `Session` containment, explicit ownership rules, and stale approval/question completion safety
- work piece 2 runtime streaming correctness is landed with current upstream `{ type, properties }` parsing, session-aware event routing, non-fatal SSE retry/degrade behavior, stronger polling coverage, and focused runtime tests proving no upstream seam was required
- work piece 3 stable-resume snapshot and persistence is landed with control-level storage/persistence inputs, a versioned runtime-owned stable-resume envelope, opt-in autosave at recoverable boundaries only, deterministic restore downgrade rules, best-effort checkpoint refs, and restore-focused tests
- the runtime can start the repo-local upstream source path, create a session, stream updates, and cancel
- minimum normalized contracts are landed in `OpenCodeAvalonia.Core`
- `OpenCodeControl` baseline and thin rich surfaces are landed
- build and current first-wave tests pass in this workspace

## Six-Agent Review Result
The six xhigh review lanes are complete.

Reviewed lanes:
- contract, control boundary, and advanced-mode remaining work
- runtime implementation, upstream seam posture, and dependency blockers
- restore, persistence, and migration work
- control performance, rendering, and markdown work
- packaging proof, RID hardening, and sample/validation work
- integrated sequencing and confidence synthesis

## Locked Remaining-Work Defaults
- The black-box control path remains the real product path.
- The already-public `Session` path is now treated as preview or deferred work, not a near-term fully supported lane.
- No upstream source changes should be made unless runtime hardening proves a concrete supported-product gap.
- Stable resume remains a required product milestone, not optional polish.
- Runtime packaging proof remains outside the control package boundary.
- Sample orchestration and sample host still come after product restore, runtime, and performance work are credible.

## Remaining Work Breakdown

| Work piece | Scope | Blocker | Confidence |
| --- | --- | --- | --- |
| 1. Contract and lifecycle hardening | lock mode-switch rules, contain the preview `Session` path, add explicit `ResetAsync()` and ownership rules, fix stale host-bridge completion targeting, and explicitly defer host tool override/control while keeping built-in OpenCode tools working in v1 | no | `100%` |
| 2. Runtime streaming correctness and upstream gap proof | fix SSE event-shape parsing, improve retry/degraded polling behavior for the built-in path, expand runtime validation, and only then decide whether any upstream seam is truly required | no | `100%` |
| 3. Stable-resume snapshot and persistence | add storage/persistence inputs, define stable-resume schema and restore rules, implement runtime-owned export/import and host-controlled opt-in autosave at recoverable boundaries, persist best-effort workspace/file checkpoint refs, and add migration/round-trip tests | no | `100%` |
| 4. Control performance and rendering hardening | move away from full transcript rebuilds, add incremental updates, virtualization/bounded caches, lifecycle-safe rebind behavior, markdown support, and richer diagnostics/message-action polish | yes | `61%` |
| 5. Runtime packaging proof and RID hardening | prove a supported packaged runtime path that does not depend on the repo-local upstream checkout or consumer-time Bun, choose the first RID matrix, and remove the Windows `openai` repair from the supported path | yes | `57%` |
| 6. Sample orchestration baseline | add the smallest readable sample run loop with one conversation, one active run, approval/question pause/resume, tool activity visibility, and external-open delegation without becoming product authority | no for product core, yes for sample lane | `84%` |
| 7. Sample host and final validation closure | add the minimal host, OS-level open delegation, packaging/sample smoke coverage, and the final validation matrix across restore, runtime, control, packaging, and sample paths | no for product core, yes for final closure | `78%` |

## Sequenced Execution Order

### 1. Contract And Lifecycle Hardening
Status:
- completed

Why first:
- current mode exclusivity is documented but not enforced cleanly in code
- owned-session teardown on unload or detach is incomplete
- stale host-bridge completions can currently target the wrong session after rebind
- tool mediation stance still needed an explicit contract-level decision at this checkpoint

Deliverables:
- explicit mode transition/reset rules in code and docs
- explicit `ResetAsync()` lifecycle boundary for an active control instance
- no auto-dispose on visual detach
- request-to-originating-session binding for approvals and questions
- explicit decision on v1 tool mediation: built-in tool execution stays, host override/control seam is deferred
- tests for rebind, unload, and stale host-bridge completion behavior

Execution authority for this work piece now lives in `plans/2026-04-22-contract-and-lifecycle-hardening-lock-plan.md`.
That lock plan now serves as the completed execution record for work piece 1.

### 2. Runtime Streaming Correctness And Upstream Gap Proof
Status:
- completed

Why second:
- current SSE handling appears mismatched to the actual upstream event shape
- the polling fallback is too narrow to be treated as true runtime hardening

Deliverables:
- correct SSE parsing against upstream `{ type, properties }` payload shape
- retry SSE in the background and degrade to polling when SSE fails
- runtime tests for event shape, disconnect/reconnect, and longer-running active states
- updated assessment of whether any upstream seam is still required

Execution authority for this work piece now lives in `plans/2026-04-22-runtime-streaming-correctness-lock-plan.md`.
That lock plan now serves as the completed execution record for work piece 2.

### 3. Stable-Resume Snapshot And Persistence
Status:
- completed

Why third:
- the current snapshot seam is only a skeleton
- stable resume is still one of the main remaining product milestones

Deliverables:
- storage root and persistence options in the built-in path
- real snapshot envelope and schema versioning rules
- runtime-owned export/import implementation
- interrupted-state downgrade rules
- host-controlled opt-in autosave rules at recoverable boundaries
- pending approval/question restore-or-downgrade rules
- best-effort workspace/file checkpoint refs with graceful missing-ref downgrade
- restore-focused tests and migration guards

Execution authority for this work piece lived in `plans/2026-04-22-stable-resume-snapshot-and-persistence-lock-plan.md`.
That lock plan now serves as the completed execution record for work piece 3.

### 4. Control Performance And Rendering Hardening
Why fourth:
- current transcript rendering still rebuilds the entire transcript on every sync
- virtualization, bounded caches, and markdown are not yet started in a real way

Deliverables:
- incremental sync keyed by change kind and message identity
- transcript virtualization or another bounded rendering strategy
- bounded per-message render caches
- markdown capability and rendering support
- diagnostics/message-action polish
- long-session and compaction-aware tests

### 5. Runtime Packaging Proof And RID Hardening
Why fifth:
- the runtime is currently proven only as a repo-local dev-backed path
- supported consumer packaging still needs real proof

Deliverables:
- first supported packaged runtime path in `OpenCodeAvalonia.Runtime`
- chosen first RID matrix
- runtime asset resolution that stays outside the control package
- no supported-path dependency on repo-local upstream layout or Bun on the consumer machine
- no supported-path dependency on the current Windows `openai` repair workaround
- packaging and RID smoke tests

### 6. Sample Orchestration Baseline
Why sixth:
- sample work should demonstrate the settled product/runtime boundary, not invent a temporary one

Deliverables:
- one readable run loop under `samples/`
- one conversation
- one active run
- cancel support
- approval/question mediation and tool activity visibility demonstration
- external-open delegation

### 7. Sample Host And Final Validation Closure
Why last:
- the host should prove embeddability after the product boundary and runtime path are stable enough to demonstrate honestly

Deliverables:
- minimal host embedding `OpenCodeControl`
- host wiring for approvals and external opens
- no embedded editor/browser/viewer drift
- final validation matrix across build, tests, restore, runtime packaging, sample orchestration, and sample host smoke paths

## Remaining Open Questions
- what exact first RID matrix should be supported in the first runtime packaging proof
- whether markdown should remain a control-local render concern over text parts or become a richer explicit message/render contract
- how broad the first stable-resume snapshot schema should be beyond the minimum recoverable boundary

## Validation Additions Required
- control unload/rebind lifecycle tests
- snapshot round-trip, interrupted-state downgrade, autosave, pending-interaction, checkpoint-ref, and schema-version tests
- long-transcript and compaction-aware control tests
- packaging and RID smoke tests
- sample orchestration smoke tests
- sample host smoke tests

## Six-Agent Review Checklist
- [x] status: done | owner: Agent 1 | file scope: `docs/reference/control-contract.md`, `docs/architecture/product-boundary.md`, `src/OpenCodeAvalonia.Core`, `src/OpenCodeAvalonia.Controls` | deliverable: review remaining contract, control-boundary, and advanced-mode work after the landed first five steps | verification: reconciled current code against current docs and identified remaining contract closures | blocker: none | done-when: contract and boundary remaining work is explicit
- [x] status: done | owner: Agent 2 | file scope: `src/OpenCodeAvalonia.Runtime`, `tests/OpenCodeAvalonia.Runtime.Tests`, `upstream/opencode` | deliverable: review runtime implementation, upstream seam posture, local dependency blockers, and what remains for stable runtime support | verification: direct code and upstream evidence | blocker: none | done-when: remaining runtime work and upstream gap posture are explicit
- [x] status: done | owner: Agent 3 | file scope: `src/OpenCodeAvalonia.Core`, `src/OpenCodeAvalonia.Runtime`, `docs/reference/control-contract.md` | deliverable: review snapshot, restore, persistence, and migration work still required after the landed snapshot skeleton | verification: reconciled current contracts and runtime code against the stable-resume goal | blocker: none | done-when: remaining restore and persistence work is explicit
- [x] status: done | owner: Agent 4 | file scope: `src/OpenCodeAvalonia.Controls`, `tests/OpenCodeAvalonia.Controls.Tests`, `docs/reference/control-contract.md` | deliverable: review transcript performance, rendering, markdown, diagnostics polish, and other remaining control work after the baseline and thin rich surfaces landed | verification: reconciled current control code and tests against performance and UX goals | blocker: none | done-when: remaining control and performance work is explicit
- [x] status: done | owner: Agent 5 | file scope: `docs/architecture/product-boundary.md`, `plans/2026-04-22-opencode-avalonia-control-first-plan.md`, current repo structure | deliverable: review sample orchestration, sample host, packaging proof, RID hardening, and validation work that remains outside the product core | verification: reconciled remaining sample and packaging work against the product boundary | blocker: none | done-when: remaining sample, packaging, and validation work is explicit
- [x] status: done | owner: Agent 6 | file scope: all current authority docs, plans, `src/`, and `tests/` | deliverable: integrated review that turns the remaining work into a smallest-correct structured execution plan with confidence levels | verification: synthesized all lanes into one remaining-work sequence | blocker: none | done-when: an updated remaining-work structure is explicit and sequenced

## Work Board
- [x] status: completed | owner: root | file scope: `src/OpenCodeAvalonia.Controls`, `src/OpenCodeAvalonia.Core`, `docs/reference/control-contract.md`, `docs/architecture/product-boundary.md` | deliverable: contract/lifecycle hardening and preview-mode containment | verification: targeted control and contract tests | blocker: none | done-when: work piece 1 is complete
- [x] status: completed | owner: root | file scope: `src/OpenCodeAvalonia.Runtime`, `tests/OpenCodeAvalonia.Runtime.Tests`, upstream evidence docs if needed | deliverable: runtime streaming correctness and upstream gap proof | verification: focused runtime event-shape, degraded-stream, and smoke tests plus `dotnet build OpenCodeAvalonia.sln` and `dotnet test OpenCodeAvalonia.sln --no-build` | blocker: none | done-when: work piece 2 is complete
- [x] status: completed | owner: root | file scope: `src/OpenCodeAvalonia.Core`, `src/OpenCodeAvalonia.Runtime`, `src/OpenCodeAvalonia.Controls`, `tests/OpenCodeAvalonia.Core.Tests`, `tests/OpenCodeAvalonia.Runtime.Tests` | deliverable: stable-resume snapshot and persistence | verification: snapshot round-trip, interrupted-state downgrade, autosave, pending-interaction, checkpoint-ref, and schema-version tests plus `dotnet build OpenCodeAvalonia.sln` and `dotnet test OpenCodeAvalonia.sln --no-build` | blocker: none | done-when: work piece 3 is complete
- [ ] status: pending | owner: root | file scope: `src/OpenCodeAvalonia.Controls`, `tests/OpenCodeAvalonia.Controls.Tests` | deliverable: control performance and rendering hardening | verification: long-session, lifecycle, and rendering tests | blocker: none | done-when: work piece 4 is complete
- [ ] status: pending | owner: root | file scope: `src/OpenCodeAvalonia.Runtime`, packaging docs/metadata, `tests/OpenCodeAvalonia.Runtime.Tests` | deliverable: runtime packaging proof and RID hardening | verification: packaging and RID smoke tests | blocker: first RID matrix still needs locking | done-when: work piece 5 is complete
- [ ] status: pending | owner: root | file scope: `samples/OpenCodeAvalonia.SampleOrchestration`, `tests/OpenCodeAvalonia.SampleOrchestration.Tests` | deliverable: sample orchestration baseline | verification: orchestration smoke tests | blocker: product restore/runtime path should be credible first | done-when: work piece 6 is complete
- [ ] status: pending | owner: root | file scope: `samples/OpenCodeAvalonia.SampleHost`, sample validation docs/scripts if needed | deliverable: sample host and final validation closure | verification: host smoke plus final validation matrix | blocker: sample orchestration and runtime packaging proof should land first | done-when: work piece 7 is complete

## Done When
- the repo has one active remaining-work authority after the completed first five steps
- the black-box path is lifecycle-safe and the preview/deferred `Session` path is contained honestly
- stable resume works from a host-approved persistence root
- transcript updates and rendering are bounded enough for long sessions
- the runtime has a proven packaged consumer path on an explicit RID matrix
- the sample orchestration and sample host demonstrate the real settled product boundary instead of compensating for missing product work
- the repo has honest validation across runtime, restore, control, packaging, and sample lanes
