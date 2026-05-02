# Adapter Strategy Decision Surface

Last updated: 2026-04-22

## Supersession Note
This is a historical adapter-strategy record from the first implementation wave. Current runtime, sidecar, route-first, and sample-boundary authority lives in `docs/architecture/current-state.md`, `docs/architecture/product-boundary.md`, `docs/reference/control-contract.md`, `docs/decisions/2026-04-27-custom-sidecar-only-runtime-policy.md`, `docs/decisions/2026-04-28-first-rc-current-rid-sidecar-scope.md`, `docs/decisions/2026-05-02-sample-orchestration-rejected.md`, and the plan routing in `plans/README.md`.

Supersession note, 2026-05-02: `SampleOrchestration` is rejected. Historical glossary and strategy text below is not permission to create a sample orchestration project, layer, namespace, package, or shared engine.

This note zooms in on the immediate next step from `docs/architecture/current-state.md`: turn the completed upstream investigation into a concrete first adapter strategy.

The goal is to decide how the first OpenCode-backed session adapter should talk to upstream runtime surfaces without accidentally turning host wiring, sample orchestration, or shell assumptions into the product boundary.

## Plain-Language Glossary
- `control`: the Avalonia UI component this repo wants to ship. It renders transcript, input, status, and related UI.
- `adapter`: the .NET layer between the control and whatever is actually running OpenCode. The control talks to the adapter. The adapter translates runtime-specific details into the small stable contract the control needs.
- `upstream OpenCode`: the existing OpenCode project under `upstream/opencode` that this repo is researching and forking from.
- `upstream server`: the HTTP plus SSE API surface exposed by upstream OpenCode. This is not the LLM itself. It is the OpenCode runtime surface that can in turn talk to providers or agents.
- `host app`: the application embedding the Avalonia control.
- `sample orchestration`: historical rejected idea for example glue code; current policy rejects a `SampleOrchestration` layer and routes reusable integration under `src/`.

Concrete mental model:

`Host app -> OpenCodeControl -> adapter -> OpenCode runtime/server -> model provider`

The immediate strategy question is: what should that adapter talk to first, where should that code live, and how much of that seam should stay hidden behind the control API?

## What Is Already Decided
- The primary host experience should stay control-first and black-box oriented rather than requiring normal hosts to wire a visible session object directly.
- The preferred integration starting point is upstream server plus SDK plus SSE, not the upstream app shell or desktop shell.
- Small early upstream changes are acceptable if they create a cleaner generic seam for .NET integration, packaging, or restore.
- Any upstream seam added later must stay generic and UI-platform-neutral.
- Current conversation direction is that the small early seam set may need to cover programmatic startup, snapshot import or export, richer session events, tool or approval mediation, and model or metadata access.
- Host apps own shell workflow, persistence policy, approvals policy, and surrounding tool surfaces.
- External URL and file opening should remain host-owned or OS-delegated.

## What The First Adapter Must Do
- initialize against one active session
- submit prompts
- stream normalized session and message updates
- surface busy, ready, running, cancelling, and faulted state
- support cancellation
- expose capability metadata needed by the first control slice

These are the minimum outcomes needed to unlock `OpenCodeAvalonia.Core` contracts and the first `OpenCodeControl` slice.

## Primary Decision Groups

### 1. Runtime Topology
We need to choose what concrete runtime shape the first adapter talks to.

Options:
- host-provided OpenCode server endpoint
- sample-managed local OpenCode server process
- in-process or direct runtime integration later if needed

Decision impact:
- determines whether product code assumes process management or only transport contracts
- affects auth, environment, startup latency, and failure handling

Reviewed outcome:
- the first supported path should be able to start OpenCode locally
- runtime startup belongs in reusable product code under a runtime package, not in sample-only code and not in the control assembly itself
- the control remains black-box at the public API level even when startup is built in

### 2. Transport Shape
We need to decide how .NET talks to the upstream server surface.

Options:
- hand-written HTTP plus SSE client around the needed endpoints and event stream
- generated .NET client from upstream OpenAPI plus small handwritten SSE support
- a hybrid where request models are generated but session streaming is wrapped manually

Decision impact:
- affects implementation speed, update cost, type fidelity, and how painful upstream changes will be

Current lean:
- a hybrid is likely the safest default because SSE event handling is usually the custom part while request or response models can still benefit from generated types

### 3. Session Ownership Model
We need to decide whether the adapter creates sessions, attaches to existing sessions, or both.

Options:
- new-session only for the first slice
- attach-to-existing only when host provides identifiers
- both create and attach in v1 contracts

Decision impact:
- shapes initialization APIs
- affects whether the first host can resume prior conversations or only start fresh ones

Reviewed outcome:
- the primary live path is create-new-session in black-box mode
- restore is via product snapshot import or export rather than live attach to a still-running upstream session
- a retained advanced escape hatch can exist later, but it should not force live-attach complexity into the primary path

Current conversation update:
- user wants resume behavior, but not by depending on a still-running live upstream session
- the likely shape is snapshot-style export or import of session context, then rehydrate later through product-supported seams
- user prefers that snapshot behavior to be surfaced through the control API
- host-owned persistence still needs to remain responsible for file location, retention, and save timing

New pressure introduced by conversation:
- user wants restore fidelity to preserve as much session state as possible, not only visible transcript state
- user also called out virtualization and likely disk-backed storage for long sessions
- user chose a shared persistence boundary: host provides storage root or policy inputs, while product code can own snapshot or cache format details
- user chose `stable resume point` as the first restore guarantee when exact in-flight runtime state cannot be reproduced

### 4. Workspace And Identity Inputs
We need to decide what the host must provide up front.

Possible inputs:
- server base URI
- auth token or auth callback
- workspace identifier or root path
- session identifier for resume
- environment or profile selection

Decision impact:
- determines whether the adapter is host-friendly or too opinionated
- determines what can remain stable in `IOpenCodeSession`

Current lean:
- the host should provide identity and policy inputs explicitly
- the control should not own workspace discovery or persistence conventions

Current conversation update:
- user prefers a low-friction startup path centered on workspace path plus optional runtime options
- that suggests a black-box default path with sane defaults, while still leaving room for advanced overrides

### 5. Capability Baseline For The First Adapter
We need to choose which upstream capabilities are required in the first adapter versus deferred.

Candidate first-slice capabilities:
- prompt submit
- streaming assistant messages
- session status changes
- cancellation
- model metadata read-only or selectable
- approval and tool pause state when exposed upstream

Likely deferred unless easy:
- archived transcript recall after compaction
- attachment workflows
- broader workspace restore flows

Decision impact:
- controls scope for `OpenCodeAvalonia.Core`
- determines whether the first control slice is small and finishable

Reviewed outcome:
- the contract should expose a normalized capability envelope rather than promising raw CLI parity
- the first visible control pass should be phased: baseline transcript, composer, approval, and tool surfaces first, then thin rich surfaces, then markdown and performance polish
- future side-panel support should come from normalized metadata, not from exposing raw runtime internals

### 6. Host Bridge Boundary
We need to decide what crosses from runtime into host-controlled decisions versus what remains internal to the adapter.

Likely host-mediated:
- approval decisions
- tool execution decisions only if a future runtime exposes a generic hook; this is deferred for the supported v1 black-box path
- external URL or file open requests

Likely adapter-internal:
- transport retries
- endpoint polling or event subscriptions
- normalization of upstream event names into control-facing state

Decision impact:
- shapes `IOpenCodeHostBridge`
- prevents product code from silently becoming a shell framework

### 7. Packaging Boundary
We need to decide where the first concrete OpenCode-backed adapter lives.

Options:
- product assembly under `src/` as a reusable transport adapter package
- sample-only implementation under `samples/`
- start in `samples/`, promote to `src/` only if the abstraction proves stable

Decision impact:
- changes what this repo claims as supported reusable surface
- affects how much host-specific policy can leak into the first implementation

Reviewed outcome:
- `OpenCodeAvalonia.Runtime` is a first-wave supported product assembly
- self-contained downstream UX should come from repo-owned runtime packaging first
- runtime assets should remain outside the control package boundary even if they are bundled by this repo initially
- the design should preserve a future pivot to an upstream dependency if one becomes available

## Reviewed Decision Outcome
- The primary supported embedding path is one black-box control with built-in runtime startup.
- A retained advanced escape hatch remains possible, but must be mutually exclusive with the black-box startup path in one active control instance.
- Snapshot semantics belong to the runtime or session seam, with control-level snapshot methods only as convenience passthroughs.
- Persistence is a shared boundary: host owns enablement, storage root, autosave, and retention; product code owns snapshot or cache format and restore mechanics inside the approved root.
- Restore guarantees a stable resume point rather than exact continuation of arbitrary in-flight runtime internals.
- Existing upstream server plus SSE surfaces are still the first transport path, but early generic hooks are allowed for proven gaps.
- The most likely early gaps are generic snapshot import or export and a reusable startup helper; host-facing tool mediation is now explicitly deferred for v1 while built-in tool activity visibility remains supported, and session-scoped event cursor replay is not retained as a roadmap item from this historical decision surface.

Current conversation update:
- user prefers local runtime startup in reusable product code rather than sample-only glue
- the strongest fit is likely a small product-side runtime adapter or launcher package that stays generic and shell-agnostic
- the primary public experience should still feel like one black-box control, even if lower-level runtime seams exist internally or as advanced surfaces

New pressure introduced by conversation:
- user is thinking in downstream NuGet-consumption terms rather than repo-local developer setup only
- if upstream OpenCode does not provide a reusable distributable dependency path, this repo may need an interim packaging strategy for shipping the runtime dependency alongside its own product packages
- user prefers that interim shipping story to be self-contained, but wants to preserve a clean path to switching to an upstream OpenCode package dependency later if one becomes available
- user prefers runtime assets to be bundled in that interim self-contained package rather than split into a separate companion package
- user also wants the public contract to keep an advanced host escape hatch instead of becoming black-box only

## Recommended Order Of Decisions
1. runtime topology
2. transport shape
3. session ownership model
4. required host inputs
5. first capability baseline
6. packaging boundary

## Decision Criteria
- keeps the control boundary small and reusable
- keeps fork diff disciplined and justifiable against upstream OpenCode
- does not force a supported ADE shell shape
- keeps host-owned policy in the host boundary
- is implementable quickly enough to unlock M2 and M3
- leaves room for richer capabilities without breaking the first public contract

## Remaining Open Questions
- whether the advanced escape hatch should be publicly exposed in v1 or only designed internally while the black-box path ships first
- whether the first .NET transport should be mostly handwritten or hybrid-generated around the upstream HTTP surface
- what the first supported RID matrix should be for runtime packaging proof
- what snapshot schema and migration rules should be locked in v1
- whether attachments and archived-history recall remain deferred beyond the first stable-resume contract
