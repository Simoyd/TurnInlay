# Virtualized Compaction Recall Gap Analysis Plan

Date: 2026-04-28

Status: gap analysis complete as a review artifact; this plan does not close the gaps it records.

Branch: `ai/virtualized-compaction-recall`

Worktree: `C:\Users\operator\source\repos\worktrees\OpenCodeAvalonia-virtualized-compaction-recall`

Base reviewed: latest `origin/dev`, integrated before review; branch was already up to date.

Branch commits reviewed:
- `7211d21 Implement virtualized compaction recall UI`
- `ba2fdfd Record compaction recall validation`

## Review Method

- Read `AGENTS.md`, `docs/playbooks/implementation-gap-check-skill.md`, `plans/README.md`, `docs/architecture/current-state.md`, `docs/reference/control-contract.md`, `docs/playbooks/test-selection.md`, `plans/2026-04-28-post-route-boundary-gap-check-plan.md`, and `plans/2026-04-28-virtualized-compaction-recall-plan.md`.
- Fetched `origin` and ran `git merge --no-edit origin/dev`; result was `Already up to date`.
- Reviewed branch delta with `git log --oneline origin/dev..HEAD` and `git diff --stat origin/dev...HEAD`.
- Dispatched six read-only review lanes: runtime seam, control UI, validation, docs truth, test coverage, and performance/artifact provenance.
- Verified the highest-risk findings directly in `OpenCodeControlViewModel.cs`, `OpenCodeControl.axaml.cs`, `OpenCodeControl.axaml`, and `OpenCodeControlTests.cs`.

## Current Completion Judgment

The current branch implements the main local-detail-first compaction recall UI shape, but it is not a 100% closed implementation. The highest-confidence completed pieces are dense reasoning disclosure, lazy local compacted detail realization, removal of the normal `Show compacted range` UI, local-detail expansion without backend recall, collapsed `Compaction` and display-only `Original prompt` projection, and a clean plain Debug sidecar build after Windows long paths were enabled.

The remaining gaps are concentrated in row-local fallback recall proof and a few likely behavior edges. The branch has strong local projection coverage, but it does not yet prove no-local-detail fallback hydration, error/empty/notice/retry states, stale async recall handling, multiple-row single-open behavior, slow transcript risk groups, or snapshot import/reprojection behavior.

## Major Remaining Gaps

### 1. Row-Local Fallback Recall Is Implemented But Not Adequately Proven

Status: under-proven.

Expected done state:
- Opening a `Compacted - <summary preview>` row with no safe local archived messages calls `IOpenCodeCompactionRecallSession`, hydrates only that expanded row, and never appends recalled messages to the top-level transcript.

Current evidence:
- Row-local fallback code exists in `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml.cs` through `TryStartCompactionFallbackRecall(...)` and `RecallCompactedRangeForRowAsync(...)`.
- Row-local state exists in `OpenCodeCompactionSummaryViewItem` through `BeginFallbackRecall(...)`, `ApplyFallbackRecall(...)`, `ApplyFallbackRecallFailure(...)`, loading, notice, empty, error, and retry properties.
- The existing control test `CompactionRecallAffordanceLoadsReadOnlyRange` still invokes `OnRecallCompactionClick`, which exercises the public append-style compatibility path rather than expansion-driven row-local fallback.

Missing proof:
- A focused controls test that expands a no-local `Compacted` row, waits for fake recall, asserts the recalled messages appear only inside that row, and asserts the top-level transcript collection did not gain recalled messages.

Why not complete:
- The implementation path exists, but the acceptance-critical path is not directly tested.

Next closure step:
- Add `TranscriptCompactedSummaryWithoutLocalMessagesUsesRowLocalFallbackRecallWithoutAppending` or equivalent, using a fake recall session and a no-local compaction summary row.

### 2. Fallback May Be Suppressed By Synthetic Local System Messages

Status: potential behavior gap.

Expected done state:
- Backend recall is used when there are no safe local archived transcript messages for a compacted row.

Current evidence:
- `CreateCompactedTranscriptMessages(...)` returns `GetCompactionSystemMessages(...)` when no compacted local content is found.
- `OpenCodeCompactionSummaryViewItem.HasLocalMessages` is true when `LocalMessages.Count > 0`.
- `ShouldRequestFallbackRecall` requires `!HasLocalMessages`.

Missing proof:
- A test that demonstrates a route fact with no safe archived local content actually reaches the fallback recall path instead of treating compaction marker, summary, synthetic prompt, or replay prompt messages as local archived detail.

Why not complete:
- The fallback trigger is keyed to any local messages, not specifically safe archived messages.

Next closure step:
- Distinguish safe archived local detail from system/event fallback detail, or add a test proving the current shape cannot suppress fallback in real no-local cases.

### 3. Fallback Error, Empty, Notice, Retry, And Stale-Result Paths Are Thinly Tested

Status: under-proven.

Expected done state:
- Unsupported sessions, route failures, empty successful ranges, incomplete ranges, runtime notices, retry, close-before-complete, and row-switch-before-complete all behave deterministically inside the expanded row.

Current evidence:
- UI and state properties exist in `OpenCodeCompactionSummaryViewItem` and `OpenCodeControl.axaml`.
- Generation guards in `ApplyFallbackRecall(...)`, `ApplyFallbackRecallFailure(...)`, and `ResetVolatileState(...)` should ignore stale results after close or switch.

Missing proof:
- Focused tests for failure/retry, unsupported session, empty recall, notice/partial recall, late result after close, and late result after opening another compacted row.

Why not complete:
- Code intent is present, but the async and failure paths are exactly where regressions are likely and are not proven.

Next closure step:
- Add fake-session tests using configurable failures and `TaskCompletionSource<OpenCodeCompactedTranscriptRange>` to prove retry and stale-result behavior.

### 4. Single-Open And Nested Reset Behavior Need Multi-Row Proof

Status: under-proven.

Expected done state:
- Only one `Compacted` row can be expanded at a time, and nested compacted details start collapsed on every open.

Current evidence:
- `SetCompactionSummaryExpansion(...)` closes other expanded summaries, resets volatile state, and removes persisted expansion for the target summary.
- `TranscriptProjectsCompactionBoundaryAsExpandableWorkingAndSummaryRows` proves one compacted row can expand and nested details can render.

Missing proof:
- A two-compaction test that opens row A, opens row B, and asserts row A closes and resets.
- A close/reopen test that proves nested `Working`, tool detail, fallback-loaded rows, and nested `Compaction` event state start collapsed/empty again.

Why not complete:
- Current tests exercise a single compacted row and do not prove the cross-row invariant.

Next closure step:
- Add `TranscriptAllowsOnlyOneCompactedSummaryExpandedAtATime` and `TranscriptCompactedNestedDetailsResetCollapsedAfterCloseAndReopen`.

### 5. Snapshot Export Is Covered, But Snapshot Import/Reprojection Remains Incomplete

Status: partially complete.

Expected done state:
- `Compacted` summary expansion, fallback-loaded internals, and `Compaction` event expansion do not persist across snapshot export/import, while route-backed compaction facts can reproject deterministically after restore.

Current evidence:
- `OpenCodeCompactionSummaryViewItem.PersistsExpansionState` and `OpenCodeCompactionEventViewItem.PersistsExpansionState` are false.
- `TranscriptProjectsCompactionBoundaryAsExpandableWorkingAndSummaryRows` asserts exported presentation state excludes `v1:compaction-summary|` and `v1:compaction-event|` keys.
- `docs/architecture/current-state.md` and `plans/2026-04-28-post-route-boundary-gap-check-plan.md` still state compaction snapshot export/import reprojection proof remains incomplete.

Missing proof:
- Snapshot import roundtrip tests for expanded compacted rows, fallback-loaded compacted rows, nested compaction event expansion, and direct compaction-collapse-bearing reprojection.

Why not complete:
- Export-negative evidence does not prove import/reset or deterministic reprojection after restore.

Next closure step:
- Add `CompactionSummaryAndEventExpansionDoNotRoundTripThroughSnapshotImport` and a route-backed compaction-collapse snapshot reprojection test.

### 6. Feature Toggle And Capability Semantics For Row-Local Fallback Are Unclear

Status: unresolved behavior decision.

Expected done state:
- Hosts that disable compaction recall or sessions that do not advertise recall support should have deterministic behavior: either row-local fallback never runs, or docs explicitly state expansion may use recall when the session implements the interface and a reference exists.

Current evidence:
- `FeatureToggles` documents compaction recall as toggle-controlled in `docs/reference/control-contract.md`.
- Raw marker recall button creation is gated through render options, but synthetic `Compacted` row references are created when route facts include marker/tail data.
- `OpenCodeCompactionSummaryViewItem.CanRecall` currently depends on the presence of `Reference`, and `RecallCompactedRangeForRowAsync(...)` checks only whether the active session implements `IOpenCodeCompactionRecallSession`.

Missing proof:
- A test or explicit contract statement showing disabled recall feature behavior for expanded compacted rows.

Why not complete:
- The UI no longer has a visible `Show compacted range` affordance, so fallback recall can become an implicit side effect of expansion unless the toggle/capability policy is made explicit.

Next closure step:
- Decide and test whether row-local fallback honors `ShowCompactionRecall` and `SupportsCompactionRecall`, then update docs accordingly.

### 7. Public Direct Recall Compatibility API Still Appends, And Docs Need To Say That Clearly

Status: docs/API ambiguity.

Expected done state:
- Normal UI row-local fallback and public direct recall behavior are both explicit enough that host readers do not assume the public method is also row-local.

Current evidence:
- `OpenCodeControl.RecallCompactedRangeAsync(...)` still appends recalled messages to the transcript through `_viewModel.AppendCompactedRange(...)`.
- `docs/reference/control-contract.md` says the public method remains a host-invoked compatibility API, but does not plainly state that direct invocation still appends recalled messages.

Missing proof:
- A direct contract sentence naming the append side effect, or a code change that makes the method return-only/row-local.

Why not complete:
- The branch intentionally left compatibility behavior in place, but the public contract is still easy to overread.

Next closure step:
- Clarify the public method docs, or schedule a breaking/API cleanup decision for a later API stabilization pass.

### 8. Validation Is Good For Fast/Focused Coverage, But Slow Risk Groups Remain Under-Run

Status: validation gap.

Expected done state:
- Changed transcript rendering, detail expansion, rich surfaces, and lazy realization are covered by the matching slow risk groups from `docs/playbooks/test-selection.md`, or explicitly deferred as validation gaps.

Current evidence:
- Recorded validation includes plain `dotnet build OpenCodeAvalonia.sln`, build with sidecar disabled, focused controls/runtime tests, exact reruns for earlier failures, and `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -p:OpenCodeAvaloniaEnsureDevSidecar=false`.
- No recorded `Risk=TranscriptRendering`, full `Risk=TranscriptScroll`, or `Risk=ControlRichSurface` command exists in the virtualized compaction recall plan.

Missing proof:
- `dotnet test OpenCodeAvalonia.sln --filter "Risk=TranscriptRendering" -p:OpenCodeAvaloniaEnsureDevSidecar=false`
- `dotnet test OpenCodeAvalonia.sln --filter "Risk=TranscriptScroll" -p:OpenCodeAvaloniaEnsureDevSidecar=false`
- `dotnet test OpenCodeAvalonia.sln --filter "Risk=ControlRichSurface" -p:OpenCodeAvaloniaEnsureDevSidecar=false`
- Potentially `dotnet test OpenCodeAvalonia.sln -p:OpenCodeAvaloniaEnsureDevSidecar=false` because the branch spans multiple slow risk groups.

Why not complete:
- Fast and focused tests prove many functional assertions, but they do not cover the slow long-transcript, scroll-anchor, and rich-surface risk groups touched by this branch.

Next closure step:
- Run and record the slow risk commands, or keep this plan as the source of truth that they remain under-proven.

### 9. Performance Claims Are Structurally Implemented But Not Performance-Proven

Status: under-proven.

Expected done state:
- Lazy compacted detail realization and bounded render-cache behavior are proven for long transcripts or large compacted archives.

Current evidence:
- `OpenCodeCompactionSummaryViewItem.Messages` realizes nested view items only while expanded.
- Compacted summary fingerprints hash nested message IDs rather than full nested render-state fingerprints.
- Existing render and markdown caches are bounded.

Missing proof:
- Tests or measurements that create large compacted archives, verify collapsed rows do not realize nested view items, and verify cache bounds are not defeated.

Why not complete:
- The branch implements the intended shape, but there is no regression or measurement proof for the performance claim beyond source inspection and focused functional tests.

Next closure step:
- Add a targeted controls test or internal test seam proving collapsed compacted details stay unrealized until expansion, plus `Risk=TranscriptRendering` validation.

### 10. Manual Provider/Visual Proof Remains Deferred, Not Accepted

Status: deferred manual proof.

Expected done state:
- If the implementation claims live provider auto-compaction recall, repeated compaction visual behavior, restore/resume recall, or final visual acceptance, the repo requires an explicit manual QA acceptance checkpoint.

Current evidence:
- The virtualized compaction recall plan's validation plan included a manual QA acceptance checkpoint for provider auto-compaction recall, repeated compaction visuals, restore/resume recall, and overall visual acceptance.
- The branch has automated/fake-session/source proof and plain Debug sidecar build proof, but no accepted manual QA checkpoint.
- Current repo posture defers provider-overflow/live compaction proof as later user/manual work.

Missing proof:
- Explicit user acceptance checkpoint with covered scope and uncovered scope, or an explicit docs statement that live provider/manual visual proof is future scope for this branch.

Why not complete:
- Manual QA cannot be inferred from automated test success or sidecar version smoke.

Next closure step:
- Either ask the manual QA checkpoint when live provider/visual acceptance is required, or keep it deferred and avoid claiming live provider recall proof.

## Updated Work Ledger

| Status | Work item | Current state | Done when |
| --- | --- | --- | --- |
| implemented | Dense reasoning disclosure | Dense row, expanded muted text, and visible copy affordance are implemented; ordering and scroll pause have focused tests | Add copy/automation test if treating copy/accessibility as acceptance-critical |
| implemented for local detail | Local-first lazy compacted detail | Local archived messages realize only while expanded and local expansion avoids recall | Add performance/large archive proof for stronger claims |
| implemented | Remove normal `Show compacted range` UI | Negative UI assertion exists | No further action unless public direct recall API is changed |
| under-proven | Row-local fallback recall | Code exists; normal expansion path lacks direct tests | Add no-local fallback no-append tests |
| potential behavior gap | Safe-local-detail detection | Fallback is suppressed by any local messages, including system/event fallback messages | Distinguish safe archive detail from system messages or prove current route facts cannot hit this ambiguity |
| under-proven | Fallback failure/empty/notice/retry/stale states | State and UI exist | Add fake-session failure, empty, notice, retry, and async race tests |
| under-proven | Single-open and nested reset | Code closes other rows and resets volatile state | Add two-row and close/reopen tests |
| partially complete | Snapshot behavior | Export excludes compaction summary/event keys | Add import/reset and compaction-collapse reprojection tests |
| unresolved | Recall toggle/capability policy | Row fallback policy is not clearly gated or documented | Decide, implement/test, and document behavior |
| docs ambiguity | Public direct recall method | Compatibility API still appends to top-level transcript | Document append side effect or schedule API cleanup |
| validation gap | Slow risk groups | Fast/focused tests and plain Debug build passed | Run `Risk=TranscriptRendering`, `Risk=TranscriptScroll`, `Risk=ControlRichSurface`, and consider full suite |
| under-proven | Performance/lazy realization | Source structure supports bounded realization | Add large archive/cache proof and slow rendering validation |
| deferred | Live provider/manual visual proof | No manual QA acceptance checkpoint recorded | Ask checkpoint only when claiming live provider/visual acceptance |

## Recommended Next Order

1. Add row-local fallback recall tests for no-local success/no-append, unsupported, failure/retry, empty, notice/partial, and late result ignore.
2. Resolve or prove the safe-local-detail ambiguity so fallback is not suppressed by synthetic compaction system messages.
3. Decide and test whether row-local fallback honors `ShowCompactionRecall` and `SupportsCompactionRecall`.
4. Add two-row single-open and close/reopen nested reset tests.
5. Add snapshot import/reset and route-backed compaction-collapse reprojection tests.
6. Run the matching slow risk validations: `Risk=TranscriptRendering`, `Risk=TranscriptScroll`, and `Risk=ControlRichSurface`; consider full solution tests with sidecar disabled because the branch spans multiple slow risk groups.
7. Clarify `RecallCompactedRangeAsync(...)` public direct-call append behavior in `docs/reference/control-contract.md` if the compatibility API remains unchanged.
8. Keep live provider/visual/manual QA proof deferred unless the user requests live acceptance; if requested, use the manual QA acceptance checkpoint format.

## Validation Gaps And Commands

Recommended commands for closure work:

```powershell
dotnet test OpenCodeAvalonia.sln --filter "Risk=TranscriptRendering" -p:OpenCodeAvaloniaEnsureDevSidecar=false
dotnet test OpenCodeAvalonia.sln --filter "Risk=TranscriptScroll" -p:OpenCodeAvaloniaEnsureDevSidecar=false
dotnet test OpenCodeAvalonia.sln --filter "Risk=ControlRichSurface" -p:OpenCodeAvaloniaEnsureDevSidecar=false
dotnet test OpenCodeAvalonia.sln -p:OpenCodeAvaloniaEnsureDevSidecar=false
```

Conditional runtime command:

```powershell
dotnet test OpenCodeAvalonia.sln --filter "Risk=RuntimeSidecar"
```

Run `Risk=RuntimeSidecar` if the next claim is live supported-sidecar compaction recall behavior. This branch did not change `upstream/opencode` or the parent gitlink, so a new source-vs-artifact matrix is not required for the docs/control-layer changes themselves.

## Manual Blocker And Bypass Ledger

This ledger is for the gap-analysis work unit itself. The implementation gaps above still include deferred manual/provider proof.

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| None | None | None | None | None | Not needed for this docs-only gap analysis | Clear | Continue |

## Completion Integrity Note

This gap analysis is complete only as a review artifact once committed. It does not complete row-local fallback recall proof, slow-risk validation, snapshot reprojection, feature-toggle policy, performance measurement, public API clarification, or manual provider/visual proof. Future agents must treat the listed gaps as incomplete until implementation, docs, validation, artifact proof, and safe handoff evidence are present.
