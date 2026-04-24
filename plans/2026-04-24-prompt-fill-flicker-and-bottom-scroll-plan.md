# 2026-04-24 Prompt Fill Flicker And Bottom Scroll Plan

## Status
Completed

## Problem Statement
Manual sample-host smoke still shows assistant text filling in by several-line chunks that overwrite previous visible output before the completed text appears. The transcript also sometimes stops staying pinned to the bottom while output is streaming.

## Findings
- Live SSE `message.part.delta` handling appends text into `_liveMessages` correctly.
- The active-run polling fallback still calls full `RefreshAllAsync(...)` every `250ms` and currently replaces `_liveMessages` with the REST `/session/{id}/message` snapshot wholesale.
- When that REST snapshot lags the SSE stream, the control receives a shorter transcript state and visibly regresses the assistant bubble before later deltas or final refresh catch up.
- The existing `message.part.updated` protection preserves accumulated text only for part-update events; it does not protect full-refresh reconciliation.
- The transcript bottom-lock handler treats any non-programmatic upward offset delta as operator intent before it checks whether the extent/layout changed from tail growth or virtualization realization.
- Tail growth, code-block realization, or a stale shorter refresh followed by longer output can produce scroll/extent changes that look like upward movement and accidentally unlock follow mode.

## Assumptions
- Full refresh remains the reconciliation authority once it has text at least as complete as the live SSE text.
- During active streaming, a shorter full-refresh text part for the same message/part is more likely stale transport state than an intentional replacement.
- If a user actually scrolls upward, the event should generally have a vertical offset delta without the same tail extent-growth signature.

## Fix Plan
1. Merge full-refresh message snapshots with the existing live transcript cache during active streaming instead of blindly replacing longer live text with shorter refreshed text.
2. Preserve live part identifiers when a stale full refresh is merged by part index, so later SSE deltas for the original upstream part id keep applying.
3. Keep final/full reconciliation behavior when the refreshed text is equal or longer than the accumulated live text.
4. Reorder bottom-lock scroll handling so extent/layout growth from a previously bottom-locked transcript keeps follow mode enabled before upward-delta unlock logic runs.
5. Add focused runtime and control tests that reproduce stale refresh overwrite and bottom-follow across bursty tail resize updates.
6. Update durable current-state/control-contract notes if the runtime/control behavior changes.

## Work Board
- [x] status: done | owner: root implementation agent | file scope: `src/OpenCodeAvalonia.Runtime`, runtime tests | deliverable: stale full-refresh snapshots no longer regress live streaming text | verification: focused runtime test plus full build/test | blocker: none | done-when: shorter refresh cannot overwrite accumulated live assistant text during active streaming
- [x] status: done | owner: root implementation agent | file scope: `src/OpenCodeAvalonia.Controls`, control tests | deliverable: bottom-follow remains locked across tail extent/layout changes | verification: focused control test plus full build/test | blocker: none | done-when: transcript stays bottom-pinned while operator has not scrolled up
- [x] status: done | owner: root implementation agent | file scope: `docs/architecture/current-state.md`, `docs/reference/control-contract.md`, this plan | deliverable: durable docs reflect the hardening | verification: docs reviewed against implementation | blocker: none | done-when: live repo truth and contract behavior are current

## Validation Target
- `dotnet build OpenCodeAvalonia.sln`
- `dotnet test OpenCodeAvalonia.sln`

## Implementation Notes
- `OpenCodeRuntimeSession` now merges full-refresh snapshots with the existing live transcript cache during active streaming, preserving longer live text/reasoning parts when the endpoint snapshot is shorter than the accumulated SSE deltas.
- The merge preserves live upstream part ids when it falls back to part-index matching, so subsequent `message.part.delta` events continue applying to the same in-flight part.
- Equal-or-longer refreshed text still reconciles normally, so final endpoint state remains authoritative once it catches up.
- `OpenCodeControl` now handles bottom-locked extent/layout changes before treating a negative offset delta as user upward scroll intent.

## Validation Results
- `dotnet test tests\OpenCodeAvalonia.Runtime.Tests\OpenCodeAvalonia.Runtime.Tests.csproj` passed with `32` tests.
- Initial parallel focused test execution caused a transient build output file lock between runtime and controls projects; rerunning controls serially resolved it.
- `dotnet test tests\OpenCodeAvalonia.Controls.Tests\OpenCodeAvalonia.Controls.Tests.csproj` passed with `57` tests.
- `dotnet build OpenCodeAvalonia.sln` passed with `0` warnings and `0` errors.
- `dotnet test OpenCodeAvalonia.sln` passed with `99` total tests across core, runtime, controls, and sample-host test projects.
