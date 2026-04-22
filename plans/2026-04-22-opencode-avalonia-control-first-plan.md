# 2026-04-22 OpenCodeAvalonia Control-First Plan

## Status
In Progress

## Why This Plan Exists
This repo needs a durable starting plan for building a custom OpenCode fork whose primary output is an embeddable Avalonia control for downstream ADE builders.

The orchestration engine should exist only as lightweight sample code that demonstrates one baseline integration pattern around the control.

This repo is not trying to build another supported ADE shell. The supported artifact is the reusable component; host apps own the subjective workflow and shell layer around it.

The fork strategy should also preserve upstream mergeability by leaving most OpenCode code intact and preferring small generic seams over broad refactors.

## Planning Inputs
- primary reference authority: tracked Markdown from `DayTrading`
- secondary structure references: tracked Markdown from `Burn Window` and `PnL-Drive`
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
1. The reusable Avalonia control is the product.
2. The sample orchestration engine is intentionally secondary and replaceable.
3. This repo does not ship a supported ADE shell.
4. The host app owns shell UI, workflow shape, workspace identity, persistence policy, approvals policy, and cross-session management.
5. The host app also owns integrated editors, browsers, file viewers, and other surrounding tool surfaces.
6. The control owns transcript rendering, prompt interaction, visible state, approval presentation, and operator affordances for one active session.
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
│  └─ OpenCodeAvalonia.Controls/
├─ samples/
│  ├─ OpenCodeAvalonia.SampleOrchestration/
│  └─ OpenCodeAvalonia.SampleHost/
└─ tests/
   ├─ OpenCodeAvalonia.Core.Tests/
   ├─ OpenCodeAvalonia.Controls.Tests/
   └─ OpenCodeAvalonia.SampleOrchestration.Tests/
```

## Control Contract Direction

### Inputs
- active session adapter
- optional host bridge for approvals and tool mediation
- simple display options such as input enabled, placeholder text, compact mode, header content, footer content, diagnostics toggle, and feature toggles for optional built-ins

### Commands
- submit prompt
- set or append draft text
- cancel current run
- retry last turn
- focus composer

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

### Upstream Hooking Direction
- prefer existing upstream session or event hooks if they already exist
- if new hooks are needed, keep them generic and UI-platform-neutral
- avoid wide renames, code moves, or architectural rewrites in OpenCode core or CLI paths unless forced by a proven blocker
- start from upstream server plus SDK plus SSE rather than from upstream TUI or desktop shell code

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

## Sample Orchestration Direction
- keep one conversation in memory for the first slice
- support one active run at a time
- stream assistant output into the control
- pause for tool or approval requests
- let the host approve, deny, or execute through callbacks
- resume cleanly after the host decision
- keep the sample closer to reference glue than framework product code
- delegate URL and file-open actions to the operating system or host callbacks rather than embedding viewers or editors

The engine should be small enough that downstream ADE builders can replace it without changing the reusable control contract.

## Milestones
1. `M0` Repo bootstrap and docs setup
   - done in this pass
2. `M1` Upstream hook investigation
   - inspect upstream OpenCode mainline, beta ADE client path, and any known related branch for reusable hooks or adapter seams
   - document what already exists, what is missing, and what the smallest merge-friendly change would be
   - completed on `2026-04-22`; see `docs/architecture/upstream-opencode-investigation.md`
3. `M2` Core contracts
   - land message, session, state, event, approval, tool-request, capability, and host-bridge types in `OpenCodeAvalonia.Core`
4. `M3` Control baseline
   - land `OpenCodeControl` with transcript, composer, status, cancellation, and host event wiring
5. `M4` Rich control surfaces
   - add optional model or variant controls, markdown rendering, reasoning display, compaction markers, diagnostics, and message actions behind toggles and hooks
6. `M5` Performance hardening
   - add transcript virtualization, bounded markdown caches, compaction-aware rendering, and memory-safe long-session behavior
7. `M6` Sample orchestration baseline
   - land the smallest readable run loop under `samples/OpenCodeAvalonia.SampleOrchestration`
8. `M7` Sample host
   - embed the control in a minimal reference host without turning that host into a product ADE
   - use OS-level browser and file-editor launching for open requests
9. `M8` Tests and packaging hardening
    - add focused tests and package only the product assemblies

## Verification Strategy
- contracts: unit tests around message, state, and event invariants
- control: behavior tests for transcript updates, state transitions, cancellation, optional feature toggles, and host override paths
- performance: transcript virtualization checks, long-session smoke tests, bounded-cache checks, and compaction-aware rendering tests
- sample orchestration: smoke tests for run loop, approval pause, tool mediation, and resume
- host sample: manual or automated smoke validation that the control embeds cleanly without shell assumptions

## Open Questions
- which existing OpenCode runtime seam, if any, can back the first session adapter in this fork with minimal diff
- whether the beta ADE client or a related branch already contains reusable session or event hooks
- whether attachments should stay out of the first rich control slice or enter as a later capability
- whether the first control ships as a `UserControl` only or needs a stronger templating surface immediately
- whether the first adapter should hand-wrap the upstream API or generate a .NET client from the existing OpenAPI surface

## Multi-Agent Research Checklist
- [x] status: done | owner: Agent 1 | file scope: upstream server, SDK, event surfaces | deliverable: upstream hook audit | verification: direct local grep and file reads against `upstream/opencode` | blocker: none | done-when: reusable hooks and merge risks identified
- [x] status: done | owner: Agent 2 | file scope: upstream branches and alternate surfaces | deliverable: branch and surface audit | verification: GitHub compare API plus local file verification | blocker: none | done-when: relevant branch targets and likely seam branches identified
- [x] status: done | owner: Agent 3 | file scope: generic session and event seams | deliverable: embeddable seam recommendations | verification: compared against current upstream route and SDK surfaces | blocker: none | done-when: minimal additive seam set proposed
- [x] status: done | owner: Agent 4 | file scope: rich control behavior and performance | deliverable: rich control and performance research | verification: cross-checked against upstream markdown, reasoning, compaction, and theme files | blocker: none | done-when: optional capability and performance requirements captured
- [x] status: done | owner: Agent 5 | file scope: sample boundary | deliverable: sample boundary research | verification: reconciled with current product-boundary docs and upstream shell-owned open behavior | blocker: none | done-when: sample constraints captured without turning sample into product authority
- [x] status: done | owner: Agent 6 | file scope: fork posture and merge strategy | deliverable: merge-friendly fork strategy | verification: reconciled with upstream monorepo topology and current repo philosophy | blocker: none | done-when: upstream-friendly execution order captured

## Work Board
- [x] bootstrap repo docs and agent setup
- [x] write the first dated product plan
- [x] inspect upstream hooks and branch surfaces first
- [ ] create the solution and planned projects
- [ ] land the minimum core contracts
- [ ] land the first `OpenCodeControl` slice
- [ ] land optional rich control surfaces behind toggles and host overrides
- [ ] harden transcript performance and virtualization
- [ ] land the sample orchestration baseline
- [ ] land the sample host and initial tests

## Done When
- a host app can embed one Avalonia control and pass a narrow session adapter
- a host app can build its own ADE workflow around the control without adopting the sample host or sample engine as doctrine
- a host app can subscribe to component signals and drive component inputs programmatically
- the control can show transcript, streaming status, approvals, errors, and cancellation
- the control can also support model or variant controls, markdown, reasoning, compaction markers, diagnostics, and message actions without forcing hosts to use the built-in versions
- the control does not require embedded editors, browsers, or viewers to be useful
- the chosen integration path preserves a clean upstream update story by minimizing invasive OpenCode changes
- the sample orchestration engine demonstrates one readable integration pattern without becoming the product boundary
- repo docs remain the durable source of truth for agents and future implementation passes
