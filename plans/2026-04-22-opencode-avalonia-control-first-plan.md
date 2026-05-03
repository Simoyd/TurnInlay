# 2026-04-22 OpenCodeAvalonia Control-First Plan

## Status
In Progress

This is a historical broader product plan, not current workflow or external-repo authority. The execution authority for the first five implementation steps now lives in `plans/2026-04-22-first-five-implementation-lock-plan.md`.
The active execution authority for remaining work has since been superseded by later current routing in `plans/README.md`, and `docs/decisions/2026-05-01-philosophy-and-agent-workflow-hardening.md` clarifies that DayTrading, BurnWindow, and PnL-Drive are historical source inspirations rather than live external authorities.
Wave 3 cleanup on 2026-05-01 further supersedes this plan's old canonical-layout references: `samples/OpenCodeAvalonia.SampleOrchestration` and `tests/OpenCodeAvalonia.SampleOrchestration.Tests` are not present or current path-map entries, and old layout blocks must not be used to create them unless a later durable decision explicitly reverses the 2026-05-02 rejection.

## Why This Plan Exists
This repo needs a durable starting plan for building a custom OpenCode fork whose supported product boundary is a control-first ADE framework foundation anchored by an embeddable Avalonia control for downstream ADE builders.

The sample/reference path should exist as lightweight starter code that demonstrates one baseline integration pattern around the control-first foundation.

This repo is not trying to ship one final canonical ADE product or one required ADE shell shape. The supported foundation is reusable and host-owned; downstream apps still own the subjective workflow and shell layer around it.

The fork strategy should also preserve upstream mergeability by leaving most OpenCode code intact and preferring small generic seams over broad refactors.

## Planning Inputs
- strongest historical operating-discipline input: tracked Markdown from `DayTrading`
- secondary structure inputs: tracked Markdown from `Burn Window` and `PnL-Drive`
- planning shape: six focused product-planning lanes synthesized into one plan

## Step 1 Findings

### Upstream runtime and hook findings
- Canonical upstream for current work is `anomalyco/opencode` on branch `dev`.
- A forked upstream research repo is attached locally at `upstream/opencode` via `Simoyd/opencode`.
- The strongest current reuse seam is upstream server plus SDK plus SSE, not the TUI or desktop shell.
- Relevant upstream transport paths include:
  - `packages/sdk/js/src/v2/gen/sdk.gen.ts`
  - `packages/sdk/js/src/v2/gen/types.gen.ts`
  - `packages/opencode/src/server/routes/instance/session.ts`
  - `packages/opencode/src/server/routes/global.ts`
- The upstream app and desktop packages expose whole-shell surfaces such as `AppInterface`, not an embeddable session component.
- Shell-level file or link opening is already separated through platform APIs such as `openLink` and `openPath`.

### Rich control findings
- Upstream already contains model or variant selection, markdown rendering, reasoning, compaction, theme tokens, and shell-side open behavior.
- Relevant upstream UI paths include:
  - `packages/app/src/components/dialog-select-model.tsx`
  - `packages/app/src/context/models.tsx`
  - `packages/app/src/context/local.tsx`
  - `packages/ui/src/components/markdown.tsx`
  - `packages/ui/src/components/session-turn.tsx`
  - `packages/ui/src/components/message-part.tsx`
  - `packages/ui/src/theme/resolve.ts`
- Upstream already models `reasoning`, `compaction`, `session.compacted`, and model variants as real concepts.
- File virtualization exists upstream, but transcript virtualization does not appear to be a reusable upstream abstraction yet.

### Branch findings
- `feature/session-handoff` looks relevant and touches session, server, and SDK surfaces.
- `feature/workspace-domain` also looks relevant but is much broader and higher-risk for the first integration pass.
- `fix/beta-stack-aware-sync` does not currently look like a meaningful control-hook seam.

### High-confidence implementation direction from research
- Build the first adapter on top of upstream server plus SDK plus SSE hooks.
- Avoid forking upstream app or desktop shells.
- Add new upstream seams only if a real blocker is proven.
- Keep any new upstream seam generic and UI-platform-neutral.

## Six Planning Lanes

| Lane | Focus | Key direction |
| --- | --- | --- |
| 1 | Embeddable control surface | ship one reusable Avalonia control with transcript, composer, streaming status, cancel, and basic theming hooks |
| 2 | Session and lifecycle | keep one active session per control, make startup explicit, and separate host-owned state from control-owned presentation state |
| 3 | Contracts and boundaries | hide raw OpenCode internals behind normalized session, message, event, approval, and tool-request abstractions |
| 4 | Sample orchestration engine | use a tiny explicit run loop with host-mediated approvals and tool handling |
| 5 | UX and operator experience | make approvals, progress, accessibility, diagnostics, and host theming first-class in the control itself |
| 6 | Delivery and packaging | keep product assemblies in `src/`, sample assemblies in `samples/`, and package only the reusable layers |

## Locked Product Direction
1. The supported product boundary is a control-first ADE framework foundation anchored by the reusable Avalonia control.
2. The sample/reference starter path is intentionally secondary, replaceable, and non-authoritative.
3. This repo does not ship one final canonical ADE product or one required ADE shell shape.
4. The host app owns shell UI, workflow shape, workspace identity, persistence policy, approvals policy, and cross-session management.
5. The host app also owns integrated editors, browsers, file viewers, and other surrounding tool surfaces.
6. The framework owns the reusable runtime/contracts plus the control surface; the control owns transcript rendering, prompt interaction, visible state, approval presentation, and operator affordances for one active session.
7. CLI clients, individual agents, and orchestration internals should be treated as black-box backends behind narrow adapters.
8. Public contracts should stay small, host-friendly, and easy to subscribe to through events, callbacks, or equivalent signals.
9. Upstream OpenCode changes should be narrow, additive, and merge-friendly whenever possible.
10. Any new seams near the CLI or runtime should be generic enough for future non-Avalonia controls.
11. Before inventing new seams, inspect OpenCode's beta ADE client path and any relevant branch for hooks that can be reused.
12. The control should be rich enough to include model or variant controls, markdown, reasoning, compaction markers, diagnostics, and message actions when the session exposes those capabilities.
13. Those built-ins must be optional, styleable, host-overridable, and safe for long transcripts through virtualization and bounded memory behavior.

## Recommended Repo Structure

```text
.
├─ AGENTS.md
├─ README.md
├─ docs/
├─ plans/
├─ src/
│  ├─ OpenCodeAvalonia.Core/
│  ├─ OpenCodeAvalonia.Controls/
│  └─ OpenCodeAvalonia.Runtime/
├─ samples/
│  ├─ OpenCodeAvalonia.SampleOrchestration/
│  └─ OpenCodeAvalonia.SampleHost/
└─ tests/
   ├─ OpenCodeAvalonia.Core.Tests/
   ├─ OpenCodeAvalonia.Controls.Tests/
   ├─ OpenCodeAvalonia.Runtime.Tests/
   └─ OpenCodeAvalonia.SampleOrchestration.Tests/
```

## Control Contract Direction

### Inputs
- built-in runtime configuration for the primary black-box control path, centered on workspace path plus optional runtime overrides
- storage-root and persistence options for shared-boundary snapshot and cache persistence
- optional advanced session adapter path for the retained power-user escape hatch, mutually exclusive with the built-in startup path
- optional host bridge for approvals, questions, and external opens; host tool override/control mediation is deferred for v1
- simple display options such as input enabled, placeholder text, compact mode, header content, footer content, diagnostics toggle, and feature toggles for optional built-ins

### Commands
- start runtime-backed control path in black-box mode only
- submit prompt
- set or append draft text
- cancel current run
- retry last turn
- focus composer
- export or import session snapshot as control-level convenience over runtime-owned snapshot semantics

### Outputs
- normalized transcript
- session state
- busy and cancelability state
- current status text
- pending approval state
- current tool activity
- last error surface
- host-subscribable signals for message interaction, external open requests, approvals, and errors
- current model or variant metadata when the session exposes it
- reasoning and compaction markers when the session exposes them
- session snapshot import or export for offline restore flows
- broad enough normalized state and events to support a future side panel without reopening the core contract

### Upstream Hooking Direction
- prefer existing upstream session or event hooks first where they are already sufficient
- if new hooks are needed, keep them generic and UI-platform-neutral
- avoid wide renames, code moves, or architectural rewrites in OpenCode core or CLI paths unless forced by a proven blocker
- start from upstream server plus SDK plus SSE rather than from upstream TUI or desktop shell code
- if local runtime startup is shipped in product code, keep that launcher shell-agnostic and separate from the control assembly
- only add early upstream seams where a concrete supported-product gap is already evidenced
- current most likely early seam areas are generic snapshot import or export and an officially reusable startup helper; host-facing tool mediation is deferred for v1, and session-scoped event cursor replay is not retained as a roadmap item from this historical plan

### First State Model
- `Uninitialized`
- `Initializing`
- `Ready`
- `Running`
- `WaitingForTool`
- `WaitingForApproval`
- `Cancelling`
- `Faulted`
- `Disposed`

### Required Optional Capability Set
- model and variant display or selection
- markdown rendering
- reasoning or thinking display
- compaction markers and summarized-history display
- diagnostics and standard message actions
- host toggle and override hooks for each of the above
- approval and tool-mediation data exposure sufficient for later external or secondary UI surfaces
- session snapshot import or export seams if offline restore is part of the chosen first contract
- long-session virtualization and likely disk-backed session persistence if maximal-fidelity restore becomes part of the supported black-box path
- stable-resume restore semantics for the first pass rather than exact in-flight runtime continuation

### Integration Modes
- black-box mode is the primary supported embedding path: the control owns runtime or session lifecycle from runtime configuration
- advanced mode is the retained escape hatch: the host supplies a conforming session or runtime seam and the control does not invoke built-in startup
- the two modes are mutually exclusive in one active control instance
- advanced mode must still respect the same approval, tool-mediation, capability, and external-open contracts as black-box mode
- snapshot semantics live at the runtime or session seam; control-level snapshot methods are convenience passthroughs rather than the semantic owner of the format

## Sample Orchestration Direction
- keep one conversation in memory for the first slice
- support one active run at a time
- stream assistant output into the control
- pause for tool or approval requests
- let the host approve, deny, or execute through callbacks
- resume cleanly after the host decision
- keep the sample closer to starter/reference glue than the authoritative framework architecture
- delegate URL and file-open actions to the operating system or host callbacks rather than embedding viewers or editors

The engine should be small enough that downstream ADE builders can replace it without changing the reusable control contract.

## Milestones
1. `M0` Repo bootstrap and docs setup
   - done in this pass
2. `M1` Upstream hook investigation
   - inspect upstream OpenCode mainline, beta ADE client path, and any known related branch for reusable hooks or adapter seams
   - document what already exists, what is missing, and what the smallest merge-friendly change would be
   - completed on `2026-04-22`; see `docs/architecture/upstream-opencode-investigation.md`
3. `M2` Runtime seam and bootstrap proof
   - create `OpenCodeAvalonia.Runtime`
   - prove local runtime startup or connect, session create, streamed events, and cancel against the current upstream server plus SSE surface
   - identify any concrete early seam gaps before changing upstream code
4. `M3` Core contracts
   - land message, session, state, event, approval, tool-request, capability, snapshot, and host-bridge types in `OpenCodeAvalonia.Core`
   - lock the black-box mode and advanced mode boundary in the contracts
5. `M4` Control baseline
   - land `OpenCodeControl` with transcript, composer, status, cancellation, approvals, tool activity, error surface, and host event wiring
6. `M5` Thin rich control surfaces
   - add model picker, reasoning display, compaction markers, minimal diagnostics, and minimal message actions behind toggles and hooks
   - keep markdown polish and archived-history recall deferred unless they are unexpectedly cheap
7. `M6` Snapshot and persistence boundary
   - implement stable-resume snapshot export or import, interrupted-state downgrade, and shared-boundary storage behavior
8. `M7` Packaging proof and performance hardening
   - keep runtime launch code and any interim bundled runtime assets in `OpenCodeAvalonia.Runtime`, not in the control package
   - prove the first supported runtime packaging path on an explicit RID matrix
   - add transcript virtualization, bounded markdown caches, compaction-aware rendering, and long-session smoke coverage
9. `M8` Sample orchestration and host
   - land the smallest readable run loop under `samples/OpenCodeAvalonia.SampleOrchestration`
   - embed the control in a minimal reference host without turning that host into a product ADE
   - use OS-level browser and file-editor launching for open requests
10. `M9` Tests and packaging hardening
    - add focused tests and package only the supported product assemblies

## Verification Strategy
- runtime: smoke test local startup or connect, session create, stream one prompt, and cancel one run
- contracts: unit tests around message, state, and event invariants
- restore: snapshot round-trip tests for quiescent sessions, interrupted-session downgrade, and storage-root or missing-cache behavior
- control: behavior tests for transcript updates, state transitions, cancellation, approvals, tool activity, optional feature toggles, and host override paths
- performance: transcript virtualization checks, long-session smoke tests, bounded-cache checks, and compaction-aware rendering tests
- packaging: pack or install smoke tests for the first supported runtime packaging path and RID matrix
- sample orchestration: smoke tests for run loop, approval/question pause, tool activity visibility, external-open delegation, and resume
- host sample: manual or automated smoke validation that the control embeds cleanly without shell assumptions

## Open Questions
- whether attachments should stay out of the first rich control slice or enter as a later capability
- whether the first control ships as a `UserControl` only or needs a stronger templating surface immediately
- whether the advanced escape hatch is public in v1 or only designed internally while the black-box path ships first
- whether the first .NET transport should be mostly handwritten or hybrid-generated around the upstream HTTP surface
- what the first supported RID matrix should be for runtime packaging proof
- what snapshot schema and migration rules should be locked in v1
- whether archived-history recall after compaction belongs in the first snapshot contract or a later capability

## Adapter Strategy Deep Dive
- Active supporting docs:
  - `docs/architecture/adapter-strategy-decision-surface.md`
  - `docs/architecture/adapter-strategy-log.md`
- Reviewed decision locks after the six-agent xhigh review:
  - the primary supported path is one black-box control with built-in runtime startup
  - `OpenCodeAvalonia.Runtime` is a first-wave supported product assembly and owns startup, transport, and interim runtime packaging
  - the control package should stay free of bundled runtime assets even if the downstream UX is self-contained
  - the advanced escape hatch remains, but black-box mode and advanced mode are mutually exclusive in one active control instance
  - snapshot semantics live at the runtime or session seam, while the control may expose convenience passthrough methods
  - restore guarantees a stable resume point, not exact continuation of arbitrary in-flight runtime internals
  - the shared persistence boundary is: host chooses enablement, storage root, autosave, and retention; product code owns snapshot or cache format and restore mechanics inside the approved root
  - the first visible control pass is phased: baseline transcript, composer, approval, and tool UI first, then thin rich surfaces, then markdown and performance polish
  - existing upstream server plus SSE surfaces should be consumed first; early hooks are justified only for concrete supported-product gaps
- the most likely early upstream gaps are generic snapshot import or export and an officially reusable startup helper; host-facing tool mediation is deferred for v1, and session-scoped event cursor replay is not retained as a roadmap item from this historical plan

## Adapter Strategy Review Checklist
- [x] status: done | owner: Agent 1 | file scope: `docs/architecture/adapter-strategy-decision-surface.md`, `docs/reference/control-contract.md`, `docs/architecture/product-boundary.md` | deliverable: review the black-box control contract, advanced escape hatch, and host boundary for consistency and missing decisions | verification: reconciled findings against current docs and plan | blocker: none | done-when: contract tensions and recommended refinements are explicit
- [x] status: done | owner: Agent 2 | file scope: `upstream/opencode`, `docs/architecture/upstream-opencode-investigation.md` | deliverable: review whether current upstream surfaces already cover startup, events, tools, approvals, model metadata, and snapshot-like seams | verification: direct file-path evidence from local upstream repo | blocker: none | done-when: existing seams vs required new seams are explicit
- [x] status: done | owner: Agent 3 | file scope: `docs/architecture/adapter-strategy-decision-surface.md`, `docs/reference/control-contract.md`, relevant upstream evidence | deliverable: review snapshot, restore, virtualization, and shared disk-boundary decisions for feasibility and missing contracts | verification: reconciled restore guarantees with current performance and persistence constraints | blocker: none | done-when: restore contract and storage boundary recommendations are explicit
- [x] status: done | owner: Agent 4 | file scope: `docs/architecture/product-boundary.md`, `docs/reference/control-contract.md`, `plans/2026-04-22-opencode-avalonia-control-first-plan.md` | deliverable: review first-pass UI scope and capability exposure against the control-first product boundary | verification: reconciled must-have UI set with milestones and exclusions | blocker: none | done-when: feasible first-pass UI scope and sequencing recommendations are explicit
- [x] status: done | owner: Agent 5 | file scope: `docs/architecture/adapter-strategy-decision-surface.md`, `plans/2026-04-22-opencode-avalonia-control-first-plan.md`, relevant upstream packaging clues | deliverable: review self-contained packaging, bundled runtime assets, and pivot path to future upstream dependency packaging | verification: evidence-backed packaging options and risks | blocker: none | done-when: interim packaging posture and migration path are explicit
- [x] status: done | owner: Agent 6 | file scope: all current adapter-strategy docs and plan | deliverable: integration review that pressure-tests the whole decision set and proposes concrete next implementation steps | verification: synthesized consistency check across contract, runtime, restore, UI, and packaging lanes | blocker: none | done-when: prioritized next steps and unresolved decisions are explicit

## Multi-Agent Research Checklist
- [x] status: done | owner: Agent 1 | file scope: upstream server, SDK, event surfaces | deliverable: upstream hook audit | verification: direct local grep and file reads against `upstream/opencode` | blocker: none | done-when: reusable hooks and merge risks identified
- [x] status: done | owner: Agent 2 | file scope: upstream branches and alternate surfaces | deliverable: branch and surface audit | verification: GitHub compare API plus local file verification | blocker: none | done-when: relevant branch targets and likely seam branches identified
- [x] status: done | owner: Agent 3 | file scope: generic session and event seams | deliverable: embeddable seam recommendations | verification: compared against current upstream route and SDK surfaces | blocker: none | done-when: minimal additive seam set proposed
- [x] status: done | owner: Agent 4 | file scope: rich control behavior and performance | deliverable: rich control and performance research | verification: cross-checked against upstream markdown, reasoning, compaction, and theme files | blocker: none | done-when: optional capability and performance requirements captured
- [x] status: done | owner: Agent 5 | file scope: sample boundary | deliverable: sample boundary research | verification: reconciled with current product-boundary docs and upstream shell-owned open behavior | blocker: none | done-when: sample constraints captured without turning sample into product authority
- [x] status: done | owner: Agent 6 | file scope: fork posture and merge strategy | deliverable: merge-friendly fork strategy | verification: reconciled with upstream monorepo topology and current repo philosophy | blocker: none | done-when: upstream-friendly execution order captured

## Work Board
Historical note: this broad roadmap is no longer the active execution authority. Current implementation truth lives in the dated lock plans and `plans/2026-04-22-post-workpiece-3-rebaseline-plan.md`.

- [x] bootstrap repo docs and agent setup
- [x] write the first dated product plan
- [x] inspect upstream hooks and branch surfaces first
- [x] create the solution and first-wave product or test projects
- [x] prove runtime bootstrap or connect smoke path with create, stream, and cancel coverage
- [x] land the minimum core contracts
- [x] land the `OpenCodeControl` baseline slice
- [x] land thin rich control surfaces behind toggles and host overrides
- [x] land stable-resume snapshot and persistence boundary
- [x] prove runtime packaging boundary and performance hardening
- [ ] land the sample orchestration baseline and sample host
- [ ] add focused tests across sample paths and final release-readiness validation

## Done When
- a host app can embed one Avalonia control and use the built-in black-box startup path without adopting an OpenCode app shell
- an advanced host can later use the retained escape hatch without bypassing approval, tool, or external-open contracts
- a host app can build its own ADE workflow around the control without adopting the sample host or sample engine as doctrine
- a host app can subscribe to component signals and drive component inputs programmatically
- the control can show transcript, streaming status, approvals, tool activity, errors, and cancellation
- the control can also support model or variant controls, reasoning, compaction markers, diagnostics, message actions, and later markdown polish without forcing hosts to use the built-in versions
- snapshot export or import can restore to a stable resume point within a host-approved storage root
- the control does not require embedded editors, browsers, or viewers to be useful
- the chosen integration path preserves a clean upstream update story by keeping fork seams disciplined and generic
- runtime launch code and bundled runtime assets stay outside the control package boundary
- the sample orchestration engine demonstrates one readable integration pattern without becoming the product boundary
- repo docs remain the durable source of truth for agents and future implementation passes
