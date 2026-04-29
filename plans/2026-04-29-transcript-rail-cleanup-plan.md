# Transcript Rail Cleanup Plan

Date: 2026-04-29

## Scope

Clean up the transcript organization rails in the reusable control:
- remove bracket tick caps so rails render as plain vertical lines
- tighten the rail-column horizontal footprint now that tick caps are gone
- place user-message rails to the right of user message content instead of in the left rail stack

## Assumptions And Unknowns

- This is a reusable-control presentation change only; no runtime, contract, or product-boundary change is intended.
- Existing compaction/working nested transcript detail should preserve tier ordering and non-negative layout.
- Automated headless layout assertions are sufficient for this UI geometry pass; no manual QA is required by the request.

## Done Ledger

| Item | Status | Evidence |
| --- | --- | --- |
| Remove rail tick caps | Complete | `OpenCodeControl.axaml` now renders only the vertical rail backplate and role-colored rail; `TranscriptProjectsCompactionBoundaryAsExpandableWorkingAndSummaryRows` asserts no tick-cap border children remain in checked brackets. |
| Narrow rail columns | Complete | Rail columns changed from `12,6,12,6,12,*` to `6,3,6,3,6,*,6`; content/footer lane margins tightened from `48` to `24`. |
| Move user rails right of user messages | Complete | `OpenCodeMessageViewItem.TranscriptBracketColumn` routes normal user message rails to the right rail lane, with visual assertions for nested user and original-prompt rows. |
| Keep docs current | Complete | Updated `docs/reference/control-contract.md` and `docs/architecture/current-state.md` with the plain-rail/right-user-rail geometry. |
| Validate | Complete | Passed focused rail test, reran the initially failing user bubble alignment test after updating its expected content edge, passed `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`, and passed controls `Risk=TranscriptRendering`. |
| Commit handoff | Complete | Included in the local task-branch handoff commit on `ai/transcript-rail-cleanup`. |

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| None | None | None | None | None | Not needed | Clear | Continue |
