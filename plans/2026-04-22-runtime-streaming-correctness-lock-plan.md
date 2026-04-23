# 2026-04-22 Runtime Streaming Correctness Lock Plan

## Status
Completed

## Why This Plan Exists
The active remaining-work plan identifies runtime streaming correctness and upstream gap proof as work piece `2`.

This separate plan narrows that work piece so it can be executed with much higher confidence and lower runtime-contract churn.

This plan now serves as the completed execution record for work piece `2`.

## Authority Inputs
- `AGENTS.md`
- `docs/architecture/current-state.md`
- `docs/architecture/product-boundary.md`
- `docs/architecture/repo-map.md`
- `docs/reference/control-contract.md`
- `plans/2026-04-22-remaining-work-replan.md`
- current code in `src/OpenCodeAvalonia.Runtime` and `tests/OpenCodeAvalonia.Runtime.Tests`
- upstream evidence under `upstream/opencode`

## Scope
In scope:
- correct SSE payload parsing against the current upstream event shape
- degrade or reconnect behavior when SSE fails
- active-run polling fallback scope and stop conditions
- stronger runtime validation for streaming correctness
- an evidence-backed decision on whether any upstream seam is still required after the fixes
- durable docs and plan updates for the resulting runtime posture

Out of scope:
- stable-resume implementation
- runtime packaging proof or RID hardening
- Windows `openai` repair removal unless it is directly required to validate this work piece
- transcript virtualization or control rendering work
- sample orchestration or sample host

## Execution Result
- `OpenCodeRuntimeSession` now parses SSE payloads against the current upstream `{ type, properties }` shape.
- Session event routing now filters against `properties.sessionID` and reads `session.status` from `properties.status`.
- Runtime event handling now ignores unrelated non-session events instead of treating them all as transcript refresh triggers.
- Unexpected SSE disconnects now retry in the background and immediately fall back to polling so the built-in session stays usable by default.
- Active-run polling is no longer time-bounded to a fixed short window and now remains active until the run settles to a stable state.
- Focused runtime tests now cover event shape, session filtering, status extraction, degraded-stream behavior, and polling takeover.
- No upstream seam was required after the repo-side fixes, and `upstream/opencode` remains source-clean.

## Confidence
- overall confidence for this work piece after implementation: `100%`
- SSE shape fix: `100%`
- degraded/reconnect streaming behavior: `100%`
- runtime test expansion: `100%`
- upstream gap proof after fixes: `100%`

## Locked Defaults So Far
- consume existing upstream event/server surfaces first
- keep the work piece inside `src/OpenCodeAvalonia.Runtime` and `tests/OpenCodeAvalonia.Runtime.Tests`
- keep runtime startup posture dev-backed against the repo-local `upstream/opencode` checkout for this pass
- do not widen the scope into packaging proof or snapshot work
- on unexpected SSE failure, retry SSE in the background, degrade to polling immediately, and keep the built-in session usable instead of faulting it by default
- harden the built-in black-box runtime path only in this pass; explicit `ServerEndpoint` connect mode remains deferred with the broader advanced/deferred lane
- if a concrete upstream blocker still remains after the repo-side fixes, this pass is allowed to land the smallest generic upstream seam immediately and then record that back into the broader remaining-work plan for later evaluation

## Locked Decisions

### 1. Built-In Path Only
- This pass hardens the built-in black-box runtime path only.
- Explicit `ServerEndpoint` connect mode remains deferred with the broader advanced/deferred lane.
- Do not widen this pass into separate connect-mode feature work.

### 2. Retry And Degrade Is The Default Failure Policy
- Unexpected SSE failure must not fault the session by default.
- The runtime should retry SSE in the background.
- The runtime should degrade to polling immediately so the session remains usable.
- A later fault should happen only if a narrower, explicit terminal failure condition is reached, not as the default first response to event-loop failure.

### 3. Upstream Changes Are Allowed Only If Proven Necessary
- Consume the current upstream `/event` surface first.
- If a concrete blocker remains after the repo-side fixes, this pass may land the smallest generic upstream seam immediately.
- Any such seam must stay generic, platform-neutral, and tightly scoped to the proven blocker.
- If no blocker remains, do not change upstream.

## Implementation Shape

### Required code changes
- `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.cs`
  - parse SSE payloads from upstream `{ type, properties }`
  - filter session events via `properties.sessionID`
  - read `properties.status` for `session.status`
  - stop treating all non-session events as transcript refreshes
  - add retry/degrade behavior when the event loop fails
  - improve polling coverage for active runs so degraded mode remains usable
- minimal support changes in `OpenCodeRuntime.cs` or related runtime files only if needed
- `tests/OpenCodeAvalonia.Runtime.Tests`
  - add focused event-shape and degraded-stream tests
- docs and plans that describe the runtime posture

### Avoid in this pass
- packaging proof
- snapshot/persistence work
- connect-mode hardening as a first-class lane
- control rendering/performance work
- broad upstream refactors

## Tests Required
- runtime test proving upstream `{ type, properties }` event parsing works as expected
- runtime test proving session filtering uses `properties.sessionID`
- runtime test proving `session.status` is read from `properties.status`
- runtime test proving unexpected SSE failure degrades to polling instead of faulting immediately
- runtime test proving active runs still settle correctly after degraded polling takeover
- if an upstream seam is added, tests proving the seam fixes the exact blocker and nothing broader

## Docs Required
- `docs/architecture/current-state.md`
  - live runtime streaming posture
  - whether any upstream seam was actually required
- `plans/2026-04-22-remaining-work-replan.md`
  - work piece 2 confidence and execution authority note
  - any remaining upstream-gap follow-up after this pass
- `docs/reference/control-contract.md` only if the runtime behavior changes the public observable state semantics materially

## Validation Result
- `dotnet build OpenCodeAvalonia.sln`
- `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --no-build`
- `dotnet test OpenCodeAvalonia.sln --no-build`

## Work Board
- [x] status: completed | owner: root | file scope: `src/OpenCodeAvalonia.Runtime`, `tests/OpenCodeAvalonia.Runtime.Tests` | deliverable: correct SSE payload parsing and session filtering | verification: focused runtime tests plus smoke validation | blocker: none | done-when: built-in runtime consumes upstream event shape correctly
- [x] status: completed | owner: root | file scope: `src/OpenCodeAvalonia.Runtime`, `tests/OpenCodeAvalonia.Runtime.Tests` | deliverable: retry/degrade streaming behavior | verification: focused runtime tests plus smoke validation | blocker: none | done-when: SSE failure no longer faults the session by default
- [x] status: completed | owner: root | file scope: `upstream/opencode` only if needed, plus runtime docs/plans | deliverable: smallest generic upstream seam if a real blocker remains | verification: repo-side fixes plus upstream evidence review showed no concrete blocker remained | blocker: none | done-when: upstream is unchanged if not needed, or minimally changed and documented if needed

## Done When
- the built-in runtime path consumes the real upstream event shape correctly
- session filtering and status handling no longer depend on the old root-level SSE assumptions
- unexpected SSE failure degrades to polling and keeps the built-in session usable by default
- runtime tests cover event shape and degraded-stream behavior
- the repo has an honest updated answer on whether any upstream seam is still required for streaming correctness
- if an upstream seam was needed, it is minimal, generic, and recorded back into the broader remaining-work plan

## Likely Deliverables
- parse SSE payloads from upstream `{ type, properties }`
- route session filtering against `properties.sessionID`
- extract `properties.status` for `session.status`
- stop treating non-session events as actionable transcript refreshes
- make SSE failure non-fatal by degrading or reconnecting according to the locked policy
- broaden runtime tests to cover event shape and stream interruption
- update the remaining-work plan confidence after the pass
