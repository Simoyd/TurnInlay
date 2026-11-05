# UI Responsiveness Repair

Date: 2026-11-05. Candidate work based on `5b44bb758`; integrated acceptance is pending. This is an implementation/evidence record, not a frame-time or Windows usability claim.

## Decisions For Review

- **R1 — used:** tool-result cache identity is semantic, not generated-record dictionary identity. Immutable retained-body string hashes use weak keys; no body lifetime, retention limit or content truncation is added.
- **R2 — used:** cold Markdown reuses the existing parser worker, ownership and retirement path. Completion applies to one materialized row rather than invalidating its entire nested parent. Existing live-stream limits stay live-stream limits; cold parsing retains the renderer's existing behavior. No new scheduler, timer, retry, whole-timeline virtualization or compatibility path is added.
- **R3 — used:** typing updates draft-dependent state and reconciles suggestion items without resetting unchanged collections. Range-free edits retain their parts. All matching skill identities remain available; no new suggestion cap is imposed.
- **R4 — used:** local pending feedback uses existing surfaces and is fenced to its request/import lifetime. Approval/Form response buttons are disabled only for the matching pending request; attachment preparation gates Send/Attach but not typing. Native acknowledgment remains authoritative.

## UI Affordance Precedent Brief

Local precedents: `OpenCodeControl.Composer.cs` already publishes file-search Loading/Error via `ComposerSuggestionViewItem.ForStatus`; `OpenCodeControl.axaml` owns the approval/Form heading and action rows. These exact local surfaces cover the density and interaction path; no external icon/chrome precedent is needed. The repair reuses those rows, styles, margins, theme resources and automation-labelled text. It adds no glyph, persistent row, focus move, modal or host-shell responsibility. Pending text describes dispatch, not success; failure uses the existing error card and leaves native pending state intact. Pointer and keyboard actions use the same guard. Validation covers held replies/imports, duplicate activation, replacement ownership and continued typing; Windows/manual and assistive certification remain not run.

## Subtraction And Evidence

Removed raw result-record hashing, whole-transcript diagnostic tail searches, UI cold-parser invocation, duplicate full-chrome refresh from text edits and clear/repopulate suggestion selection. Removed whole-parent invalidation on accepted parse completion; physical row/ownership/lifetime checks remain.

The two render-identity regression tests failed on the original source and passed after the repair. Focused cold/composer/coordinator checks passed 20 cases; pending/composer/question/identity checks passed 96 Controls cases plus one Runtime and one DebugHost case. The first full Controls fast pass passed 698 and failed two tests that assumed synchronous cold parsing; those tests now own a presentation lifetime, accept worker completions and await rendered readiness. Both exact failures passed after reconciliation. A test-authoring attempt to implement Avalonia's non-client-implementable storage interface failed compilation; it was removed in favor of exercising the actual import lifetime/feedback boundary without a product test seam. No Windows or private-profile work occurred.

Full integrated build/fast/all-slow, scoped independent verification and final local handoff are pending. Blockers: none currently. Human decisions: none. No latency percentiles or real desktop improvements have yet been measured.
