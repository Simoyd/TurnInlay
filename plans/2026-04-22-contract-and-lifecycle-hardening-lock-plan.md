# 2026-04-22 Contract And Lifecycle Hardening Lock Plan

## Status
Completed

## Why This Plan Exists
The remaining-work replan identified contract and lifecycle hardening as the first remaining product work piece after the completed first five steps.

This separate plan locks that work piece tightly enough to execute with much higher confidence and lower contract churn.

This is the completed execution record for remaining-work piece 1.

## Authority Inputs
- `AGENTS.md`
- `docs/architecture/current-state.md`
- `docs/architecture/product-boundary.md`
- `docs/architecture/repo-map.md`
- `docs/reference/control-contract.md`
- `plans/2026-04-22-remaining-work-replan.md`
- current code in `src/OpenCodeAvalonia.Core`, `src/OpenCodeAvalonia.Controls`, and relevant tests

## Scope
In scope:
- mode exclusivity and mode-transition rules
- explicit reset/shutdown semantics for the control-owned black-box path
- stale host-bridge completion safety for approvals and questions
- lifecycle ownership rules for owned vs host-provided sessions
- explicit v1 tool-mediation stance in docs and contracts
- tests directly required to lock the above behavior
- durable doc updates for the locked rules

Out of scope:
- stable-resume implementation
- runtime streaming/SSE fixes
- transcript virtualization and broader performance work
- runtime packaging proof
- sample orchestration and sample host
- public hardening of the advanced `Session` path beyond honest preview/deferred containment
- host tool override/control seam implementation

## Confidence
- overall confidence for this work piece with the locked decisions below: `95%`
- explicit reset/mode rules: `97%`
- preview/deferred `Session` containment: `93%`
- stale host-bridge completion safety: `96%`
- lifecycle ownership rules: `92%`
- tool-mediation deferral posture: `98%`
- targeted test coverage for this work piece: `94%`

The remaining uncertainty is now mostly implementation detail, not planning ambiguity.

## Execution Result
- `OpenCodeControl` now exposes `ResetAsync()` as the explicit lifecycle and mode-transition boundary.
- Active-session replacement is now blocked until `ResetAsync()` is called, both for owned black-box sessions and the preview/deferred `Session` path.
- Control-owned sessions are disposed only through explicit ownership rules on reset, while host-provided sessions remain host-owned.
- Approval and question host-bridge completions are now bound to the originating session instance and pending request id.
- Docs now explicitly say that built-in OpenCode tool execution stays in v1 while host tool override/control remains deferred.
- Targeted control tests now cover reset, replacement, stale completion safety, and built-in tool activity visibility.

## Locked Decisions

### 1. Black-box Path Remains The Real Product Path
- `OpenCodeControl` with built-in startup remains the real supported path.
- The already-public `Session` input remains exposed, but is treated as preview/deferred for now.
- This work piece should contain that preview path honestly rather than harden it into a fully supported v1 lane.

### 2. Built-In OpenCode Tools Still Work In V1
- The existing OpenCode tool execution path remains part of v1 through the black-box runtime path.
- Tool activity and tool-result visibility remain in scope.
- What is explicitly deferred is host-side tool override/control mediation as a normalized request/decision seam.

### 3. Tool Mediation Contract Decision
- Do not add a new host tool-request/decision seam in this work piece.
- Update docs so they clearly distinguish:
  - built-in OpenCode tools and tool activity are part of v1
  - advanced host override/control of tool execution is deferred

### 4. Explicit Reset Is Required
- Mode switching must require either:
  - a fresh control instance, or
  - an explicit `ResetAsync()` call on the existing control
- Silent mode mutation is not allowed.

Execution default for this plan:
- add `ResetAsync()` to `OpenCodeControl`
- use it as the explicit lifecycle and mode-transition boundary for owned sessions

### 5. No Auto-Dispose On Visual Detach
- Do not auto-dispose an owned black-box session merely because the control leaves the visual tree.
- Detach/unload can be transient in UI frameworks and must not be treated as a reliable user intent to destroy the session.
- Lifecycle cleanup must be explicit through `ResetAsync()` and existing replacement ownership rules.

### 6. Session Ownership Rules
- if the control created the active session in black-box mode, the control owns disposal
- if the host supplied `Session`, the host owns disposal
- `ResetAsync()` must:
  - detach event handlers
  - clear control/view-model state
  - dispose the active session only if the control owns it
  - leave a host-provided session undisposed
  - return the control to the empty/uninitialized black-box-ready state

### 7. Mode-Transition Rules
- `StartAsync()` is valid only when:
  - `Session` is null
  - no active session is currently bound
- assigning `Session` is valid only when:
  - no owned black-box session is currently active, or
  - the control was explicitly reset first
- replacing one preview/deferred host-provided session with another may still require `ResetAsync()` for consistency rather than silent replacement

Execution default for this plan:
- prefer one consistent rule: any active session replacement requires `ResetAsync()` first

### 8. Host-Bridge Completion Safety
- When approval/question host-bridge tasks are launched, capture:
  - originating session instance
  - originating request id
- On completion, only respond if:
  - the captured session is still the active session
  - the corresponding pending request id still matches
- Otherwise ignore the completion safely.

### 9. Preview/Deferred `Session` Path Messaging
- Keep `Session` public for now.
- Update docs and comments so it is described as preview/deferred rather than fully hardened/supported.
- Do not widen its scope in this work piece beyond containment, parity rule statements, and replacement/reset safety.

## Implementation Shape

### Required code changes
- `OpenCodeControl`
  - add `ResetAsync()`
  - enforce explicit replacement rules
  - enforce start/reset/session-binding rules consistently
  - bind host-bridge completions to originating session/request
- supporting control view-model or helper code only if needed to clear state cleanly
- minimal contract/doc adjustments in `OpenCodeContracts.cs` only if needed to keep the public surface honest for this work piece

### Avoid in this pass
- adding a new tool mediation interface
- adding persistence implementation
- adding transcript virtualization
- adding markdown contract changes unless absolutely forced by lifecycle work

## Tests Required
- starting in black-box mode when `Session` is already set should fail predictably
- assigning/replacing `Session` while an owned black-box session is active should fail until `ResetAsync()` is called
- `ResetAsync()` should dispose owned sessions and clear control state
- `ResetAsync()` should not dispose host-provided sessions
- stale approval completion after reset/rebind should not target the new session
- stale question completion after reset/rebind should not target the new session
- built-in tool activity visibility should remain unaffected by the deferral of host tool override/control

## Docs Required
- `docs/reference/control-contract.md`
  - current snapshot of the public control surface
  - integration mode rules
  - lifecycle/reset rules
  - explicit preview/deferred language for `Session`
  - explicit deferral language for host tool override/control
- `docs/architecture/product-boundary.md`
  - ownership split for session lifecycle and tool policy wording
  - control boundary wording for explicit reset and preview/deferred advanced mode
- `plans/2026-04-22-remaining-work-replan.md`
  - work piece 1 confidence and execution authority note

## Work Board
- [x] status: completed | owner: root | file scope: `src/OpenCodeAvalonia.Controls`, `tests/OpenCodeAvalonia.Controls.Tests` | deliverable: explicit reset, mode-transition, and ownership behavior | verification: control tests | blocker: none | done-when: reset and replacement rules are enforced
- [x] status: completed | owner: root | file scope: `src/OpenCodeAvalonia.Controls`, relevant docs | deliverable: stale host-bridge completion safety | verification: control tests | blocker: none | done-when: approval/question completions are safely session-bound
- [x] status: completed | owner: root | file scope: `docs/reference/control-contract.md`, `docs/architecture/product-boundary.md`, `plans/2026-04-22-remaining-work-replan.md` | deliverable: honest preview/deferred and tool-mediation deferral docs | verification: doc review against code | blocker: none | done-when: docs match the locked posture

## Validation Result
- `dotnet build OpenCodeAvalonia.sln`
- `dotnet test OpenCodeAvalonia.sln --no-build`

## Done When
- mode switching cannot happen silently
- `ResetAsync()` is the explicit lifecycle boundary for an active control instance
- owned black-box sessions are disposed only through explicit reset/replacement ownership rules, not mere detach
- host-provided sessions are never disposed by the control on reset
- stale approval/question completions cannot target the wrong session after rebind/reset
- docs clearly say that built-in OpenCode tools remain part of v1 while host tool override/control is deferred
- the preview/deferred `Session` path is contained honestly without being over-hardened in this pass
