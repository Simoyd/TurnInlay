# 2026-04-22 Post-Workpiece-3 Rebaseline Plan

## Status
Superseded historical execution record.

Current authority is `plans/2026-05-01-cleanup-readiness-lockdown-plan.md`, `docs/architecture/current-state.md`, and the current decision records under `docs/decisions/`. This plan is preserved as historical evidence for the post-workpiece-3 rebaseline; it is not active execution authority and must not be used to reopen stale runtime, sidecar, sample, or transcript-rendering claims.

## Why This Plan Exists
Work pieces `1`, `2`, and `3` are now landed.

The repo needed a fresh structured forward plan based on the actual current code, tests, contracts, runtime posture, and product boundary after those completed passes, not just the earlier remaining-work grouping.

This plan was the active execution authority at the time it was written. It is now superseded by the 2026-05-01 cleanup/readiness plan, current-state dashboard, and current decision records named above.

## Authority Inputs
- `AGENTS.md`
- `docs/architecture/current-state.md`
- `docs/architecture/product-boundary.md`
- `docs/architecture/repo-map.md`
- `docs/reference/control-contract.md`
- `docs/architecture/upstream-opencode-investigation.md`
- `plans/2026-04-22-opencode-avalonia-control-first-plan.md`
- `plans/2026-04-22-remaining-work-replan.md`
- current code under `src/`
- current tests under `tests/`

## What Is Complete
- first-wave solution, product projects, and test projects
- black-box control path end to end
- work piece `1`: contract/lifecycle hardening
- work piece `2`: runtime streaming correctness and upstream gap proof
- work piece `3`: stable-resume snapshot and persistence for the current goal
- forward work piece `1`: Runtime Product Closure
- forward work piece `2`: Control Transcript Performance Baseline
- current first-wave builds and tests in this workspace

## Locked Defaults Moving Forward
- The black-box control path remains the real product path.
- Advanced mode remains explicitly preview/deferred and is not part of the active execution plan.
- Product work stays under `src/`; sample/reference work stays under `samples/`.
- No upstream source changes should be made unless a concrete supported-product gap remains after repo-side fixes.
- Runtime packaging should not be read from this historical plan as cross-platform first-RC scope. Current first-RC sidecar support is custom-only and current-RID only; RID-aware seams remain future packaging groundwork.
- Markdown should now be treated as an explicit structured contract/rendering concern rather than only a renderer decision over plain text.
- Sample/reference work must demonstrate the product boundary, not compensate for missing product work.

## Six-Agent Rebaseline Result
The six xhigh review lanes were completed against the current code, tests, docs, and plans.

Reviewed lanes:
- contract/boundary reality and advanced-mode deferral
- runtime/packaging/dependency posture
- restore/persistence residuals
- control performance/rendering/markdown work
- sample/reference integration and release-readiness work
- integrated forward-plan synthesis

## Rebaselined Forward Plan

### 1. Runtime Product Closure
Scope:
- prove the first supported packaged runtime path in `OpenCodeAvalonia.Runtime`
- historical goal at the time: lock a first cross-platform RID matrix; current superseding truth is first-RC current-RID custom sidecar only
- remove supported-path dependence on repo-local `upstream/opencode`
- remove supported-path dependence on consumer-time Bun
- eliminate the Windows `openai` repair from the supported path
- add runtime-owned autosave discovery/restore from `StorageRoot`
- add workspace-mismatch handling on import
- complete retention semantics across autosave/session directories
- add packaging/RID/runtime smoke coverage

Why first:
- this is now the biggest blocker between “works in this repo” and “usable as a real downstream product”

Status: completed

Outcome:
- the supported runtime path moved into `OpenCodeAvalonia.Runtime`, but this historical `upstream-release sidecar` wording is superseded by the current custom-sidecar-only policy
- the old cross-platform RID matrix claim is superseded; first RC supports only this repo's selected current-RID custom sidecar identity, currently release `1.14.24-avalonia.20260427.1` or stamped dev `1.14.24-avalonia.dev`, through the app-local or override path, while arbitrary `1.14.24-avalonia.*` suffixes and multi-RID package acquisition remain unsupported current work
- the supported path no longer depends on repo-local `upstream/opencode`, downstream Bun, or the Windows `openai` repair workaround
- runtime-owned autosave discovery/restore, workspace-mismatch warning, and workspace-wide retention across session directories are now landed
- no upstream source changes were needed

Execution authority for this work piece now lives in `plans/2026-04-22-runtime-product-closure-lock-plan.md`.

### 2. Control Transcript Performance Baseline
Scope:
- stop full transcript rebuilds on every session change
- make transcript sync incremental and keyed by message identity and change kind
- add a bounded/virtualized transcript rendering strategy
- add bounded per-message caches for transcript rendering
- remove duplicate event re-raising caused by full sync churn
- add long-session and compaction-aware control tests

Why second:
- transcript scale and update cost are still product-critical blockers even with the current black-box path working

Status: completed

Outcome:
- transcript sync now applies selective updates by `OpenCodeSessionChangeKind` instead of full control/view-model rebuilds on every session refresh
- transcript items are reused by stable message id and updated incrementally without relying on `Messages.Clear()` for normal refreshes
- historical claim superseded: the transcript surface has incremental/keyed update and bounded render-cache work, but true `ListBox`/`VirtualizingStackPanel` virtualization is not current implemented truth and is future work after Zellij-parity host usage evidence
- approval/question host-facing events are now edge-triggered for unchanged pending request ids
- focused control tests now cover long streaming histories, compaction-heavy updates, and virtualization behavior

Execution authority for this work piece now lives in `plans/2026-04-22-control-transcript-performance-baseline-lock-plan.md`.

### 3. Explicit Markdown And Rendering Polish
Scope:
- make markdown an explicit structured contract/rendering concern
- add markdown capability/toggle support in the normalized model
- implement markdown rendering on top of the stabilized transcript/update pipeline
- add bounded markdown/render caching
- polish diagnostics and message actions on top of that pipeline
- add markdown/render-focused tests

Why third:
- markdown is now clearer as a structured rendering feature, but it should sit on top of the transcript-performance baseline instead of preceding it

Status: completed

Outcome:
- markdown is now explicit in the normalized model through `OpenCodeTextFormat`, `SupportsMarkdown`, and the `ShowMarkdown` feature toggle
- the control now renders markdown-formatted text as safe structured text/code blocks on top of the stabilized transcript pipeline instead of treating markdown as a separate browser/document world
- bounded markdown parse/render caching now sits alongside the existing per-message render cache
- fenced code blocks now support copy plus lightweight syntax highlighting
- diagnostics rendering and message actions are now materially more polished, including structured diagnostics chips and open-external affordances for rendered markdown/file targets
- focused core/control tests now cover markdown rendering, toggle fallback, code-block copy/highlighting, diagnostics/message actions, and bounded markdown/render cache behavior

Execution authority for this work piece now lives in `plans/2026-04-23-explicit-markdown-and-rendering-polish-lock-plan.md`.

### 4. Reference Integration Slice
Scope:
- add a thin sample host embed proof that shows `OpenCodeControl` can be embedded honestly
- add the smallest readable sample orchestration loop
- keep approvals/questions composer-contained by default, with host-mediated dialogs only through explicit opt-in routing
- show tool activity visibility without introducing a sample-only host tool override/control seam
- keep OS-delegated open behavior
- avoid turning sample code into framework/product authority
- add sample smoke coverage

Why fourth:
- sample/reference work should demonstrate the settled product/runtime path, not compensate for missing product work

Pre-start gate from `plans/2026-04-23-pre-reference-integration-full-review.md`: closed through `plans/2026-04-23-pre-reference-integration-closure-plan.md`.

Fresh host-integration readiness review: `plans/2026-04-23-host-integration-readiness-review.md` completed a six-lane second review and recommended one narrow hardening/design gate before sample implementation.

Focused execution record for that gate: `plans/2026-04-23-pre-host-integration-hardening-plan.md`.

Reference Integration Slice design: `plans/2026-04-23-reference-integration-slice-design-plan.md`.

Reference Integration Slice closure record: `plans/2026-04-24-reference-integration-epic-closure-plan.md`.

Status: completed

Outcome:
- the barebones sample host remains a debug container over one black-box `OpenCodeControl`
- external opens stay delegated through `HostBridge`
- approvals/questions stay composer-contained by default and route to host dialogs only when the sample's explicit startup toggle is enabled
- sample-host tests prove both routing states without live runtime startup
- `samples/OpenCodeAvalonia.SampleOrchestration` is rejected by the 2026-05-02 decision; repeated product-worthy sample integration glue belongs under `src/`, while sample-shell/demo convenience stays inside sample host projects

Closed gate items:
- blocked-state submit behavior in both UI and method paths
- exception-safe async UI handlers routed through `ErrorRaised`
- focused control regression coverage for both behaviors
- focused runtime restore/autosave regression coverage for safe pending-question restore, unsafe pending-approval downgrade, and corrupted autosave fallback

Pre-host hardening/design gate closed on `2026-04-23`:
- session change notifications now coalesce as flags-based change sets
- control-raised public events are UI-thread safe
- `StartAsync` is guarded against concurrent startup/reset races and disposes any started owned session if binding fails
- host-bridge approval/question awaits are reset-aware and cancellation-token-bound
- programmatic submit gating now matches `AllowUserInput` and valid `Ready` state semantics
- runtime command failure recovery now covers submit/cancel/approval/question commands
- event-vs-`HostBridge` precedence is documented and tested for approvals/questions and external opens
- the small Reference Integration Slice design now exists with workspace/storage policy and smoke criteria

Release posture is explicitly deferred until after host integration, including CI, package metadata, `dotnet pack`, native sidecar bundling rules, sidecar integrity verification, cross-platform CI execution, and the full release-regression matrix.

Confidence: completed

### 4A. Composer Runtime Command Seam And Power-User UI Roadmap
Scope:
- prepare normalized contracts for primary agent selection, slash commands, file/subagent mentions, and one-shot user shell commands
- keep those features mapped to upstream runtime/server routes rather than upstream TUI/app UI code
- update future UI plans so a pro OpenCode user can expect build/plan/custom agent selection, `@` mentions, `/` commands, `!` shell commands, compact, undo/redo, fork, share/unshare, and command palette integration where capabilities and host policy allow
- keep child/subagent session navigation as host-owned navigation requests rather than control-owned tabs

Why inserted:
- the current control already has transcript, model, variant, approval, attachment, tool-detail, reasoning, markdown, and compaction visibility, but expert daily OpenCode usage also depends on composer-level command affordances
- adding the runtime seam first prevents the future UI from hand-coding upstream behavior or moving integration to the wrong level

Status: completed for runtime/contract preparation; UI implementation remains future work

Outcome:
- `OpenCodeSessionCapabilities` now carries agent, command, file mention, and shell command capability metadata
- `OpenCodeRuntimeSession` now maps optional composer-power-user interfaces to upstream `/agent`, `/command`, `/find/file`, `/session/{id}/command`, and `/session/{id}/shell`
- structured prompt submissions can carry ordered text/file/agent-mention parts for future `@` support
- future UI work is explicitly scoped to Avalonia-native built-ins over normalized contracts, not an upstream TUI/app shell clone

Execution authority for this seam lives in `plans/2026-04-24-composer-runtime-command-seam-plan.md`.

### 5. Final Validation And Release Readiness
Scope:
- run the full build/test/package matrix
- add the missing long-session/perf validation lanes
- add packaging/RID smoke validation
- add sample orchestration and sample host smoke validation
- reconcile all durable docs with the final product/reference state

Why last:
- release-readiness only means something once runtime packaging, transcript scaling, markdown, and reference integration are all credible

Confidence: `79%`

## Execution Order
1. Composer power-user UI slice over the normalized runtime command seam, if prioritized before release readiness
2. Layout/Zellij sample evolution, if prioritized before release readiness
3. Final Validation And Release Readiness

## What Is Now Treated As Closed
- contract/lifecycle hardening for the black-box path
- runtime streaming correctness for the built-in path
- stable-resume snapshot/persistence for the current goal, including runtime-owned autosave discovery/retention/workspace mismatch closure through Runtime Product Closure
- Runtime Product Closure
- Control Transcript Performance Baseline
- Explicit Markdown And Rendering Polish
- Composer Runtime Command Seam And Power-User UI Roadmap runtime/contract preparation
- pre-reference integration control-correctness closure gate
- Reference Integration Slice
- no near-term hardening of advanced mode

## Open Questions Still Worth Tracking
- whether autosave discovery should surface only as runtime APIs or also gain extra host convenience helpers later

## Pre-Reference Integration Gate
Closed on `2026-04-23` through `plans/2026-04-23-pre-reference-integration-closure-plan.md`.

The next honest step is now layout/Zellij sample evolution or final validation/release readiness, depending on user priority.

## Confidence Summary
| Work piece | Confidence |
| --- | --- |
| Runtime Product Closure | completed |
| Control Transcript Performance Baseline | completed |
| Explicit Markdown And Rendering Polish | completed |
| Reference Integration Slice | completed |
| Final Validation And Release Readiness | `79%` |

## Six-Agent Review Checklist
- [x] status: done | owner: Agent 1 | file scope: `docs/reference/control-contract.md`, `docs/architecture/product-boundary.md`, `src/OpenCodeAvalonia.Core`, `src/OpenCodeAvalonia.Controls` | deliverable: review current contract/control boundary truth, preview/deferred advanced-mode posture, and any remaining boundary work | verification: reconciled code against current docs and identified what still remains vs what is done | blocker: none | done-when: contract/boundary remaining work is explicit
- [x] status: done | owner: Agent 2 | file scope: `src/OpenCodeAvalonia.Runtime`, `tests/OpenCodeAvalonia.Runtime.Tests`, `upstream/opencode` | deliverable: review runtime, dependency posture, packaging readiness, and any remaining upstream risk after streaming correctness and stable-resume work | verification: direct code and upstream evidence | blocker: none | done-when: runtime/packaging remaining work is explicit
- [x] status: done | owner: Agent 3 | file scope: `src/OpenCodeAvalonia.Runtime`, `src/OpenCodeAvalonia.Core`, `docs/reference/control-contract.md` | deliverable: review stable-resume implementation to determine what truly remains versus what can now be treated as closed | verification: reconciled current code/tests against stable-resume goals and docs | blocker: none | done-when: restore/persistence residual work is explicit
- [x] status: done | owner: Agent 4 | file scope: `src/OpenCodeAvalonia.Controls`, `tests/OpenCodeAvalonia.Controls.Tests`, relevant docs | deliverable: review control performance, transcript rendering, markdown, diagnostics/action polish, and UX hardening work still needed | verification: reconciled control code/tests against product goals and current docs | blocker: none | done-when: remaining control/UX/perf work is explicit
- [x] status: done | owner: Agent 5 | file scope: `samples/`, `tests/`, relevant docs/plans | deliverable: review sample orchestration, sample host, validation closure, and packaging/release-readiness work still needed without letting sample become product authority | verification: reconciled current empty sample state and validation gaps against product boundary | blocker: none | done-when: sample/validation remaining work is explicit
- [x] status: done | owner: Agent 6 | file scope: all authority docs, plans, `src/`, and `tests/` | deliverable: integrated synthesis that turns the current repo state into one new structured forward plan with confidence levels and explicit deferrals | verification: synthesized all lanes into one sequenced plan | blocker: none | done-when: a new active structured plan is explicit and ready to adopt

## Work Board
- [x] status: completed but superseded in sidecar scope | owner: completed implementation agent | file scope: `src/OpenCodeAvalonia.Runtime`, runtime tests, runtime docs/metadata | deliverable: Runtime Product Closure | verification: historical build/runtime tests plus packaged-sidecar smoke; any RID-matrix asset-reachability wording is superseded by the current first-RC current-RID custom-sidecar policy | blocker: none | done-when: packaged runtime path and runtime-owned persistence closure are credible for the historical work piece
- [x] status: completed but superseded in virtualization scope | owner: completed implementation agent | file scope: `src/OpenCodeAvalonia.Controls`, control tests, relevant docs | deliverable: Control Transcript Performance Baseline | verification: `dotnet build OpenCodeAvalonia.sln`; `dotnet test OpenCodeAvalonia.sln --no-build`; long-session streaming, compaction-heavy, and edge-triggered pending-event tests; true transcript virtualization is future work after Zellij-parity host usage evidence | blocker: none | done-when: transcript updates and rendering are bounded enough for long sessions without claiming current true virtualization
- [x] status: completed | owner: completed implementation agent | file scope: core/control contracts, control runtime rendering, tests/docs | deliverable: Explicit Markdown And Rendering Polish | verification: `dotnet build OpenCodeAvalonia.sln`; `dotnet test OpenCodeAvalonia.sln --no-build`; markdown rendering, toggle fallback, code-block copy/highlighting, diagnostics/message-action, and markdown/render-cache-focused tests | blocker: none | done-when: markdown and render polish are real product features rather than placeholders
- [x] status: completed | owner: completed implementation agent | file scope: core/runtime/control code, focused tests, docs/plans | deliverable: Pre-Host Integration Hardening | verification: `dotnet build OpenCodeAvalonia.sln`; `dotnet test OpenCodeAvalonia.sln` | blocker: none | done-when: `plans/2026-04-23-pre-host-integration-hardening-plan.md` is completed or blockers are explicit
- [x] status: completed | owner: task worktree implementation agent | file scope: `samples/OpenCodeAvalonia.SampleHost`, sample tests, sample docs | deliverable: Reference Integration Slice closure pass | verification: sample host route-mapping tests plus `dotnet build OpenCodeAvalonia.sln` and `dotnet test OpenCodeAvalonia.sln` | blocker: none | done-when: sample/reference code demonstrates the settled product path without stale host-bridge/default-routing ambiguity or becoming product authority
- [ ] status: pending | owner: task worktree implementation agent | file scope: solution-wide docs/tests/validation scripts if needed | deliverable: Final Validation And Release Readiness | verification: full matrix across runtime, control, packaging, and sample lanes | blocker: earlier work pieces must land first | done-when: repo has an honest release/readiness story

## Done When
- the repo has one active forward plan that matches the actual post-workpiece-3 codebase
- advanced mode remains deferred without silently re-entering the active execution path
- the runtime has a real downstream-usable packaged path
- transcript updates and rendering scale credibly for long sessions
- markdown is a real structured product feature rather than an implied future polish item
- the sample/reference slice demonstrates the settled product/runtime path without becoming product authority
- the repo has honest release-readiness validation across runtime, control, packaging, and sample lanes
