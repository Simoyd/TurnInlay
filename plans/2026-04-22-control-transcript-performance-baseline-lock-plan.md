# 2026-04-22 Control Transcript Performance Baseline Lock Plan

## Status
Completed

Historical correction, 2026-05-02 Wave 6E: this execution record originally claimed true transcript virtualization through `ListBox`/`VirtualizingStackPanel`. Current repo truth is that the control uses bounded incremental projection/caches but not true virtualization; transcript virtualization is locked as future work in `plans/2026-05-01-cleanup-readiness-lockdown-plan.md`.

## Why This Plan Exists
The active forward plan identifies `Control Transcript Performance Baseline` as the next remaining work piece.

The current control still rebuilds transcript/view state too broadly on every session change, and the rendered transcript is not yet bounded enough for long sessions.

This separate plan narrows that work into one bounded execution unit so an implementation agent can move end-to-end without reopening settled runtime, restore, packaging, or sample-boundary decisions.

This is now the completed execution record for the current forward work piece.

## Outcome
- `OpenCodeControl` now coalesces session refresh work and applies selective control sync by `OpenCodeSessionChangeKind` instead of full control refreshes on every `Changed` event.
- `OpenCodeControlViewModel` now performs keyed incremental transcript sync by stable message id and no longer relies on `Messages.Clear()` for normal transcript refreshes.
- historical correction: this pass targeted a virtualized `ListBox`/`VirtualizingStackPanel`, but that is no longer current implementation truth; current bounded rendering uses incremental projection/caches while true virtualization remains future work.
- bounded per-message render caches are now in place for transcript item rendering.
- `ApprovalRequested` and host-bridge approval/question dispatch are now edge-triggered for unchanged pending request ids.
- focused control tests covered long streaming transcripts, compaction-heavy histories, edge-trigger pending-event behavior, and the historical virtualization target; they are not current proof of true virtualization.

## Authority Inputs
- `AGENTS.md`
- `docs/architecture/current-state.md`
- `docs/architecture/product-boundary.md`
- `docs/architecture/repo-map.md`
- `docs/reference/control-contract.md`
- `plans/2026-04-22-post-workpiece-3-rebaseline-plan.md`
- current code in `src/OpenCodeAvalonia.Controls`, `src/OpenCodeAvalonia.Core`, and relevant tests

## Scope
In scope:
- stop full transcript rebuilds on every session change
- make transcript sync incremental and keyed by stable message identity plus change kind
- historical target only, superseded 2026-05-02 Wave 6E: add a true virtualized transcript rendering strategy for long sessions
- add bounded per-message render caches for transcript rendering
- reduce duplicate host-facing event churn caused by full sync behavior
- add long-session and compaction-aware control tests
- keep durable docs current in the same turn

Out of scope:
- explicit markdown feature completion beyond minimal groundwork needed to avoid future churn
- runtime packaging work
- sample/reference integration work
- advanced-mode hardening
- broad runtime/restore changes

## Confidence
- overall confidence for this work piece with the locked decisions below: `91%`
- incremental sync architecture: `92%`
- original true virtualization target, superseded as current truth: `87%`
- bounded render cache design: `88%`
- edge-trigger event behavior: `97%`
- long-session/compaction-aware tests: `91%`

Historical note: the main uncertainty at the time was the exact Avalonia implementation shape for true virtualization, not the product boundary.

## Locked Decisions

### 1. Original Virtualization Success Bar
- Historical correction, 2026-05-02 Wave 6E: the original true-virtualization success bar below did not remain current implementation truth.
- Current docs must treat true transcript virtualization as locked future work, not as a completed `ListBox`/`VirtualizingStackPanel` capability.

### 2. Incremental Sync Must Replace Full Rebuilds
- The current `Messages.Clear()` / full rebuild path is not acceptable after this pass.
- Use stable message identity as the primary key for transcript item reuse/update.
- Use `OpenCodeSessionChangeKind` as a real input into update behavior wherever practical.

### 3. Host-Facing Pending Interaction Events Should Be Edge-Triggered
- Approval/question events should fire only when the relevant pending request changes, not on every refresh while the same request remains pending.
- This is separate from the internal host-bridge dedupe that already exists.

### 4. Markdown Completion Stays Out Of Scope
- Full markdown feature work remains the next work piece.
- Small prep is allowed only when it naturally falls out of this pass and clearly reduces later churn.
- Do not claim markdown is complete in this pass.

### 5. Keep Existing Product Boundaries Intact
- no embedded editor/browser/viewer
- no sample code in this pass
- no advanced-mode hardening in this pass
- no widening of the supported product boundary to solve performance problems

## Implementation Shape

### Required control work
- `OpenCodeControlViewModel`
  - replace transcript `Clear()`/rebuild behavior with keyed incremental sync
  - stop rebuilding unrelated collections when only one lane changed
  - preserve per-item state where possible
- `OpenCodeControl`
  - consume change kinds more selectively instead of full-syncing on every session change
  - suppress duplicate `ApprovalRequested` and related host-facing event churn for unchanged pending requests
- transcript rendering/XAML
  - historical target, superseded as current truth: introduce a true virtualized transcript surface or another implementation that is honestly equivalent in effect
- rendering support
  - add bounded per-message cached render state where useful

### Required tests
- long-session transcript update tests
- compaction-heavy transcript tests
- repeated streaming/tail-update tests
- duplicate approval/question event regression tests
- tests that verify transcript item reuse/update behavior at the intended abstraction level

### Allowed small prep only if needed
- tiny markdown-related groundwork if it clearly reduces future churn and does not turn this into the markdown feature pass

### Avoid in this pass
- making markdown a completed feature
- packaging work
- sample host/orchestration work
- preview/deferred advanced-mode hardening

## Validation Expectations
- `dotnet build OpenCodeAvalonia.sln`
- `dotnet test OpenCodeAvalonia.sln --no-build`
- targeted control tests for:
  - long transcript updates
  - compaction-aware histories
  - repeated streaming/tail updates
  - edge-triggered approval/question event behavior
  - bounded transcript behavior at the control level; historical virtualized-behavior assertions are superseded

Validation results:
- `dotnet build OpenCodeAvalonia.sln` passed
- `dotnet test OpenCodeAvalonia.sln --no-build` passed

## Required Docs Changes
- `docs/architecture/current-state.md`
  - updated transcript-performance truth after the pass
- `docs/reference/control-contract.md`
  - only if observable control behavior/capability wording changes materially
- `plans/2026-04-22-post-workpiece-3-rebaseline-plan.md`
  - work piece `2` confidence and execution authority note

## Work Board
- [x] status: completed | owner: root | file scope: `src/OpenCodeAvalonia.Controls`, control tests | deliverable: incremental transcript sync and reduced duplicate event churn | verification: targeted control tests plus `dotnet test OpenCodeAvalonia.sln --no-build` | blocker: none | done-when: transcript updates stop full-rebuilding by default
- [x] status: historically completed, superseded 2026-05-02 Wave 6E | owner: root | file scope: `src/OpenCodeAvalonia.Controls`, control tests/XAML | deliverable: original virtualized transcript rendering target | verification: historical long-session and compaction-aware tests; current docs no longer claim `VirtualizingStackPanel` virtualization | blocker: none | done-when: current truth routes true virtualization to future work
- [x] status: completed | owner: root | file scope: control docs/plan plus any supporting control code | deliverable: per-message render cache closure and durable docs updates | verification: doc review, `dotnet build OpenCodeAvalonia.sln`, and `dotnet test OpenCodeAvalonia.sln --no-build` | blocker: none | done-when: performance posture is honest in code and docs

## Done When
- transcript updates are no longer driven by full collection rebuilds on every session change
- `OpenCodeSessionChangeKind` materially affects control update behavior
- approval/question host-facing events are edge-triggered rather than repeated on every refresh of the same request
- transcript rendering is bounded enough for the historical pass, but true virtualization is no longer claimed as current implementation truth
- targeted long-session and compaction-aware control tests exist and pass
- docs and the active forward plan reflect the new transcript-performance truth
