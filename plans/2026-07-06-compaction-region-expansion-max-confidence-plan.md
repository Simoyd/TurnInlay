# Compaction Region Expansion Max-Confidence Plan

## Status

- Phase: root-merged-validated-with-live-route-caveat
- Last updated: 2026-07-13
- Current confidence: high on root cause, implementation route, and product semantics after human decision.
- Next action: add a selected-binary `Risk=RuntimeSidecar` compacted-range scenario if route-specific artifact proof is required before integration; otherwise the merged implementation is locally committed with the caveat recorded.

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

1. **Apply chosen carry-forward semantic.** Later archive expansion should use bounded intervals and may include the immediately previous compaction's summary/replay-prompt continuity rows. It must not include raw earlier transcript context.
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
- Human-selected archive semantic: bounded interval plus immediate continuity. Later archives may retain the immediately previous compaction's summary/replay/fallback prompt as continuity, while excluding raw prior intervals.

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

- None remaining.
- Resolved on 2026-07-06: use bounded interval plus immediate semantic continuity. Later archives may begin with the immediately previous compaction's summary/replay/fallback prompt as continuity, but must not include raw earlier transcript context.

## Gaps, Concerns, And Blockers

- No remaining human-decision blocker.
- The current reference docs already say each non-latest compaction's real summary and replay/fallback prompt are carried into the following archive. Implementation should preserve that immediate-continuity wording while clarifying that raw earlier intervals must not leak into later archive details.
- The sidecar recall route currently exposes a cumulative head. Per-compaction recall may require extra range-bound metadata if it cannot be derived safely from existing messages.
- Existing tests encode carry-forward behavior and need intentional updates rather than assertion-only additions.
- Review lanes could not initialize the active worktree's upstream submodule under read-only rules. Implementation should inspect/edit initialized upstream source only in its write-mode task worktree.
- Bun was reported unavailable in the environment by one review lane. If upstream TypeScript route tests are required later, validation may be blocked unless Bun or an approved validation environment is available.

## Acceptance Criteria

- With three compactions, expanding only the third/latest compacted row reveals the third bounded interval plus the immediately previous summary/replay/fallback prompt continuity rows, and does not reveal first/second raw archived context.
- Expanding one compaction row keeps other compaction rows collapsed and separate.
- Fallback recall for the third row requests and applies only the third row's marker/tail/source identity.
- Runtime/custom-sidecar recall returns row-local message IDs for the requested compaction.
- Docs accurately describe the final local archive and fallback recall semantics.
- Tests prove only the allowed immediate continuity rows are present in later archive details and raw prior context is absent.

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

- Stop after this plan and review synthesis. A later explicit implementation prompt should use the repo task-worktree flow, implement bounded interval plus immediate-continuity semantics, update docs/tests, validate, and commit.

## Lifecycle Ledger

- [x] 2026-07-06: User reported cumulative latest compaction expansion and requested multi-agent deep dive without implementation.
- [x] 2026-07-06: Read-only investigation found prefix-based Controls local archive construction and cumulative custom-sidecar recall route.
- [x] 2026-07-06: User clarified sidecar route classification question; read-only check showed compacted-range route was added by `ec3a472df Port Avalonia sidecar seams to v1.16.2`.
- [x] 2026-07-06: User requested max-confidence plan.
- [x] 2026-07-06: Created initial max-confidence plan artifact in task worktree `ai/compaction-region-plan`.
- [x] 2026-07-06: Completed five read-only max-confidence review lanes and synthesized findings.
- [x] 2026-07-06: Resolved carry-forward human decision: bounded interval plus immediate continuity.
- [x] 2026-07-06: Freeze plan for later implementation.
- [x] 2026-07-06: Implemented Controls bounded archive interval projection so later archive details begin at their own work boundary, non-latest rows own their hidden raw post/final messages, and only the immediately previous summary/replay/fallback prompt is carried forward as continuity.
- [x] 2026-07-06: Implemented runtime recall identity fail-closed behavior and control-side mismatch rejection for returned marker/tail/source row references.
- [x] 2026-07-06: Updated the custom sidecar `/session/{sessionID}/compacted_range` source route to treat `marker`/`message_id` as compaction message identity and return row-local messages plus immediate previous continuity instead of a cumulative prefix.
- [x] 2026-07-06: Added focused Controls, Runtime fake-server, and upstream source route regression coverage for repeated compactions, marker-specific recall, and mismatched/omitted recall identity.
- [x] 2026-07-06: Focused Controls validation passed: `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~TranscriptProjectsRepeatedRouteBackedCompactionsAsSeparateArchiveRows|FullyQualifiedName~CompactionSummaryRejectsFallbackRecallForDifferentRowReference" -m:1` passed 2/2.
- [x] 2026-07-06: Focused Runtime validation passed: `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~RuntimeRecallsCompactedRangeAndExecutesActionsThroughRoutes|FullyQualifiedName~RuntimeCompactedRangeRecallUsesRequestedMarkerSpecificPayload|FullyQualifiedName~RuntimeCompactedRangeRecallRejectsMismatchedReferenceEcho|FullyQualifiedName~RuntimeCompactedRangeRecallRequiresReferenceEchoForRequestedIdentity" -m:1` passed 4/4.
- [x] 2026-07-06: Fast suite validation passed: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` passed Core 16, Runtime 616, Controls 469, DebugHost 84, ZellijSampleHost 318, LspBroker 13.
- [x] 2026-07-06: Transcript scroll risk validation passed: `dotnet test OpenCodeAvalonia.sln --filter "Risk=TranscriptScroll" -m:1` passed Controls 18/18; other test assemblies reported no matching tests.
- [x] 2026-07-06: Diff hygiene passed: `git diff --check -- . ':!upstream/opencode' && git -C upstream/opencode diff --check`; conflict-marker scan had one known false positive from a Markdown Setext heading fixture in `OpenCodeMarkdownRendererTests.cs`.
- [x] 2026-07-06: Review-fix lane changed the custom sidecar compacted-range route to fail closed with an empty incomplete response when the marker is not a compaction part or no complete derived compaction turn is available, so marker-present/no-turn cases no longer fall through to `slice(0, markerIndex)`.
- [x] 2026-07-06: Review-fix lane changed sidecar compacted-range continuity to return only the previous compaction summary and replay prompt IDs; raw synthetic `compaction_continue` prompt IDs remain turn machinery and are excluded from compacted-range recall continuity.
- [x] 2026-07-06: Review-fix lane added upstream source-route tests for marker-present fail-closed behavior and synthetic-continuity exclusion, and updated current-state wording so row-local route source changes are described as pending local upstream work until durable gitlink/artifact proof exists.
- [x] 2026-07-06: Review-fix validation attempt remained blocked: `/home/operator/.bun/bin/bun test test/server/session-messages.test.ts --filter "compacted range"` failed before test execution with `preload not found "@opentui/solid/preload"`; diff whitespace checks passed.
- [x] 2026-07-06: Pushed upstream sidecar source commit `2d657c4b54276b3909d6106d3ef2e6767659b006` to `Simoyd/opencode` branch `ai/compaction-region-range` with the row-local/fail-closed compacted-range route changes.
- [x] 2026-07-06: Updated parent gitlink, `OpenCodeRuntimeSidecarResolver.ExpectedForkSourceCommit`, SidecarEnsure's expected fork source commit, current sidecar truth docs, and this plan to the reachable upstream commit `2d657c4b54276b3909d6106d3ef2e6767659b006`.
- [x] 2026-07-06: Created parent local commit `39aca3a` (`fix: make compaction recall row-local`) recording the Controls/Runtime/docs/tests changes plus parent `upstream/opencode` gitlink to pushed upstream commit `2d657c4b54276b3909d6106d3ef2e6767659b006`.
- [x] 2026-07-06: Post-commit sidecar gitlink guard passed: `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --no-restore --filter "FullyQualifiedName~SidecarGitlinkMatchesResolverExpectedCommit" -m:1` passed 1/1.
- [x] 2026-07-06: Post-commit fast suite passed: `dotnet test OpenCodeAvalonia.sln --no-restore --filter "Speed!=Slow" -m:1` passed Core 16, Runtime 616, Controls 469, DebugHost 84, ZellijSampleHost 318, LspBroker 13.
- [x] 2026-07-06: Post-commit sidecar-aware proof reached upstream commit `2d657c4b54276b3909d6106d3ef2e6767659b006` but remained blocked: `bash scripts/run-slow-tests-with-sidecar.sh --filter "Risk=RuntimeSidecar"` failed during DebugHost sidecar provisioning because `/home/operator/.bun/bin/bun install --frozen-lockfile --ignore-scripts` reported `lockfile had changes, but lockfile is frozen`.
- [x] 2026-07-06: Post-commit upstream source test remained blocked: `/home/operator/.bun/bin/bun test --timeout 30000 test/server/session-messages.test.ts --filter "compacted range"` failed before test execution with `preload not found "@opentui/solid/preload"`.
- [x] 2026-07-13: Merged protected-root `dev` commit `474eb7e39236648008096b8181cd01831fa1eb04` into the task branch, preserving root changes and the compaction implementation through targeted conflict resolution.
- [x] 2026-07-13: Merged root upstream commit `41d309a55549038fe99669670735ffda34584d79` into `ai/compaction-region-range`, producing and pushing combined upstream commit `7a57a52fdb6d6f85cd56032daf03fadecfed1bdb` with both row-local compacted-range recall and the root frozen-lock/GPT-5.6/workflow lineage.
- [x] 2026-07-13: Resolved the parent gitlink, runtime resolver pin, SidecarEnsure source pin, current-state doc, and version-lock decision to combined upstream commit `7a57a52fdb6d6f85cd56032daf03fadecfed1bdb`; fresh combined-source validation remains pending until the parent merge commit exists.
- [x] 2026-07-13: Created parent merge commit `20648d5` (`Merge protected root dev into compaction region branch`) with protected-root `474eb7e` and task `f1dca0b` ancestry plus combined upstream gitlink `7a57a52fdb6d6f85cd56032daf03fadecfed1bdb`.
- [x] 2026-07-13: Focused SidecarEnsure validation passed 324/325 with one Windows-only skip; focused compaction/control validation passed 2/2 and runtime/gitlink validation passed 5/5.
- [x] 2026-07-13: Forced exact-selected-source `linux-x64` sidecar build passed after prepending the existing `/home/operator/.bun/bin` to the non-interactive shell `PATH`; the initial no-PATH attempt was an environment blocker and did not mutate the candidate.
- [x] 2026-07-13: The first fast-suite run with `--no-restore` failed because newly merged DiagnosticsSupport package assets were stale; exact DebugHost 84/84 and Zellij SampleHost 323/323 reruns passed after normal restore, then the canonical fast suite passed Core 18, Runtime 1,095 with four Windows-only skips, Controls 491, DebugHost 84, Zellij SampleHost 323, and LspBroker 13.
- [x] 2026-07-13: Sidecar-aware `Risk=TranscriptScroll` passed Controls 18/18 and `Risk=RuntimeSidecar` passed Runtime 53/53 against the combined selected artifact.
- [x] 2026-07-13: Coverage audit confirmed the live sidecar risk group does not currently call `/session/{sessionID}/compacted_range`; route-specific selected-binary third-compaction row-local behavior remains unclaimed despite selected artifact and generic live risk proof passing.

## Manual Blocker And Bypass Ledger

- Current-RID selected artifact build and generic `Risk=RuntimeSidecar` proof passed for combined commit `7a57a52fdb6d6f85cd56032daf03fadecfed1bdb`. Route-specific live selected-binary compacted-range behavior remains unproven because the risk group has no matching live test; source and fake-server tests are not runtime artifact proof.
- Direct upstream source-route test execution was not rerun in the source checkout because dependencies were not installed there; the approved selected-source build uses a disposable exact-gitlink workspace. The selected artifact build passed, but direct Bun source tests remain supplemental rather than artifact proof.
- Submodule durability blocker is resolved for local parent handoff: combined upstream commit `7a57a52fdb6d6f85cd56032daf03fadecfed1bdb` is pushed to branch `ai/compaction-region-range`. Parent integration/push still requires normal submodule reachability and artifact-proof gates.
- No bypass currently accepted.
- Manual UI validation is not required for this non-visual implementation; no UI launch is authorized in this lane.
