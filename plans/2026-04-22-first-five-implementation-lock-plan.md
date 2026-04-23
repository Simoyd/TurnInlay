# 2026-04-22 First Five Implementation Lock Plan

## Status
Completed

## Execution Result
- `OpenCodeAvalonia.sln` and the first-wave product and test projects are now in place.
- The first implementation pass landed on `.NET 8` plus Avalonia `12.0.1`.
- `OpenCodeAvalonia.Core` now contains the minimum normalized contracts for runtime configuration, state, capabilities, transcript messages, approvals, questions, external opens, and snapshot skeletons.
- `OpenCodeAvalonia.Runtime` now supports built-in local startup, session create, prompt submit, streamed update observation, and cancel against the current OpenCode server surface.
- `OpenCodeControl` now ships the baseline and thin rich surfaces in one embeddable `UserControl`.
- Runtime smoke, contract tests, and control behavior tests all pass in this workspace.
- The repo-local `upstream/opencode` checkout is now the executable backing runtime used by the smoke path and no longer depends on the globally installed `opencode` command.
- No upstream hooks or source edits were required for the first five steps, and the upstream worktree remains source-clean.
- Current Windows validation in this workspace still includes one local dependency-repair step after `bun install`: Bun `1.3.13` leaves the installed `openai@6.34.0` package missing required `.mjs` files, so the runtime smoke test repairs that local package from the official npm tarball before launching the upstream source path.

## Why This Plan Exists
The main product plan now has enough boundary and strategy certainty to start implementation.

This separate plan narrows the next execution unit to the first five implementation steps only so they can be driven with much higher confidence and less contract churn:

1. create the solution and first-wave projects
2. prove the thin runtime smoke path
3. lock the minimum core contracts
4. build the control baseline
5. add thin rich surfaces

This plan is execution authority for those five steps.

The broader product plan in `plans/2026-04-22-opencode-avalonia-control-first-plan.md` remains the authority for later work such as stable-resume implementation, runtime packaging proof, sample orchestration, sample host, and broader hardening.

## Authority Inputs
- `AGENTS.md`
- `docs/architecture/current-state.md`
- `docs/architecture/product-boundary.md`
- `docs/reference/control-contract.md`
- `docs/architecture/upstream-opencode-investigation.md`
- `docs/architecture/adapter-strategy-decision-surface.md`
- `docs/architecture/adapter-strategy-log.md`
- `docs/decisions/2026-04-22-black-box-control-modes-runtime-packaging-and-stable-resume.md`
- `plans/2026-04-22-opencode-avalonia-control-first-plan.md`

## Scope
In scope:
- solution and project scaffolding
- runtime bootstrap or connect smoke path
- minimum normalized contracts in `OpenCodeAvalonia.Core`
- first `OpenCodeControl` baseline
- thin rich surfaces for the first visible pass
- docs and tests directly required by those steps

Explicitly out of scope for this plan:
- full stable-resume snapshot implementation
- runtime packaging proof and RID matrix hardening
- sample orchestration and sample host
- archived-history recall after compaction
- attachments or multimodal workflows
- full markdown polish
- public hardening of the advanced escape hatch unless a later decision explicitly pulls it in

## Confidence
- overall confidence for these five steps with the defaults below: `96%`
- step 1 project scaffolding: `98%`
- step 2 runtime smoke path: `95%`
- step 3 core contract lock: `92%`
- step 4 control baseline: `88%`
- step 5 thin rich surfaces: `84%`

The remaining uncertainty is mostly around:
- whether the first transport should stay fully handwritten or move hybrid earlier than needed

The highest remaining uncertainty is now implementation discovery rather than planning ambiguity.

## Locked Execution Defaults

### 1. Solution And Project Set
Create:
- `OpenCodeAvalonia.sln`
- `src/OpenCodeAvalonia.Core`
- `src/OpenCodeAvalonia.Runtime`
- `src/OpenCodeAvalonia.Controls`
- `tests/OpenCodeAvalonia.Core.Tests`
- `tests/OpenCodeAvalonia.Runtime.Tests`
- `tests/OpenCodeAvalonia.Controls.Tests`

Do not create sample projects in this plan.

### 2. Project Dependency Graph
- `OpenCodeAvalonia.Core` has no dependency on `Runtime` or `Controls`
- `OpenCodeAvalonia.Runtime` depends on `OpenCodeAvalonia.Core`
- `OpenCodeAvalonia.Controls` depends on `OpenCodeAvalonia.Core`
- `OpenCodeAvalonia.Controls` may depend on `OpenCodeAvalonia.Runtime` for the built-in black-box startup path if that is the smallest correct way to preserve the intended UX
- tests depend only on the project they validate plus normal test packages

### 3. Framework And Package Defaults
Unless stronger repo-local authority appears during implementation:
- target the latest stable .NET LTS supported by the latest stable Avalonia line, preferring an Avalonia LTS line if one exists
- use the latest stable Avalonia line that supports that .NET LTS target
- use `xunit` for tests

These defaults are chosen to maximize ecosystem compatibility and reduce framework churn during the first real code pass.

### 4. Integration Modes For These Five Steps
- implement the black-box mode as the primary path
- design the advanced escape hatch into the contracts so it is not blocked later
- defer the advanced escape hatch from the first five execution steps so it stays tracked in the broader plan without widening the immediate implementation scope
- keep the two modes mutually exclusive in one active control instance

Execution default for this plan:
- black-box mode is implemented and tested
- advanced mode is explicitly deferred from execution in this plan and remains tracked in the broader product plan

### 5. Runtime Startup Posture For The Smoke Path
For these five steps, runtime startup proof should use the repo-local upstream checkout under `upstream/opencode` as the development backing runtime source.

Current prerequisite note from upstream evidence:
- upstream `opencode` is Bun-first and currently pins `packageManager` to `bun@1.3.13`
- the first runtime smoke path should therefore assume Bun is a local prerequisite for installing dependencies and building or running the upstream-backed development runtime

That means the smoke-path goal is:
- prove this repo can start or connect to a working OpenCode runtime in the current workspace
- not yet prove final consumer packaging

This keeps step 2 honest and finishable while preserving the later self-contained runtime-packaging goal.

### 6. Transport Default
For these five steps, prefer a mostly handwritten .NET transport around the current upstream HTTP plus SSE surface.

Use a hybrid approach only when it is obviously lower risk for specific DTOs or routes.

Do not block the runtime smoke path on OpenAPI generation setup.

### 7. Upstream Seam Gate
Use existing upstream surfaces first.

Do not change upstream code during these five steps unless the runtime smoke path or minimum contract proof reveals a concrete supported-product gap.

If a gap is proven, keep the first proposed seam narrow, generic, and evidence-backed.

### 8. Snapshot Boundary For These Five Steps
- keep snapshot semantics owned by the runtime or session seam
- allow control-level snapshot methods only as convenience passthroughs in the contract design
- do not implement the full stable-resume snapshot path yet in this plan
- do carry enough contract shape now to avoid obvious churn later

### 9. Control Scope For These Five Steps

#### Step 4 baseline UI
- transcript
- composer
- submit
- cancel or stop
- status
- inline approvals
- tool activity
- error surface with retry

#### Step 5 thin rich surfaces
- model picker and variant display or selection when capability exists
- reasoning display, simple and collapsible
- compaction markers as lightweight transcript markers
- minimal diagnostics surface
- minimal message actions: copy, retry, external open request

Keep full markdown polish deferred.

### 10. Future Side-Panel Data Minimum
Expose normalized data now for later auxiliary UI without building the side panel now.

Minimum data to preserve in the contracts:
- message ids
- timestamps
- roles
- model and variant metadata
- reasoning presence metadata
- compaction boundary metadata
- approval records
- tool records and status
- diagnostics items
- message-action capability flags

## Step Lock Details

### Step 1. Solution And Project Scaffolding
Done when:
- solution exists
- all first-wave product and test projects exist
- project references follow the dependency graph above
- the solution builds at least to the point of empty-project restore and compile

Validation:
- `dotnet build OpenCodeAvalonia.sln`

### Step 2. Runtime Bootstrap Or Connect Smoke Path
Implement the smallest honest runtime proof in `OpenCodeAvalonia.Runtime`.

Must prove:
- local startup or explicit connect
- session create
- prompt submit
- streamed response handling
- cancel

May defer:
- public advanced mode support
- packaging proof
- snapshot implementation

Recommended implementation posture:
- keep transport and startup code internal-first until the seam is proven
- normalize raw upstream responses immediately enough to support step 3
- record any concrete upstream seam gap durably if found

Validation:
- runtime smoke test in `OpenCodeAvalonia.Runtime.Tests`
- strongest honest local runtime-start or connect validation available in this workspace

### Step 3. Core Contract Lock
Land only the minimum contracts justified by the proven runtime seam.

Minimum contract areas:
- `OpenCodeSessionState`
- normalized message model
- normalized tool activity and approval request models
- capability model
- host bridge contract
- snapshot contract skeleton only
- runtime or session interface sufficient for the control baseline

Lock these rules:
- no raw upstream runtime types cross the public control boundary
- host-owned policies remain host-owned in the contract
- advanced mode, if present, must still conform to the same approval, tool, capability, and external-open contracts

Validation:
- contract unit tests around state, message, and event invariants

### Step 4. Control Baseline
Build `OpenCodeControl` against the locked contracts, not against raw upstream details.

Must include:
- black-box startup path
- transcript rendering
- prompt composer
- submit and cancel
- status surface
- inline approval UI
- tool activity UI
- error or retry surface

Must not include:
- embedded editor
- embedded browser or file viewer
- side panel
- provider settings UI

Validation:
- control tests for transcript updates, state changes, cancel, approval rendering, tool activity, and error handling

### Step 5. Thin Rich Surfaces
Add the smallest credible first rich surfaces without pulling in full polish.

Must include, when capability exists:
- model picker
- variant display or selection if exposed
- collapsible reasoning view
- compaction markers
- minimal diagnostics
- minimal message actions

Keep these thin:
- no heavy diagnostics workbench
- no archived-history recall yet
- no full markdown renderer yet unless it becomes unexpectedly cheap after step 4

Validation:
- capability-gating tests
- basic UI visibility and interaction tests for each thin rich surface

## Contract And API Lock For This Plan
- `OpenCodeControl` is the normal embedding API
- built-in startup is the only execution path that must be end-to-end complete in this plan
- `Session` or equivalent advanced input may exist in the contracts, but should not force public completeness in this plan
- control-level snapshot methods may be present as passthroughs, but full snapshot behavior is deferred
- runtime bundle paths, Bun or Node layout assumptions, and concrete CLI details must not leak into the public control contract

## Key Risks Still Present
- upstream startup or event surfaces may still be slightly weaker than the docs currently imply
- thin rich surfaces can still sprawl if markdown polish leaks in early
- target-framework or Avalonia-package confirmation could still adjust scaffolding details

## Questions That Would Increase Confidence Further
No further high-value planning questions are currently required for these five steps.

This plan is now close to the practical ceiling of pre-implementation certainty before real code and validation start surfacing implementation-specific facts.

## Work Board
- [x] status: done | owner: root | file scope: solution root, `src/*`, `tests/*` | deliverable: solution and first-wave project scaffolding | verification: `dotnet build OpenCodeAvalonia.sln` | blocker: none | done-when: step 1 complete
- [x] status: done | owner: root | file scope: `src/OpenCodeAvalonia.Runtime`, `tests/OpenCodeAvalonia.Runtime.Tests` | deliverable: runtime bootstrap or connect smoke path | verification: runtime smoke test and honest local validation against the repo-local upstream checkout | blocker: local Windows validation currently repairs an incomplete Bun-installed `openai@6.34.0` package before launch | done-when: step 2 complete
- [x] status: done | owner: root | file scope: `src/OpenCodeAvalonia.Core`, `tests/OpenCodeAvalonia.Core.Tests` | deliverable: minimum normalized core contracts | verification: contract tests | blocker: none | done-when: step 3 complete
- [x] status: done | owner: root | file scope: `src/OpenCodeAvalonia.Controls`, `tests/OpenCodeAvalonia.Controls.Tests` | deliverable: control baseline | verification: control behavior tests | blocker: none | done-when: step 4 complete
- [x] status: done | owner: root | file scope: `src/OpenCodeAvalonia.Controls`, `tests/OpenCodeAvalonia.Controls.Tests` | deliverable: thin rich surfaces | verification: capability and interaction tests | blocker: markdown polish intentionally deferred | done-when: step 5 complete

## Done When
- the first five implementation steps are complete without reopening the black-box path, runtime boundary, or baseline control scope
- the repo has a working solution and first-wave project graph
- the runtime smoke path proves startup or connect, create, stream, and cancel
- the public contracts are small, normalized, and no longer speculative for the baseline control path
- the control baseline and thin rich surfaces work against normalized contracts rather than raw upstream runtime types
- later work on stable resume, packaging proof, and sample code can proceed without re-planning these first five steps from scratch
