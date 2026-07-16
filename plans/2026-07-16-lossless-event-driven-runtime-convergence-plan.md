# Lossless Event-Driven Runtime Convergence Plan

Date: 2026-07-16

Status: High-level investigation seed; intentionally incomplete; no product implementation is authorized by this document

## Purpose

Make managed global events the reliable steady-state trigger for Runtime convergence, retain targeted HTTP reconciliation where authoritative state must be fetched, and stop relying on periodic watchdog polling to sustain normal correctness.

## Relationship To The Current Overflow Repair

`plans/2026-07-15-global-event-subscriber-overflow-repair-plan.md` remains the immediate dump-proven repair for queue overflow, broad routing, and silent subscriber death.

This plan is a separate broader follow-up. It does not expand or delay that repair. A full investigation must replace the vague areas below with source-backed scope before implementation begins.

## Desired End State

- Correctly routed events are lossless, ordered, isolated, and visibly fail when their handler fails.
- Each event triggers the narrow authoritative state reads needed for that event class.
- Startup, attach, and reconnect establish a complete authoritative baseline.
- Transcript, state, operator requests, child Tasks, Todo progress, titles, catalogs, and work boundaries converge without periodic polling as their normal driver.
- Any retained watchdog is a bounded safety diagnostic or repair path, not a hidden primary synchronization mechanism.

## Investigation Areas

1. Map every supported global event to the Runtime state it owns and any authoritative HTTP route it should trigger.
2. Separate normal event-triggered reconciliation from startup, attach, reconnect, and exceptional repair behavior.
3. Identify every current behavior that depends on submit/watchdog polling for steady-state correctness.
4. Define ordering, idempotency, backpressure, failure visibility, and cross-session routing invariants.
5. Cover transcript/status, approvals/questions, children and Task binding, child activity, Todo, title/session facts, catalog invalidation, errors, compaction, and `/turns` work boundaries.
6. Re-evaluate the final design against the incoming display/layout performance work and the landed overflow repair.
7. Define deterministic, current-sidecar, and operator proof appropriate to the resulting scope.

## Non-Goals

- Removing targeted HTTP reads that supply authoritative state.
- Adding retries, resubscription, broad polling, identity guesses, or sample-only workarounds.
- Promoting event cursor replay into current scope without a separate explicit decision.
- Changing provider execution semantics or adding visible UI redesign.

## Rough Sequence

1. Complete the source and protocol investigation.
2. Turn findings into explicit convergence invariants and a bounded implementation design.
3. Implement the smallest event-driven slices across the affected Runtime lanes.
4. Prove normal operation without watchdog dependence, then prove startup/reconnect and real failure behavior separately.
5. Update current architecture and contract documentation with only the behavior that actually lands.

## Preliminary Completion Framing

The work is complete only when healthy managed-global delivery is sufficient to drive normal Runtime convergence across all supported event-owned lanes, targeted reconciliation remains authoritative, and any remaining watchdog behavior is documented and proven non-primary.

## Flat Done Ledger

- [x] Record the promoted high-level investigation seed.
- [ ] Perform the full source, protocol, and current-sidecar investigation.
- [ ] Replace vague scope with evidence-backed requirements and exclusions.
- [ ] Decide the retained watchdog role explicitly.
- [ ] Define implementation units and validation evidence.
- [ ] Implement, validate, document, and close the resulting plan.

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Full investigation | Final scope and design must be source- and protocol-backed | Later dedicated investigation requested by the user | This document is intentionally only a vague seed | None | User explicitly deferred the full investigation | Open | Perform the investigation before authorizing implementation |
| Incoming performance work and overflow repair | Final design must match the landed Runtime/event shape | Final diffs or integrated commits from those efforts | They are separate active work | None | User identified the broader sequencing | Open | Re-evaluate overlap during the investigation |

Manual blocker/bypass ledger: 2 open investigation inputs; no bypass or fallback is accepted.

## Current Validation Status

- Plan wording and routing validation: passed (`git diff --cached --check`, conflict-marker scan, and staged diff review).
- Product validation: not applicable; this plan changes no product behavior.
- Full investigation evidence: not run; explicitly deferred.
