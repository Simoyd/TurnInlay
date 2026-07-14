# Task Activity State-Plus-Stream Repair Plan

Date: 2026-07-14

Status: Complete

## Goal

Repair the verified Task secondary-line regression through one canonical lifecycle that matches the selected upstream semantics: normalize a blank optional `task_id` as fresh, initialize each exact fresh foreground child binding from bounded authoritative child message state, merge live child part events observed during initialization, and then continue from the live stream.

## Constraints

- Preserve exact structural parent/message/tool/child authority, foreground and agent provenance, privacy bounds, and supplied/resumed exclusion.
- Do not restore `message.updated.parts[]`, poll child messages, add a conditional fallback, or create an alternate presentation path.
- Keep the existing Task row, secondary-line grammar, accessibility behavior, control contract, and layout unchanged.
- Run deterministic proof before each minimal real-provider Live Smoke confirmation. The user authorized up to 50 live model uses; this repair used only the initial validated submission and one exact-final-candidate submission after review changed behavior-critical ordering code.
- If the selected state-plus-stream mechanism cannot produce the live secondary line, stop and report rather than adding fallback behavior.

## Done Ledger

- [x] Reconfirm the selected-sidecar contract, verified live failure, current Runtime gates, and existing test infrastructure.
- [x] Treat a single absent or blank-string `task_id` as fresh while preserving fail-closed duplicate/non-string and supplied handling.
- [x] Implement bounded mandatory child-state initialization for each exact fresh foreground binding and event-stream reconnection.
- [x] Buffer and merge same-binding live child part/retry observations during initialization, deduplicated by stable message/part/call identity.
- [x] Reject stale generation, removed binding, reset, revert, disposal, and failed initialization without publishing an alternate path.
- [x] Add deterministic classification, state initialization, merge-race, reconnect, stale lifecycle, and exclusion tests.
- [x] Pass focused build/tests, the canonical fast suite, and every matching slow risk group.
- [x] Run the prompt-required Live Smoke against the validated candidate and exact final candidate, then inspect redacted diagnostics plus rendered evidence for the visible secondary line.
- [x] Update current docs, review the final diff/security/evidence state, and create task-branch handoff commits.

## Manual Blocker And Bypass Ledger

- Real provider/account access: available through the already verified local Live Smoke profile; no credential material will be read, copied, logged, staged, or committed.
- Live model nondeterminism: the prompt can request a child Glob call but cannot make model output deterministic. Mechanical exact-target checks and observed control state remain authoritative; no model-response scorecard or LLM judge is used.
- Live invocation budget: 50 uses authorized for this repair; two parent submissions were used, the initial repaired candidate and the exact final candidate after review hardening. Conservatively allowing four parent/child model turns per submission leaves at least 42 authorized uses unused. No diagnostic retry or alternate mechanism was used.
- Windows GUI smoke: not requested for this pass. The user explicitly authorized the headless Live Smoke route; no desktop application will be launched.
- Fallback/bypass: none authorized and none planned. Failure of the canonical mechanism is a stop condition.

## Validation Ledger

- **Passed:** focused parser/Runtime/Controls matrix, including blank input, authoritative initialization, in-flight live merge, reconnection, initialization failure with no edge fallback, pending-blank-to-supplied exclusion, stale undo cancellation, disposal drain, and stable-Running Task event publication.
- **Passed:** final solution build with zero warnings/errors and `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` with 2,221 passed and four Windows-only skips.
- **Passed:** final `bash scripts/run-slow-tests-with-sidecar.sh --filter "Risk=RuntimeSidecar"` with 54/54 matching tests.
- **Passed:** focused two-case ordering regression proves that an older same-identity part update cannot replace a newer canonical tool during in-flight initialization or steady live consumption; mutable title/status still merge without discarding richer snapshot order.
- **Failed then fixed:** the initial Runtime project run without a speed filter correctly lacked the required slow-test artifact environment and also exposed one synthetic same-call/different-part-id update. The fixture now preserves canonical stable part identity; the canonical fast route passes.
- **Failed then fixed:** early selected-sidecar runs exposed a transient pending blank-input row starting a resumed Task lifecycle and a combined pagination fixture flooding the active Task subscription. Stable `Running` now gates initialization/`TaskStarted`, pending observations remain unpublished, and selected-sidecar pagination runs only after the active Runtime/control subscription is disposed. The restored zero-event resumed assertion and final full risk group pass.
- **Passed:** final exact-candidate real-provider Live Smoke at `artifacts/live-smoke/20260714-204457402-330444db` against commit `2511ca416f5cbc3b02d517a58d90351fde489f2f`, tree `e98f3146b05c8034e5f3a6a76b808f533e0daa6d`. One parent submission recorded exact live origin, fresh foreground classification, blank-string `task_id`, mandatory state initialization completion, exact-bound live Glob application, zero dropped runtime/task-transition events, a rendered running `↳ Glob: …` line, and a rendered completed `↳ 1 toolcall · 21.8s` line before terminal-ready completion.
- **Passed:** final ignored `evidence.json` mode `600`, size `253358`, SHA-256 `f843f384ef905a358a347705a3afd84e32aa3be1d9568b0a5f9f3806e5d31f61`; all 43 captured PNGs were mode `600`, evidence remained ignored, and no Live Smoke or selected sidecar process remained.
- **Root-cause review:** read-only investigate task `session-id-0268` identified the transient pending-to-supplied gate and active-pagination event flood. Accepted fixes are reflected above; its broader terminal-refresh catch-up observation is a separate existing transcript-reconciliation concern and was not turned into a fallback or silently broadened into this repair.
- **Cumulative candidate review:** read-only investigate task `session-id-0267` reviewed provisional commit `d639f14`. Accepted blockers: preserve authoritative snapshot ordering when an older same-identity live part updates, add in-flight and steady-stream order regressions, rerun Live Smoke on the final behavior candidate, and mark the old edge-only section historical. The broader terminal-refresh concern remains separately out of scope.
- **Targeted remediation review:** the same read-only task verified all three accepted findings resolved at `2511ca4`, found no remaining blocker, and required no further cumulative review for this docs-only closure.
- **Passed:** final `git diff --check`, staged task-only review, ignored evidence inspection, process cleanup, and durable task-branch commits. Raw Live Smoke evidence remains ignored and uncommitted.

## Acceptance

The repair is accepted only when the real Live Smoke establishes one exact fresh foreground child Task, authoritative child state or a merged live edge yields a Runtime activity summary, and the rendered `OpenCodeControl` shows the existing secondary line. Supplied/resumed and malformed/ambiguous tasks must remain summary-free. No fallback path may contribute to the result.
