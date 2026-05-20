# Prompt Duplicate And Boundary Stability Plan

Date: 2026-05-20

## Status

- Phase: implementation pass complete for runtime-first prompt aliasing and boundary stability; prompt-boundary stability race follow-up implemented, final review cycles approved with no must-fix findings, validation evidence recorded, and ready for local task-branch handoff commit.
- Last updated: 2026-05-20.
- Current confidence: High for focused automated coverage and non-sidecar solution validation. Runtime provisional aliasing now records authoritative part IDs by matched optimistic part index instead of lexical ID order, completion adopts those real IDs across mixed refresh/SSE arrival, clears stale provisional aliases on active session reset, removed provisional sources, optimistic-ID catch-up, and next accepted prompt submission before prior catch-up, refresh merging suppresses partial/no-part authoritative prompt rows until adoption is safe, prior completed boundaries are revalidated and carried only during active pending-submit/current-turn instability, and control proof coverage shows retained runtime boundaries prevent raw top-level working rows without production control masking.
- Next action: create the requested local task-branch handoff commit containing only the five current-task files, then coordinator/operator can provide the current native sidecar asset root and run the blocked full sidecar smoke and manual GUI smoke.

## User Request

After the submitted-prompt coalescing fix, the user still observes a brief duplicate submitted prompt. The user also observes that when the duplicate appears, previous working sections appear to uncollapse, then recollapse when the duplicate disappears. The user accepted the recommended direction: combine earlier pending-prompt aliasing/coalescing with boundary-stability protection, then asked for a Markdown plan using max confidence.

## Scope

- Plan a follow-up implementation to remove the remaining transient duplicate and prevent previous working spans from flashing raw/uncollapsed during submit.
- Primary runtime scope: `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.cs` submit, SSE, refresh, pending prompt aliasing, and `WorkBoundaries` retention/refresh behavior.
- Primary control scope: `src/OpenCodeAvalonia.Controls/OpenCodeControlViewModel*.cs` projection diagnostics/tests only if runtime uniqueness and boundary retention are insufficient.
- Tests likely belong in `tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeRuntimeSessionTests.cs` and, if needed, `tests/OpenCodeAvalonia.Controls.Tests` projection/control tests.
- Keep the fix in reusable runtime/control layers under `src/`; no sample-host workaround.

## Non-Goals

- Initial plan-only scope was superseded by explicit implementation requests; final handoff scope remains limited to the reusable runtime/control/docs/test changes recorded in this plan.
- No public API or sidecar protocol changes unless implementation evidence proves an unavoidable reusable-contract need.
- No generic transcript de-duplication or broad same-text collapse.
- No hiding legitimate raw transcript content when route facts are truly invalid after deletion, reset, or session replacement.
- No sample-host-only behavior or visual-only masking as the primary fix.

## Current Evidence

- Prior fix landed `plans/2026-05-19-submitted-prompt-duplication-fix-plan.md`, but manual visual smoke remained blocked/not run and the user still sees a momentary duplicate.
- Runtime `SubmitAsync` posts `/prompt_async`, then currently clears work boundaries and queues refresh. While boundaries are empty or invalid, `OpenCodeControlViewModel.Projection` returns raw source messages, so previous hidden work can appear top-level.
- Runtime `/turns` parsing is effectively all-or-nothing for loaded route facts; one invalid current/pending turn can drop loaded boundaries for that refresh.
- Existing prompt coalescing can still expose an intermediate authoritative user row before parts arrive, especially after `message.updated` and before `message.part.updated`, or during partial structured prompt part arrival.
- Control projection uses synthetic `oca-working:*` rows only when valid work boundaries exist; switching between projected rows and raw rows causes a collection rebuild and visible churn.

## Working Hypothesis

The duplicate prompt and working-span uncollapse are two symptoms of the same unstable submit window:

1. The optimistic prompt is visible immediately.
2. The sidecar emits or refresh exposes a second authoritative prompt representation before enough part data exists to coalesce or alias it.
3. The duplicate/pending prompt state or the immediate boundary clear makes current `/turns` facts absent/invalid.
4. The control receives `WorkBoundaries.Count == 0` or invalid route facts and projects raw messages instead of `oca-working:*` collapsed spans.
5. When prompt coalescing and `/turns` refresh catch up, boundaries become valid again, the duplicate disappears, and the old work recollapses.

## Max-Confidence Review Findings

- Review lanes used: 4 read-only `investigate` lanes:
  - runtime pending-prompt aliasing/coalescing (`session-id-0971`)
  - runtime work-boundary retention and `/turns` resilience (`session-id-0970`)
  - control projection/view-state implications (`session-id-0969`)
  - validation and proof quality (`session-id-0968`)
- Human-needed decisions: none.
- True blockers: none for planning.
- Dangerous ambiguity: implementation must not treat bare `message.updated` as final acceptance, must not carry arbitrary malformed `/turns` facts, and must not present carried-forward boundaries as fresh route proof.
- Decided defaults:
  - Use provisional aliasing at `message.updated`; keep one visible row with optimistic parts but keep rollback/cancel semantics until equivalence or another accepted-success condition is proven.
  - Preserve only prior, already-valid completed boundaries through active pending-submit/current-turn instability.
  - Revalidate carried boundaries against current messages before exposing them: referenced IDs still exist, order/roles still match, final output is terminal, compaction facts remain consistent, and no carried IDs point into the current pending prompt/turn.
  - Drop incomplete/current-turn boundaries, missing/reordered/removed IDs, current/pending invalid turn facts, reset/session replacement facts, unsupported routes, and arbitrary malformed route data outside the active pending-submit window.
  - Add diagnostics that distinguish fresh `/turns` proof from carry-forward (`carry-forward:pending-turn`, retained/dropped counts, drop reasons).
  - Keep the production fix runtime-first; add control proof tests, but do not add control masking/hysteresis unless runtime `Messages`/`WorkBoundaries` are stable and visual flicker remains.
  - Update `docs/reference/transcript-projection.md` during implementation if the narrow fail-stable boundary carry-forward changes current documented fail-closed behavior.

## Proposed Implementation Direction

### 1. Reproduce the coupled flicker first

- Add a runtime regression with at least one previously completed work boundary that currently projects into a collapsed `oca-working:*` span.
- Submit a new prompt and simulate a partial authoritative prompt sequence (`message.updated` first, delayed `message.part.updated`) while recording every `Changed` snapshot.
- Assert that during the pending submit window:
  - the submitted prompt has one visible/runtime representation;
  - prior completed work boundaries remain present or effectively projected;
  - prior hidden working messages do not appear as raw top-level transcript rows.
- Add a structured text+file variation if the implementation touches part matching/aliasing.

### 2. Alias/adopt authoritative pending prompts before parts are complete

- Treat a same-window authoritative user `message.updated` as a provisional active pending alias candidate before exact part equivalence is possible.
- Keep one visible row by preserving the optimistic prompt parts until authoritative parts catch up.
- Do not clear rollback state or treat the authoritative ID as finally accepted until equivalent parts arrive or another accepted-success condition is proven.
- Track the original optimistic ID to provisional authoritative ID so rollback, cancellation, and later ID adoption stay coherent.
- Keep matching scoped to the active pending submit window and reject preexisting message IDs so repeated same-text turns and stale history remain distinct.
- Record bounded diagnostics for alias/coalescing decisions: optimistic ID, candidate ID, decision, and rejection reason (`parts-not-ready`, `partial-parts`, `preexisting`, `outside-window`, `not-equivalent`).

### 3. Preserve prior completed work boundaries through the submit gap

- Do not clear all prior `WorkBoundaries` immediately on successful submit.
- Preserve previously valid completed boundaries while the new turn is pending, until a refresh provides valid replacement facts or a real reset/deletion/session replacement invalidates them.
- If loaded `/turns` facts are invalid because of the active current/pending turn, carry forward prior valid completed boundaries instead of globally exposing all previous raw work.
- Do not carry forward incomplete/current-turn boundaries, boundaries with missing/reordered/removed IDs, unsupported-route facts, reset/replacement facts, or arbitrary malformed route data outside the active pending-submit window.
- Keep diagnostics explicit when boundaries are carried forward due to pending-turn instability so stale route facts are not misrepresented as fresh route proof.

### 4. Add control/projection hardening only if evidence requires it

- If runtime `session.Messages` and `WorkBoundaries` remain stable but the visual tree still duplicates or flashes raw rows, add a control-level regression that samples after dispatcher/layout turns.
- Potential control-only fallback: short-lived projection hysteresis for prior completed `oca-working:*` spans during `Running/Submitting` boundary gaps.
- Avoid control-only masking as the first fix because it would not address duplicate runtime rows or invalid route facts.

## Regression Tests

- Runtime:
  - `SubmittedPromptPartialMessageUpdatedDoesNotExposeDuplicatePrompt`: push `message.updated` without parts while an optimistic prompt is pending; assert every `Changed` snapshot never exposes both optimistic and authoritative IDs as visible prompt rows.
  - `SubmittedPromptPartialStructuredPartsDoNotExposeDuplicatePrompt`: delay later structured parts and assert no text duplicate frame.
  - `SubmittedPromptPendingAliasPreservesPriorCompletedWorkBoundaries`: with a prior completed boundary, simulate the pending alias window and assert prior hidden work does not become raw top-level rows.
  - `SubmittedPromptInvalidCurrentTurnDoesNotDropPriorCompletedBoundaries`: simulate invalid/partial current `/turns` facts and assert prior completed boundaries survive while current turn remains unprojected or pending.
  - Negative carry-forward tests: route unsupported, session reset/replacement, missing prior boundary messages, deleted/reordered message IDs, invalid prior completed turns, and arbitrary malformed route data outside active pending-submit instability still fail closed.
  - Negative alias tests: stale same-text candidate, candidate later receives non-equivalent parts, synthetic/compaction/replay text, cancellation plus resubmit, and repeated same-text turns remain distinct.
  - Preserve existing same-text history, adjacent stale SSE, rollback, and cancellation marker tests.
- Control proof tests:
  - Bind a real `OpenCodeControl` to the fake-server runtime sequence and assert after each applied UI sync and dispatcher/layout turn that there is exactly one submitted prompt row, prior hidden working IDs/text are not top-level visible rows, one collapsed `oca-working:*` block remains for prior work, and expansion state is not lost.
  - If production control hysteresis is later required, add a synthetic control test for stable boundary -> transient empty/invalid boundary -> stable boundary.

## Validation Plan For Implementation Pass

- Focused runtime tests by exact new names.
- Existing submitted-prompt suite: `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~SubmittedPrompt"`.
- Broader runtime tests: `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj` or smoke-blocking equivalent with blocker recorded.
- Control proof tests if any control diagnostics/tests are added, even without production control changes.
- Build: `dotnet build OpenCodeAvalonia.sln`.
- Fast suite: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`.
- Risk-targeted controls/transcript tests if control projection changes are made.
- Live current-RID sidecar proof or explicit accepted bypass for runtime route/event/sidecar claims.
- Live/manual GUI smoke before claiming visual flicker proof: submit a prompt in DebugHost or Zellij SampleHost and verify the prompt never duplicates and prior working spans do not flash raw/uncollapsed.

## Acceptance Criteria

- A submitted prompt has exactly one visible row from optimistic submit through authoritative sidecar catch-up.
- Previous completed working spans remain collapsed/projected while a new prompt is being submitted.
- Partial `message.updated` / delayed `message.part.updated` sequences do not expose duplicate prompts or raw previous working content.
- Structured prompts with files/attachments do not duplicate during partial part arrival.
- Same-text separate turns, stale SSE history, rollback, cancellation, reset, deletion, and session replacement semantics remain correct.
- Any boundary carry-forward is scoped to prior completed boundaries and documented by diagnostics when route facts are unstable.

## Done Ledger

| Item | Status | Evidence |
| --- | --- | --- |
| Create plan-only handoff | Complete | This file records the follow-up user-visible symptoms, proposed runtime/control strategy, tests, validation, and acceptance criteria. |
| Link plan from plan index | Complete | `plans/README.md` routes prompt duplicate/boundary stability follow-up work to this plan. |
| Run max-confidence review | Complete | Four read-only investigate lanes reviewed runtime aliasing, boundary retention, control projection/state, and validation/proof quality. |
| Synthesize max-confidence findings | Complete | Plan records provisional aliasing, scoped prior-completed-boundary carry-forward, diagnostics defaults, control proof-test expectations, and fail-closed negative cases. |
| Run docs-only validation | Complete | `git diff --check` passed and Markdown conflict-marker scan found no matches. |
| Add focused duplicate prompt regressions | Complete | `tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeRuntimeSessionTests.cs` covers no-part `message.updated`, partial structured text+file part arrival, and provisional-alias rollback before parts arrive without exposing both optimistic and authoritative prompt rows. |
| Implement provisional pending-prompt aliasing | Complete | `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.cs` records provisional authoritative prompt aliases, keeps the optimistic row visible until equivalent parts arrive, adopts the authoritative id after equivalent parts complete, and preserves rollback before acceptance. |
| Preserve prior completed boundaries through pending-turn instability | Complete | `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.cs` no longer clears work boundaries on submit, revalidates carried completed boundaries against current messages, and emits `carry-forward:pending-turn` diagnostics with retained/dropped counts. |
| Add control proof test | Complete | `tests/OpenCodeAvalonia.Controls.Tests/OpenCodeControlTests.TranscriptProjection.cs` verifies retained runtime boundaries keep prior working content collapsed and out of raw top-level visible rows while the next prompt is present. |
| Update transcript projection docs | Complete | `docs/reference/transcript-projection.md` documents the narrow pending-submit carry-forward exception and diagnostic distinction from fresh `/turns` proof. |
| Address needs-fix review findings | Complete | Provisional alias completion no longer depends on optimistic fake part ids; refresh merging suppresses partial/no-part authoritative prompt rows; docs now describe pending-submit/current-turn instability; added negative reset/deletion/unsupported boundary coverage after prior valid boundaries exist. |
| Address second needs-fix review findings | Complete | `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.cs` now tracks provisional authoritative part IDs by matched optimistic part index and completion adopts that index-keyed authoritative ID list. `tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeRuntimeSessionTests.cs` adds non-lexical mixed refresh/SSE coverage where refresh supplies `z-text`, SSE supplies `a-file`, and a later `z-text` update replaces instead of inserting a duplicate part. |
| Address provisional alias lifecycle needs-fix review findings | Complete | `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.cs` clears active provisional alias state during active session reset, `message.removed` for the provisional authoritative source, and `message.part.removed` for the provisional authoritative source. `tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeRuntimeSessionTests.cs` adds reset, provisional-message removal, and provisional-part removal regressions proving the next partial authoritative candidate aliases instead of being rejected as already active. |
| Address stale provisional alias catch-up needs-fix review finding | Complete | `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.cs` clears active provisional alias state when a new optimistic submit is accepted and when the latest optimistic prompt is no longer rollback-pending after refresh/SSE catch-up. `tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeRuntimeSessionTests.cs` adds a same-conversation regression where a prior no-parts provisional alias catches up via the optimistic ID without removal/reset, then the next partial authoritative prompt aliases successfully. |
| Address stale provisional alias no-catch-up needs-fix review finding | Complete | `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.cs` clears a prior active provisional alias plus its old optimistic pending/rollback state inside the state lock before installing the next optimistic prompt. `tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeRuntimeSessionTests.cs` adds a regression where the prior provisional alias is active, no optimistic-ID catch-up occurs before the next submit starts, a late prior-authoritative refresh arrives, and the prior prompt has one row while the next prompt can still alias. |
| Run focused validation | Complete | `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~SubmittedPrompt\|FullyQualifiedName~RuntimeClearsPriorWorkBoundaries\|FullyQualifiedName~RuntimeFailsClosedWhenTurnsRoute\|FullyQualifiedName~RuntimeRecoversAuthoritativeTurnsAfterTransientInvalidFacts"` passed with 24 tests after fixes. `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~SubmittedPrompt\|FullyQualifiedName~Turns\|FullyQualifiedName~WorkBoundary"` passed with 33 tests. `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~TranscriptKeepsPriorWorkingProjectionWhenRuntimeRetainsBoundaryForPendingPrompt"` passed with 1 test. `git diff --check` passed and anchored conflict-marker scan over `*.{cs,md}` found no files. |
| Run second review focused validation | Complete | `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~SubmittedPrompt"` passed with 18 tests after the index-keyed provisional part ID fix and regression. `git diff --check` passed. Anchored conflict-marker scan over `*.{cs,md}` found no files. |
| Run latest review focused validation | Complete | `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~SubmittedPromptProvisionalAliasClearsWhenStartingNewConversation\|FullyQualifiedName~SubmittedPromptProvisionalAliasClearsWhenProvisionalMessageIsRemoved\|FullyQualifiedName~SubmittedPromptProvisionalAliasClearsWhenProvisionalPartIsRemoved"` passed with 3 tests after the lifecycle invalidation fix. `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~SubmittedPromptProvisionalAliasClearsWhenPreviousOptimisticIdCatchesUpBeforeNextPrompt"` passed with 1 test after the stale catch-up fix. `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~SubmittedPrompt"` passed with 22 tests. `git diff --check` passed. |
| Run no-catch-up review focused validation | Complete | `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~SubmittedPromptProvisionalAliasDoesNotPreservePriorDuplicateWhenNextPromptStartsBeforeCatchUp"` passed with 1 test. `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~SubmittedPromptProvisionalAlias"` passed with 6 tests. `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~SubmittedPrompt"` passed with 23 tests. `git diff --check` passed. |
| Stabilize prompt-boundary validation race | Complete | `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.cs` now preserves parent-before-child ordering when live optimistic messages merge with refreshed assistant children whose upstream timestamps are equal/truncated earlier, and treats pending-turn carry-forward with all prior boundaries dropped as an explicit empty result instead of falling back to stale prior boundaries. `tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeRuntimeSessionTests.cs` makes the no-catch-up regression deterministic by forcing the assistant child timestamp before the optimistic parent, and makes the prior-message-deleted regression use explicit `message.removed` evidence before asserting boundary removal. |
| Run prompt-boundary race stabilization validation | Complete | Initial repro attempts: exact no-catch-up regression passed 20 consecutive pre-fix runs. After the fix, `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --no-restore --filter "FullyQualifiedName~SubmittedPromptProvisionalAliasDoesNotPreservePriorDuplicateWhenNextPromptStartsBeforeCatchUp"` passed with 1 test, then 10 consecutive 1-test passes. `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --no-restore --filter "FullyQualifiedName~SubmittedPromptDoesNotCarryForwardBoundaryWhenPriorMessageIsDeleted"` passed with 1 test. `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --no-restore --filter "FullyQualifiedName~SubmittedPromptInvalidCurrentTurnDoesNotDropPriorCompletedBoundaries"` passed with 1 test. `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --no-restore --filter "FullyQualifiedName~SubmittedPrompt"` passed with 23 tests, then passed 3 consecutive additional 23-test runs. |
| Run final review gate | Complete | Final reviews approved with no must-fix findings after multiple needs-fix cycles. |
| Verify final changed-file scope before handoff | Complete | `git status --short` showed exactly five modified tracked files: `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.cs`, `tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeRuntimeSessionTests.cs`, `tests/OpenCodeAvalonia.Controls.Tests/OpenCodeControlTests.TranscriptProjection.cs`, `docs/reference/transcript-projection.md`, and this plan. |
| Run final submitted-prompt stability validation | Complete | `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~SubmittedPrompt"` passed with 23/23 tests, then passed with 23/23 tests again on stability rerun. |
| Run final runtime boundary validation | Complete | `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~Turns|FullyQualifiedName~WorkBoundary"` passed with 18/18 tests. |
| Run final control projection proof | Complete | `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~TranscriptKeepsPriorWorkingProjectionWhenRuntimeRetainsBoundaryForPendingPrompt"` passed with 1/1 test. |
| Run non-sidecar runtime project validation | Complete | `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName!~OpenCodeRuntimeSmokeTests"` passed with 254/254 tests. |
| Run sidecar-backed runtime smoke validation | Blocked | Full runtime smoke with `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT` is blocked: the environment variable is unset, no `runtimes/linux-x64/native` asset exists in the worktree, and the previously documented sibling output path is absent. |
| Run final broad build validation | Complete | `OpenCodeAvaloniaEnsureDevSidecar=false dotnet build OpenCodeAvalonia.sln` first failed with transient-looking `CS0006` missing `OpenCodeAvalonia.Controls` reference metadata for ZellijSampleHost; exact rerun passed with 0 warnings and 0 errors. |
| Run final fast suite validation | Complete | `OpenCodeAvaloniaEnsureDevSidecar=false dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` first failed one runtime test, `RefreshDefersRouteCapabilityChangesUntilSerializedApply`, by timeout; exact failed-test rerun passed with 1/1 test and the other projects passed. |
| Run final hygiene validation | Complete | `git diff --check` passed. Conflict-marker scan on edited files passed. |
| Commit implementation handoff | Pending | Local task-branch commit is requested for this handoff and should include only the five expected current-task files. |

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Implementation authorization | Actual behavior change | User follow-up request to implement | Original plan task was plan-only | Implement only after explicit follow-up request | User requested implementation on 2026-05-20 | Resolved for this pass | Coordinator/validation lane should review uncommitted implementation. |
| Manual visual proof | Human-visible no-duplicate/no-working-flash confirmation in the local app | Operator-run DebugHost/Zellij smoke against current sidecar path | Automated tests can prove state transitions but not local visual perception | Require manual/live smoke before claiming visual flicker proof, or record explicit bypass | Not provided in this implementation request | Blocked/not run; blocks claiming manual visual proof only | Run DebugHost/Zellij smoke after a usable current sidecar path is available. |
| Broad solution build | Full solution build validation | Stable build with sidecar ensure disabled for this environment | The first sidecar-disabled build hit a transient-looking `CS0006` missing reference metadata error for ZellijSampleHost | Exact rerun of `OpenCodeAvaloniaEnsureDevSidecar=false dotnet build OpenCodeAvalonia.sln` | Accepted as final build evidence for this handoff | Resolved for sidecar-disabled build; full sidecar ensure build remains out of scope without sidecar prerequisites | Coordinator may rerun with sidecar ensure enabled after environment prerequisites are restored. |
| Fast suite transient timeout | Fast non-slow suite validation | Confirm timeout was transient or isolate a persistent race | `OpenCodeAvaloniaEnsureDevSidecar=false dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` first timed out one runtime test | Exact failed-test rerun passed 1/1 and other projects passed | Accepted as final fast-suite evidence for this handoff | Resolved for handoff, with residual transient-timeout risk noted | Rerun the fast suite if coordinator needs fresh whole-suite green evidence. |
| Full runtime sidecar smoke tests | Current-RID sidecar artifact-backed runtime smoke proof | `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT` pointing at the built current-RID sidecar asset root or executable | The environment variable is unset, no `runtimes/linux-x64/native` asset exists in the worktree, and the previously documented sibling output path is absent | Focused fake-server runtime tests, non-sidecar runtime tests, sidecar-disabled solution build, and sidecar-disabled fast suite ran; sidecar smoke remains blocked | Not bypassed by user | Blocking full sidecar runtime smoke only | Build/provide the current native sidecar asset root and rerun full runtime smoke. |
