# Compaction Region Expansion Max-Confidence Plan

## Status

- Phase: reviewed / pending human semantics decision
- Last updated: 2026-07-06
- Current confidence: high on root cause and implementation route; medium on exact prior-summary carry-forward semantics until the human decision below is resolved.
- Next action: resolve the carry-forward decision, then use a separate implementation prompt to make the region-local Controls/Runtime/custom-sidecar changes.

## Goal

Make expansion of a compacted transcript row region-local. If a session has multiple compactions, expanding the latest/third compaction must not reveal all prior context from the start of the session. Each top-level `Compacted - <summary>` row should remain separately meaningful.

## Scope

- Controls transcript projection and expandable archive detail construction under `src/OpenCodeAvalonia.Controls`.
- Runtime contract/parsing and row-local compaction recall flow under `src/OpenCodeAvalonia.Core` and `src/OpenCodeAvalonia.Runtime`.
- Custom OpenCodeAvalonia sidecar HTTP API seam under `upstream/opencode/packages/opencode/src/server/routes/instance/httpapi` where needed for `/session/{sessionID}/compacted_range`.
- Regression tests under `tests/OpenCodeAvalonia.Controls.Tests` and `tests/OpenCodeAvalonia.Runtime.Tests`; sidecar route tests if repo-local upstream tests are necessary.
- Documentation updates to current compaction projection/recall references and this plan.

## Out Of Scope

- Implementing any fix during this planning task.
- Changing upstream's core compaction selection algorithm unless review proves the custom recall seam cannot satisfy the product behavior without it.
- UI redesign, new visible chrome, iconography, or layout-affecting affordances.
- Official sidecar support, dynamic sidecar negotiation, multi-RID sidecar claims, provider/account UX, or release readiness claims.

## Authority Inputs

- User report: after three compactions, expanding only the latest compacted row appears to show everything from the start of context; desired behavior is that the latest row contains only the third compaction's region.
- Prior read-only investigation: Controls local archive construction scans from transcript start to the current compaction marker; custom sidecar recall returns `messages.slice(0, tailStartIndex)` / marker fallback.
- `AGENTS.md`: custom-sidecar-only, control-first product boundary, current-RID sidecar posture, worktree and plan/ledger rules.
- `docs/reference/transcript-projection.md`: current compaction projection and recall behavior, including separate route-backed rows and local archive primary / runtime recall secondary model.
- `plans/README.md`: dated plan requirements and historical compaction-plan routing.

## Current Plan

1. **Resolve the carry-forward semantic.** The implementation must choose whether later archive expansion may include the immediately previous compaction's summary/replay-prompt continuity rows. The recommended default is strict row-local expansion, but current docs/tests intentionally encode carry-forward.
2. **Define one shared bounded interval rule.** Controls should not have separate hidden-id and archive-detail range logic. The same bounded compaction interval model must decide which raw messages are hidden and which archive owns them, so no message is both hidden from top level and absent from every archive.
3. **Fix Controls local archive detail first.** Replace prefix-based local archive construction in `OpenCodeControlViewModel.Projection.cs` with bounded region construction for the target compaction. The first archive may own the initial prefix; later archives must not re-own raw messages from earlier compaction intervals.
4. **Fix custom sidecar recall semantics.** Update the OpenCodeAvalonia-added `/compacted_range` seam so fallback recall returns the row-local range for the requested compaction, not the full cumulative head. Prefer deriving the range from existing persisted facts (`compactionMessageID`, `summaryMessageID`, `tail_start_id`, prior compaction/tail facts, and parent relationships); add narrow custom metadata only if derivation is unsafe.
5. **Align runtime/core identity and safety.** Keep recall references distinct per row (`marker`, `tail_start_id`, `source/message id`). Normalize that sidecar `marker` means compaction message id, not compaction part id. Reject or ignore fallback recall responses whose returned identity conflicts with the requested summary row, and avoid parser fallback that makes an omitted echo look verified.
6. **Add regression coverage.** Add tests for three compactions where only the third row is expanded; marker/tail/source identity on fallback recall; route-specific compacted-range query behavior; mismatched recall response rejection; and sidecar/custom-route returned message IDs for latest compaction.
7. **Update references/docs.** Update `docs/reference/transcript-projection.md`, `docs/reference/control-contract.md`, `docs/architecture/current-state.md`, and `plans/README.md` if implementation changes current projection/recall truth or plan routing.

## Defaults And Decisions Made

- Default product behavior: row expansion is region-local, not cumulative from session start.
- Default sidecar classification: `/session/{sessionID}/compacted_range` is an OpenCodeAvalonia custom sidecar seam added for Avalonia integration; changing its behavior is preferred over changing upstream core compaction selection.
- Default recall source hierarchy remains: local archive detail is primary; runtime recall remains row-local secondary only when no safe local archive detail is available.
- Default implementation boundary: no sample-host-only workaround; fix reusable Controls/Runtime/custom-sidecar seams.
- Default API posture: keep `OpenCodeCompactionRangeReference` shape unless implementation proves it insufficient; use its existing marker/tail/source fields for identity.
- Default sidecar protocol posture: preserve custom-sidecar-only/version-locked behavior; do not add official/ambient sidecar compatibility fallbacks.
- Default validation posture: source-only or fake-server proof is insufficient for a changed custom sidecar route; the selected current-RID custom sidecar artifact must be proven or the blocker/bypass recorded.

## Synthesized Review Findings

- Review lanes used:
  - Product semantics/docs: `session-id-0323`
  - Controls projection: `session-id-0322`
  - Runtime/custom sidecar: `session-id-0321`
  - API/compatibility/fail-closed behavior: `session-id-0320`
  - Validation/test coverage: `session-id-0319`
- All lanes agreed the current local Controls behavior is prefix-based and must become bounded/interval-local. `CreateCompactedTranscriptMessages` scans from transcript start to the target compaction; `GetHiddenMessageIds` also prefix-hides messages before the compaction marker.
- All lanes agreed sidecar fallback recall currently returns a cumulative prefix and must become row-local if `/compacted_range` is changed as part of the fix.
- Multiple lanes found that current docs and tests intentionally preserve immediate previous summary/replay-prompt carry-forward into the following archive; this is the only material product-semantics ambiguity.
- Controls implementation should update hidden-id and local-detail logic together; changing only archive detail risks hiding messages from top level without placing them in any archive.
- Runtime/control recall identity needs fail-closed handling. `OpenCodeTranscriptDetailViewItems.ApplyFallbackRecall` currently applies returned messages without comparing the returned range reference to the clicked row, and runtime parsing currently substitutes requested reference values when response fields are absent.
- The sidecar protocol must treat `marker` consistently as the compaction message id for the custom route. Raw compaction part ids should not be confused with route marker ids.
- Existing fake tests are too query-insensitive and payload-insensitive to catch this bug.

## Human Decisions

- **Decision needed before implementation: choose archive carry-forward semantics.**
  - **Recommended default:** strict row-local expansion. The third archive expansion should not contain prior compaction raw messages, prior final outputs, prior prompts, prior carried summaries, or prior replay/fallback prompt rows. This best matches the user's wording that expanding the third compaction should contain only third-compaction content.
  - **Alternative:** bounded interval with immediate semantic continuity. Later archives may still begin with the immediately previous compaction's summary/replay/fallback prompt as continuity, but must not include raw earlier transcript context. This preserves current docs/tests around carry-forward while fixing cumulative raw leakage.
  - **Why this needs a human decision:** current repo references and tests intentionally encode carry-forward, but the reported desired behavior sounds stricter. There is no purely technical winner.

## Gaps, Concerns, And Blockers

- The carry-forward decision blocks exact expected visible IDs/text in implementation tests.
- The current reference docs say each non-latest compaction's real summary and replay/fallback prompt are carried into the following archive. Implementation must update `docs/reference/transcript-projection.md`, `docs/reference/control-contract.md`, and `docs/architecture/current-state.md` if strict row-local expansion is chosen.
- The sidecar recall route currently exposes a cumulative head. Per-compaction recall may require extra range-bound metadata if it cannot be derived safely from existing messages.
- Existing tests encode carry-forward behavior and need intentional updates rather than assertion-only additions.
- Review lanes could not initialize the active worktree's upstream submodule under read-only rules. Implementation should inspect/edit initialized upstream source only in its write-mode task worktree.
- Bun was reported unavailable in the environment by one review lane. If upstream TypeScript route tests are required later, validation may be blocked unless Bun or an approved validation environment is available.

## Acceptance Criteria

- With three compactions, expanding only the third/latest compacted row reveals only the chosen third-row content and does not reveal first/second raw archived context.
- Expanding one compaction row keeps other compaction rows collapsed and separate.
- Fallback recall for the third row requests and applies only the third row's marker/tail/source identity.
- Runtime/custom-sidecar recall returns row-local message IDs for the requested compaction.
- Docs accurately describe the final local archive and fallback recall semantics.
- If strict row-local semantics are chosen, tests prove prior summary/replay/fallback prompt rows are absent from later archive details. If carry-forward semantics are chosen, tests prove only the allowed immediate continuity rows are present and raw prior context is absent.

## Validation Strategy

- Controls targeted tests for repeated route-backed compactions and row-local expansion.
- Controls fallback recall tests with per-reference fake responses and request log assertions.
- Controls mismatch tests proving returned recall references that conflict with the clicked row are rejected/ignored.
- Runtime tests for three authoritative compaction boundaries and query-specific compacted-range recall.
- Sidecar/custom-route tests if route behavior changes under `upstream/opencode/packages/opencode`.
- Runtime fake-server tests should capture full `PathAndQuery` and return marker-specific payloads instead of one canned response.
- Risk-targeted tests for compaction/projection/runtime sidecar areas as selected by implementation touch points, including `Risk=RuntimeSidecar` when the custom sidecar route changes and `Risk=TranscriptScroll` if expansion/anchor behavior is touched.
- Normal code implementation validation should include `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` unless explicitly blocked.
- For a changed custom sidecar route, run sidecar-aware proof via the repo-approved slow/sidecar route or record the exact artifact validation blocker; do not claim end-to-end runtime route truth from source-only/fake-server tests.
- Docs-only checks for the planning artifact in this task: `git diff --check`, conflict-marker scan, and changed-file diff review. Product tests are not applicable until implementation changes product/runtime/test code.

## Implementation Handoff

- Stop after this plan and review synthesis. A later explicit implementation prompt should use the repo task-worktree flow, resolve or apply the carry-forward decision, implement the chosen region-local semantics, update docs/tests, validate, and commit.

## Lifecycle Ledger

- [x] 2026-07-06: User reported cumulative latest compaction expansion and requested multi-agent deep dive without implementation.
- [x] 2026-07-06: Read-only investigation found prefix-based Controls local archive construction and cumulative custom-sidecar recall route.
- [x] 2026-07-06: User clarified sidecar route classification question; read-only check showed compacted-range route was added by `ec3a472df Port Avalonia sidecar seams to v1.16.2`.
- [x] 2026-07-06: User requested max-confidence plan.
- [x] 2026-07-06: Created initial max-confidence plan artifact in task worktree `ai/compaction-region-plan`.
- [x] 2026-07-06: Completed five read-only max-confidence review lanes and synthesized findings.
- [ ] 2026-07-06: Resolve carry-forward human decision.
- [ ] 2026-07-06: Freeze plan for later implementation.

## Manual Blocker And Bypass Ledger

- Manual blocker: carry-forward semantics need human decision before exact implementation/test expectations are final.
- No bypass currently accepted.
- Manual UI validation is not required for this planning task. It may be useful after implementation if visual transcript expansion behavior needs operator confirmation.
