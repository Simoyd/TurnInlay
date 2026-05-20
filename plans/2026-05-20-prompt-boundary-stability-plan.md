# Prompt Duplicate And Boundary Stability Plan

Date: 2026-05-20

## Status

- Phase: max-confidence planning complete; no implementation in this task.
- Last updated: 2026-05-20.
- Current confidence: High for the implementation route after four read-only investigate review lanes. The safest path is runtime-first: add provisional pending-prompt aliasing before authoritative parts are complete, preserve only prior valid completed work boundaries through active pending-submit/current-turn instability, and add control proof tests without production control masking unless runtime stability is insufficient.
- Next action: wait for a separate implementation request; then add the focused regressions before changing runtime behavior.

## User Request

After the submitted-prompt coalescing fix, the user still observes a brief duplicate submitted prompt. The user also observes that when the duplicate appears, previous working sections appear to uncollapse, then recollapse when the duplicate disappears. The user accepted the recommended direction: combine earlier pending-prompt aliasing/coalescing with boundary-stability protection, then asked for a Markdown plan using max confidence.

## Scope

- Plan a follow-up implementation to remove the remaining transient duplicate and prevent previous working spans from flashing raw/uncollapsed during submit.
- Primary runtime scope: `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.cs` submit, SSE, refresh, pending prompt aliasing, and `WorkBoundaries` retention/refresh behavior.
- Primary control scope: `src/OpenCodeAvalonia.Controls/OpenCodeControlViewModel*.cs` projection diagnostics/tests only if runtime uniqueness and boundary retention are insufficient.
- Tests likely belong in `tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeRuntimeSessionTests.cs` and, if needed, `tests/OpenCodeAvalonia.Controls.Tests` projection/control tests.
- Keep the fix in reusable runtime/control layers under `src/`; no sample-host workaround.

## Non-Goals

- No implementation in this plan task.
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
| Implement fix | Not started | Explicitly out of scope for this plan/max-confidence task. |
| Commit plan handoff | Ready | Repo workflow requires a local task-branch commit for this plan-only write; final response records the commit hash. |

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Implementation authorization | Actual behavior change | User follow-up request to implement | Current request asks for a plan using max confidence, not implementation | Stop after plan/max-confidence handoff | User requested plan on 2026-05-20 | Blocking implementation, not blocking plan | Implement only after explicit follow-up request. |
| Manual visual proof | Human-visible no-duplicate/no-working-flash confirmation in the local app | Operator-run DebugHost/Zellij smoke against current sidecar path | Automated tests can prove state transitions but not local visual perception | Require manual/live smoke before claiming visual flicker proof, or record explicit bypass | Not requested for this plan task | Non-blocking for plan; required or bypassed for implementation completion wording | Run during implementation validation if follow-up asks to fix. |
