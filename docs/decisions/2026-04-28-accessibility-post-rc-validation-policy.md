# Accessibility Post-RC Validation Policy

Date: 2026-04-28

## Status
Accepted.

## Decision
Accessibility remains a repo value and control-quality expectation, but formal accessibility validation is deferred until after the first RC.

Current implementation work should still include obvious accessibility improvements when they are local, low-risk, and naturally adjacent to the changed UI. Examples include stable automation names, reachable keyboard actions, visible focus behavior, and avoiding hover-only required actions.

Formal accessibility testing, acceptance evidence, manual screen-reader runs, and accessibility release claims are not part of the current post-route/reduction plan. They should be planned as a later Windows-first accessibility pass after the first RC path is established.

Non-Windows accessibility validation remains out of scope for the current plan because the current plan is Windows-only.

## Rationale
- The first RC goal is to publish the reusable one-control foundation first, not to complete release-grade accessibility proof.
- Obvious accessibility affordances are cheaper and safer to include as code is touched than to retrofit later.
- Manual accessibility validation needs focused time, acceptance criteria, platform scope, and recorded evidence, so it should not be silently implied by unrelated engineering work.

## Consequences
- Agents should not remove or ignore obvious accessibility affordances during normal UI work.
- Agents should not block current route/runtime/docs work on formal accessibility testing.
- Any future accessibility validation pass must record exact platform, assistive technology, commit, runtime path, evidence, and remaining gaps.
