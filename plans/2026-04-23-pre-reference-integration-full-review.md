# 2026-04-23 Pre-Reference-Integration Full Review

## Status
Completed

## Why This Plan Exists
The active forward plan says the next step is the `Reference Integration Slice`.

Before moving into sample/reference work, this review exists to pressure-test whether the current runtime, control, persistence, tests, and release-readiness claims are actually strong enough to justify that sequencing.

This review is intentionally findings-first and should identify any hidden backend, control, packaging, or validation work that should still happen before reference integration.

## Authority Inputs
- `AGENTS.md`
- `docs/architecture/current-state.md`
- `docs/architecture/product-boundary.md`
- `docs/architecture/repo-map.md`
- `docs/reference/control-contract.md`
- `plans/2026-04-22-post-workpiece-3-rebaseline-plan.md`
- current code under `src/`
- current tests under `tests/`

## Review Goals
- verify whether runtime/backend closure is actually sufficient for the current supported black-box goal
- verify whether control/rendering/performance claims are actually sufficient for reference integration
- verify whether the current packaging story is really downstream-usable
- verify whether stable-resume and autosave behavior are adequately closed for the current goal
- verify whether tests/validation are strong enough to justify stepping into sample/reference work
- produce a real readiness verdict with explicit findings, risks, and any required re-sequencing

## Verdict
Not quite ready for `Reference Integration Slice` yet.

The supported black-box backend path is closed enough for the current product goal, and stable-resume/persistence is also closed enough for that goal.

However, the review found two control-side correctness gaps that should still be fixed before host/reference work starts:
- prompt submission is not fully blocked during active/pending states
- several `async void` UI handlers still lack exception handling and can surface failures as unhandled UI-thread exceptions instead of routing them through `ErrorRaised`

## What Is Closed Enough
- backend/runtime for the supported black-box path
- stable-resume/persistence for the current goal
- packaging/runtime readiness enough to continue product work, though not enough to claim full release-readiness

## What Still Needs To Happen Before Reference Integration
1. Block prompt submission while the control is already in active/pending run states where a second submission should not be accepted.
2. Make remaining async UI handlers exception-safe so failures route through `ErrorRaised` instead of escaping the UI thread.
3. Add focused control regression tests for both behaviors.

## Remaining Backend Work
Non-blocking for reference integration:
- stronger app-local/package distribution posture beyond cache-download fallback
- upstream drift hardening around handwritten contracts
- optional secured-remote `ServerEndpoint` auth/header hardening if that scenario is later promoted
- sidecar integrity/signature verification if later release posture requires it
- a few extra restore test cases for safe pending-question restore / unsafe pending-approval downgrade / corrupted autosave fallback

Deferred backend-adjacent work:
- advanced host-provided `Session` path hardening
- host tool override/control mediation
- broader convenience APIs around autosave discovery if later needed

## Confidence
- Backend/runtime closed enough for the supported black-box goal: `88%`
- Restore/persistence closed enough for the current goal: `92%`
- Validation strong enough to move directly into reference integration: `70%`
- Overall readiness to start reference integration right now: `68%`

## Sequencing Recommendation
Before `Reference Integration Slice`, land one small control-correctness closure pass for:
- blocked-state submit behavior
- exception-safe async UI event handlers
- focused regression tests

After that, proceed with reference integration.

## Six-Agent Review Checklist
- [x] status: done | owner: Agent 1 | file scope: `src/OpenCodeAvalonia.Runtime`, `tests/OpenCodeAvalonia.Runtime.Tests`, upstream evidence | deliverable: review runtime/backend closure and sidecar packaging readiness | verification: direct code + test + upstream evidence | blocker: none | done-when: runtime/backend findings are explicit
- [x] status: done | owner: Agent 2 | file scope: runtime/core restore code and tests | deliverable: review stable-resume, autosave, retention, and restore-risk posture | verification: direct code + test evidence | blocker: none | done-when: restore/persistence findings are explicit
- [x] status: done | owner: Agent 3 | file scope: control code/tests | deliverable: review transcript performance, markdown/rendering, lifecycle, and UX correctness | verification: direct code + test evidence | blocker: none | done-when: control findings are explicit
- [x] status: done | owner: Agent 4 | file scope: contracts/docs vs code | deliverable: review whether docs/claims overstate the actual product surface or readiness | verification: direct doc-to-code reconciliation | blocker: none | done-when: claim gaps are explicit
- [x] status: done | owner: Agent 5 | file scope: tests, solution, validation posture, packaging/release implications | deliverable: review whether current validation is sufficient before sample/reference work | verification: direct test/project/validation evidence | blocker: none | done-when: validation gaps are explicit
- [x] status: done | owner: Agent 6 | file scope: all current authority docs, plans, src/tests | deliverable: integrated readiness verdict and sequencing recommendation before reference integration | verification: synthesis across all lanes | blocker: none | done-when: a clear go/no-go verdict and required pre-work are explicit
