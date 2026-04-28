# Compaction Collapse Summary UI Plan

Date: 2026-04-26

## Supersession Note
This plan records the pre-`/turns` local deterministic compaction-collapse implementation. Current built-in runtime projection should prefer authoritative route facts when `SupportsAuthoritativeWorkBoundaries` is capability-proven through the custom sidecar.

Direct route-backed compaction snapshot export/import proof remains incomplete and is tracked in `plans/2026-04-28-post-route-boundary-gap-check-plan.md`.

## Status
- Status: implemented locally on `ai/compaction-collapse-summary-plan`; deterministic non-overflow compaction collapse now lands through normalized runtime facts, expandable `Working` rows, expandable `Compacted - <summary preview>` rows, snapshot facts, docs, and tests.
- Owner: current OpenCodeAvalonia task thread.
- Branch: `ai/compaction-collapse-summary-plan`.
- Worktree: `C:\Users\operator\source\repos\worktrees\OpenCodeAvalonia-compaction-collapse-summary-plan`.
- Deliverable: deterministic compaction-bearing transcript collapse with expandable `Working` rows, expandable `Compacted - <summary preview>` rows, safe upstream/runtime metadata, snapshot preservation, docs, and tests.
- Validation target: focused core/runtime/control tests, `dotnet build OpenCodeAvalonia.sln`, `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`, and relevant slow risk groups from `docs/playbooks/test-selection.md`.

## Implementation Result
- Core now exposes `OpenCodeTranscriptCompactionCollapse`, summary-message metadata, text-part synthetic/compaction metadata, and snapshot-preserved work-boundary facts without exposing raw upstream JSON.
- Runtime now parses upstream assistant `summary`, text-part `synthetic`, `metadata.compaction_continue`, and `metadata.compaction_replay` facts. It builds compaction-bearing work boundaries only when the compaction marker, summary message, continuation/replay prompt metadata, hidden spans, and final output are deterministic inside the submitted prompt segment.
- The control now projects complete compaction boundaries as prompt, optional expandable `Working`, expandable `Compacted - <summary preview>`, optional expandable `Working`, and final output. Missing or ambiguous facts, disabled compaction markers, or incomplete boundaries preserve raw transcript visibility.
- `Working` and compaction-summary expansion state uses the existing transcript presentation-state snapshot channel with stable namespaced keys.
- No upstream source edit was committed in this slice. The runtime supports replay metadata if the upstream message stream supplies `metadata.compaction_replay`; unmarked overflow replay prompts remain raw transcript fallback rather than being hidden by heuristics.

## Validation Result
- Latest `origin/dev` was merged into `ai/compaction-collapse-summary-plan` without pushing; the only conflict was `docs/architecture/current-state.md`, resolved by preserving implemented compaction-collapse truth plus incoming verticality and `/new` correction notes.
- `dotnet build OpenCodeAvalonia.sln` passed after the merge.
- Focused core/runtime/control compaction tests passed.
- `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "SupportedRidMatrixAssetsAreReachable"` passed after the network-smoke classification fix.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` passed after the merge and fix.
- `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "Risk=TranscriptRendering|Risk=TranscriptScroll|Risk=ControlRichSurface"` passed after the merge and fix.
- The validation nuance was that `SupportedRidMatrixAssetsAreReachable` performed live upstream asset checks in the fast suite and repeatedly received HTTP `BadGateway`. It is now tagged `Speed=Slow`/`Risk=RuntimeSidecar`, and transient endpoint statuses are treated as inconclusive rather than matrix failures so remote asset outages do not fail normal fast validation.

## Locked User Intent
- Treat compaction collapse summary UI as its own end-to-end work unit, not as incidental density polish inside another plan.
- The default professional transcript shape after an automatic compaction inside a prompt turn should be `prompt`, expandable `Working`, expandable `Compacted - <summary preview>`, expandable `Working`, and final output.
- `Compacted` rows must use real summary content when available, not generic marker text pretending to be a summary.
- Synthetic compaction prompts, synthetic continue prompts, replay prompts, summary assistant messages, and intermediate operational messages may be hidden only when deterministic metadata proves they are implementation details represented by the collapsed row or summary row.
- If facts are incomplete or ambiguous, preserve raw transcript visibility instead of guessing.
- The implementation may add a small upstream OpenCode metadata seam if existing upstream facts are insufficient to hide replay or continue implementation prompts deterministically.
- `Working` rows should become expandable in this unit, not remain dead one-line placeholders.
- Old or restored sessions should preserve and reopen the collapsed compaction summary layout when deterministic metadata was captured; pre-existing snapshots or imported histories that lack required metadata must render raw transcript safely.
- The result must stay control-first and reusable: no host shell, editor, browser, or file-viewer expansion.

## Investigation Summary
- Current OpenCodeAvalonia implements deterministic non-compaction work-boundary collapse only for live built-in prompt submissions. It inserts a compact `Working` row only when at least one real intermediate message is hidden.
- Current control projection explicitly excludes boundaries with `CompactionBoundaryMessageIds`, so compaction-bearing work remains raw.
- Current compaction marker rows are compact and density-aligned, but they use generic text such as `Compacted - context overflow` or `Compacted - earlier transcript content summarized`, not an actual summary preview.
- Current `OpenCodeTranscriptWorkBoundary` has start, intermediate, compaction-boundary ids, final output id, and status, but no summary message id, summary text, synthetic prompt ids, replay prompt ids, or expandable hidden-message groups.
- Current runtime parser keeps assistant `parentID` and `finish`, but it does not preserve upstream assistant `summary`, text-part `synthetic`, or text-part metadata such as `compaction_continue`.
- Current presentation-state export/import is already generic enough to store detail expansion keys, but it is only populated from tool detail expansion states today.
- Current snapshots store messages and transcript presentation state, but not submitted prompt ids, work boundaries, or compaction-collapse facts. Import clears work boundaries, so restored sessions cannot currently reopen collapsed work spans.

## Upstream Source Of Truth
- Upstream compaction user messages are created in `upstream/opencode/packages/opencode/src/session/compaction.ts`; `SessionCompaction.create` creates a user message with a `compaction` part.
- Upstream `CompactionPart` contains `auto`, optional `overflow`, and optional `tail_start_id` in `upstream/opencode/packages/opencode/src/session/message-v2.ts` and generated SDK types.
- Upstream compaction processing creates an assistant summary message with `summary: true`, `parentID` pointing to the compaction user message, and text parts containing the summary.
- Upstream non-overflow auto-continue creates a synthetic text part with `synthetic: true` and `metadata.compaction_continue: true`.
- Upstream overflow replay creates a new user message from the prior real user message, but current source does not clearly mark that replay as a compaction implementation prompt. This is the main reason an upstream metadata seam may be needed for perfect hiding.
- Upstream `session.compacted` events carry only `sessionID`, so they are useful as refresh triggers but not sufficient by themselves as summary-bearing boundary facts.
- Upstream TUI/app code renders compaction as a divider, but the reusable Avalonia control must use normalized runtime/control contracts rather than copying app-shell presentation code.

## Blocking Issues To Resolve
- Add deterministic compaction-collapse facts. `CompactionBoundaryMessageIds` alone is insufficient because it does not describe the summary, hidden ranges, or final-output linkage.
- Preserve upstream summary and synthetic metadata in normalized contracts. Without assistant `summary: true` and text-part synthetic/metadata flags, the runtime cannot distinguish a summary or synthetic continuation from user-visible content.
- Represent overflow replay safely. If upstream replay prompts remain unmarked, the control must not hide them by text matching or role-order heuristics.
- Split one prompt turn around compaction. A final assistant output after auto-continue may be parented to a synthetic continue or replay prompt, not the original user prompt, so parentID-only boundary logic is not enough for compaction-bearing turns.
- Make `Working` rows expandable. The current synthetic `Working` message has no detail model and no expansion state.
- Make `Compacted` rows expandable. Current compaction view items carry display text and recall reference only, not summary preview/full summary/expansion state.
- Preserve old/restored-session behavior. Snapshot schema must avoid breaking persisted v1 snapshots while allowing new snapshots to preserve deterministic collapse facts and expansion states.
- Keep feature toggles safe. If compaction markers are disabled or summary facts are hidden by configuration, the control must not hide the raw summary/final content behind a disabled row.
- Maintain recent regression invariants: no `Working` row when no source message is hidden, no later prompt output hidden by broad metadata, and no static transcript guessing.

## Implementation Plan

### Work Package 1: Upstream Metadata Seam
Status: partially closed by normalized replay-metadata support; no upstream source edit was required for the implemented deterministic non-overflow path, and unmarked overflow replay remains safe raw fallback.

Scope:
- Inspect the overflow replay path during implementation with tests against the current upstream source.
- If replay prompts are not deterministically identifiable from existing upstream messages, add a minimal generic metadata marker in `upstream/opencode` when `SessionCompaction.process` creates replay prompts.
- Preferred marker shape: keep replay content semantically available to the model, but mark replay text parts as compaction replay implementation details with stable metadata such as `compaction_replay: true` and source message id; use `synthetic: true` only if implementation testing proves it does not break upstream loop/provider behavior.
- Preserve existing `metadata.compaction_continue` behavior for non-overflow synthetic continue prompts.
- Commit any upstream source edit first inside the task worktree submodule, then commit the parent repo gitlink and plan/docs updates.

Validation:
- Upstream or parent runtime tests prove overflow replay prompts carry deterministic metadata without changing compaction behavior.
- Parent merge/push later must verify any new upstream commit is reachable from the configured submodule remote before publishing the parent gitlink.

### Work Package 2: Core Contract Model
Status: implemented.

Scope:
- Extend normalized metadata so `OpenCodeMessageMetadata` can expose whether an assistant message is an upstream summary message.
- Extend normalized text parts, or add a small normalized part metadata model, so runtime can preserve `synthetic` and safe compaction metadata needed for UI decisions.
- Add a deterministic compaction-collapse model. The likely shape is a new `OpenCodeTranscriptCompactionBoundary` or a richer nested value on `OpenCodeTranscriptWorkBoundary` carrying marker id, compaction user message id, summary assistant message id, summary preview, full summary, hidden message ids before compaction, hidden message ids after compaction, synthetic continue/replay message ids, final output id, recall reference, and completeness status.
- Keep existing host-facing contracts narrow. Expose normalized facts, not raw upstream JSON.
- Ensure JSON serialization covers new contract fields.

Validation:
- Core tests cover serialization for summary metadata, synthetic text metadata, compaction-collapse facts, preview/full-summary fields, hidden-message ids, and v1 snapshot fallback if schema changes.

### Work Package 3: Runtime Boundary Builder
Status: implemented for deterministic metadata-bearing compaction turns; unmarked overflow replay remains raw fallback.

Scope:
- Parse upstream assistant `summary` into normalized metadata.
- Parse text-part `synthetic` and selected safe metadata keys such as `compaction_continue` and `compaction_replay`.
- Rework boundary construction to identify compaction-bearing turns from deterministic message facts inside a prompt segment, not from static role order.
- For live submitted prompt turns, split hidden operational content into pre-compaction and post-compaction spans around the compaction marker and summary assistant message.
- For attached existing sessions and restored sessions with persisted facts, reconstruct compaction-collapse boundaries only when summary/synthetic/replay/final-output facts are complete.
- Preserve raw transcript if summary text is absent, compaction marker is ambiguous, final output is absent, pending approval/question content would be hidden, metadata crosses into a later prompt segment, or feature toggles would hide the only representation of content.
- Keep non-compaction boundary behavior and recent regression fixes intact.

Validation:
- Runtime positive tests cover non-overflow auto compaction: original prompt, pre-compaction operational messages, compaction user marker, summary assistant, synthetic continue prompt, post-compaction operational messages, final assistant output.
- Runtime positive tests cover overflow replay only after deterministic replay metadata exists.
- Runtime negative tests cover missing summary, ambiguous compaction marker, missing final output, non-ready state, later prompt crossing, unsupported metadata, and restored/imported content lacking deterministic facts.

### Work Package 4: Snapshot Preservation
Status: implemented.

Scope:
- Persist enough deterministic collapse facts for old/restored sessions to reopen the same compaction summary layout after export/import or autosave restore.
- Bump snapshot schema only if needed, and support v1 snapshots by importing them with empty collapse facts and raw transcript fallback.
- Persist detail expansion state for `Working` and `Compacted` rows through the existing `OpenCodeTranscriptPresentationState` shape, using stable namespaced keys.
- Ensure pre-existing snapshots without the new metadata remain usable and do not silently hide content.

Validation:
- Snapshot round-trip tests prove compaction-collapse facts and `Working`/`Compacted` expansion state survive export/import.
- Backward-compatibility tests prove v1 snapshots import as raw transcript with clear notices or safe defaults.

### Work Package 5: Control Projection And View Models
Status: implemented.

Scope:
- Replace the current compaction-exclusion in `ProjectMessagesForWorkBoundaries` with a deterministic compaction-aware projection path.
- Project the default shape as one prompt group, an expandable `Working` row for pre-compaction hidden content, an expandable `Compacted - <summary preview>` row, an expandable `Working` row for post-compaction hidden content, and final assistant output.
- Do not create `Working` rows for empty hidden spans.
- Do not hide final output, pending approvals, pending questions, user-authored follow-up prompts, or any content not represented by deterministic collapse facts.
- Add view models for expandable `Working` spans and expandable compaction summary separators.
- Keep compaction recall as a separate optional read-only action. Recall loads archived transcript range inspection; it is not the default summary expansion mechanism.
- Keep display density aligned with the existing tight transcript work: one-line collapsed rows, transparent passive chrome, subtle hover/focus, tight detail bubble when expanded.

Validation:
- Control tests assert exact visible order for the target shape.
- Control tests assert expanding `Compacted` reveals the full summary.
- Control tests assert expanding `Working` reveals hidden operational messages in normalized order.
- Control tests assert missing facts preserve raw content.
- Control tests assert feature-toggle-disabled compaction markers preserve raw summary/final visibility.
- Control tests assert pending approval/question content remains visible.
- Control tests assert later assistant output cannot be swallowed by earlier compaction metadata.

### Work Package 6: XAML And Interaction Polish
Status: implemented.

Scope:
- Render `Working` and `Compacted` as compact full-width row toggles with keyboard and pointer support.
- Use `Compacted - <summary preview>` as the collapsed label and a tight bordered detail area for full summary on expansion.
- Use a tight detail area for expanded `Working` content that clearly reads as operational transcript detail, not a new top-level message card stack.
- Keep row hit targets horizontally forgiving while staying visually close to one text line vertically.
- Add automation names for row toggles and expanded detail regions.
- Preserve scroll anchoring behavior when either row expands or collapses.

Validation:
- UI/control tests cover pointer and keyboard toggles where existing test infrastructure makes this practical.
- `Risk=TranscriptScroll` slow tests run if expansion height or anchor logic changes.

### Work Package 7: Docs And Status Reconciliation
Status: implemented.

Scope:
- Update `docs/reference/control-contract.md` from deferred language to implemented behavior after code lands.
- Update `docs/architecture/current-state.md` and `docs/architecture/repo-map.md` with the final implementation truth.
- Update `AGENTS.md` if this plan becomes complete or if the active implementation authority moves.
- Keep product boundary docs aligned: this remains reusable-control presentation over normalized runtime facts, not host shell behavior and not raw upstream TUI porting.

Validation:
- Docs review confirms no stale claims remain that compaction-bearing collapse is still blocked once implementation lands.

## Test Matrix
- Core targeted tests: new metadata models, compaction-collapse facts, JSON/snapshot serialization, and v1 snapshot fallback.
- Runtime targeted tests: prompt message ids, boundary segment scoping, non-compaction collapse regression, compaction summary positive cases, replay metadata positive case, and incomplete-facts fallback cases.
- Controls targeted tests: current collapse projection tests, new compaction split/summary/working expansion tests, toggle fallback tests, recall separation tests, and snapshot expansion round-trip tests.
- Build: `dotnet build OpenCodeAvalonia.sln`.
- Fast suite: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`.
- Slow risk groups: `Risk=TranscriptRendering`, `Risk=TranscriptScroll`, and `Risk=ControlRichSurface` when touched by implementation.
- Full suite: run if snapshot schema or broad transcript projection changes create non-local risk.

## Non-Goals
- Do not copy upstream app/TUI components or presentation logic.
- Do not infer collapse from static transcript role order, timestamps, adjacency, or text equality.
- Do not hide user-authored prompts, final output, approvals, questions, or ambiguous messages.
- Do not replace compaction recall; keep it as optional read-only archived-range inspection.
- Do not turn this into global density mode, broad typography redesign, or whole-control chrome compression.

## Open Implementation Notes
- Existing upstream messages appear sufficient for non-overflow auto compaction because the summary assistant is marked `summary: true` and the continue prompt is a synthetic text part with `metadata.compaction_continue`.
- Overflow replay appears to be the only likely upstream-data blocker; user approval for a minimal upstream seam is already recorded in this plan.
- Existing v1 snapshots cannot magically gain missing summary/synthetic metadata. They should import safely and render raw transcript unless deterministic facts are present after migration or server refresh.
- The first implementation should prefer correctness and explicit raw fallback over a visually clever collapse that could hide real content.
