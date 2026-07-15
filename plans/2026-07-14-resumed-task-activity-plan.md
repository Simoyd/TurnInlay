# Resumed Task Per-Invocation Activity Plan

Date: 2026-07-14

Status: Complete

## Goal

Make each exact foreground resumed Task invocation show its own running child activity and final count/duration secondary line without inheriting tools or timing from earlier turns in the reused child session.

## Locked Approach

- Extend the repo-selected custom sidecar Task metadata with one private preallocated child-turn message id used identically by the parent Task metadata, child `taskOrigin`, and child prompt.
- Require Runtime agreement among exact structural Task origin, resolved child session, supplied `task_id` when present, and the child-turn boundary before resumed activity is publishable.
- Keep one bounded state-plus-stream lifecycle: initialize only the exact turn after its user-boundary ownership event or a canonical tool edge/pending-tool promotion, require the same snapshot to prove the exact boundary before publication, merge canonical `message.part.updated` edges, and reinitialize the same turn on reconnect. Do not parse `message.updated.parts[]`, poll child messages, infer the latest turn, or add a fallback path.
- Aggregate final count/duration only from assistant messages owned by the exact child-turn user message. Keep prior task-key receipts immutable after child reuse.
- Keep approval/question routing policy unchanged; resumed activity eligibility must not broaden operator-interaction routing.
- Reuse the existing control secondary-line slot and grammar. No new UI affordance or layout is required.

## Done Ledger

- [x] Reproduce and trace the fresh-only exclusion across Core, Runtime, Controls, selected-sidecar tests, and docs.
- [x] Audit upstream ordering and reject runtime-only latest-user inference as non-authoritative.
- [x] Obtain explicit authorization to extend the repo-selected custom sidecar metadata contract.
- [x] Add the exact child-turn boundary in the custom sidecar, commit it as `f6211c5e223b8f3a322d7b9ee2858025126145a2`, and publish it on `Simoyd/opencode` branch `avalonia/resumed-task-turn-boundary`; the user authorized the canonical disposable `bun install --frozen-lockfile --ignore-scripts` route, which produced the exact selected-sidecar artifact.
- [x] Parse and validate exact supplied-child and turn-boundary authority in Runtime.
- [x] Isolate resumed running state/live edges, final aggregation, receipts, and Task lifecycle events per invocation.
- [x] Preserve prior receipts, malformed/inexact/background exclusion, operator-routing policy, lifecycle cancellation/reconnect bounds, conflict-aware message/tool identity, turn-scoped retry exclusion, and source-revision invalidation in deterministic coverage.
- [x] Update deterministic Runtime/Controls/selected-sidecar/snapshot tests and current docs, including missed-boundary, tool-before-ownership, prebinding, pending-to-running, malformed-state, and full-buffer conflict cases.
- [x] Run focused validation, the canonical fast command, full solution build, and every matching slow risk group. The final build and 54-test sidecar-risk group passed; the fast command's one unrelated suite-only failure passed immediately by exact-name rerun and remains recorded below.
- [x] Run one explicitly approved real-provider Live Smoke submission for fresh then resumed use of one child and inspect the bounded local evidence.
- [x] Complete comprehensive and targeted independent lifecycle review with no remaining P0-P2 findings.
- [x] Complete final diff/security/artifact checks and task-branch commits.

## Manual Blocker And Bypass Ledger

- **Custom-sidecar contract:** explicitly authorized by the user. The boundary remains private and is not added to public control contracts.
- **Real-provider access:** resolved. The user approved one exact prompt and one submission was used from the authorized budget of 30; no additional provider call is required.
- **Model nondeterminism:** prompts can request sequential tools and child reuse but cannot guarantee response content. Mechanical target, binding, boundary, event, summary, and rendered-control observations remain authoritative; no LLM judge or scorecard will be added.
- **Windows GUI smoke:** not requested. Headless Live Smoke is authorized; desktop app launch remains manual/operator-owned.
- **Fallback/bypass:** none authorized. Missing, conflicting, stale, or out-of-bound turn authority fails closed.
- **Upstream source test:** direct execution in the source checkout remains blocked by `preload not found "@opentui/solid/preload"`. The user authorized the canonical disposable frozen-install route instead; it built and provisioned the exact `f6211c5e...` selected-sidecar artifact without mutating the source checkout's dependency state.
- **Upstream publication:** resolved with explicit user authorization. Commit `f6211c5e223b8f3a322d7b9ee2858025126145a2` is reachable from `Simoyd/opencode` branch `avalonia/resumed-task-turn-boundary`; no parent branch was pushed.
- **Canonical fast-suite instability:** the final `Speed!=Slow` execution passed every project except one unrelated Runtime test, `ShareAndUnshareSessionInfoRefreshRecomputesRuntimeActionOptions`, which failed once on a request-count race and passed immediately by exact-name rerun. Earlier complete executions surfaced different unrelated suite-only timer/UI races that likewise passed alone. No failure reproduced in the touched Task activity path.

## Review Ledger

- Root-cause investigate task `session-id-0266` verified the cross-layer fresh-only root cause, rejected latest-user inference, identified the exact upstream boundary requirement, and enumerated coupled acquisition, routing, receipt, sample, snapshot, test, and docs surfaces.
- Comprehensive review task `session-id-0265` found five P1 mechanisms: route-refresh turn loss, order-dependent running ownership/identity conflicts, session-scoped supplied retries, receipt pruning without source-revision validation after origin movement, and ambiguous outer session authority.
- The write owner repaired all five mechanisms and added route authorization, both-order ownership/part/call conflict, snapshot conflict, retry/idle isolation, source-revision eviction, and duplicate/cross-alias session-id regressions. Targeted re-review on the same task returned `targeted-verified` with no remaining P0-P2 findings for those mechanisms.
- Targeted ordering review task `session-id-0264` found three P1 mechanisms after artifact stress: pending-tool promotion could lose bootstrap intent, malformed tool state could count as activity, and a full pre-ownership buffer could hide identity conflict. The write owner repaired all three, added direct/prebinding/pending-to-running/malformed-state/full-buffer proof, and targeted re-review returned `targeted-verified` with no remaining P0-P2 findings.
- Final focused remediation proof passed 11/11. `bash scripts/run-slow-tests-with-sidecar.sh --filter "Risk=RuntimeSidecar"` passed 54/54, including the selected exact-sidecar fresh/resumed Control proof. `dotnet build OpenCodeAvalonia.sln --no-restore -m:1` passed with 0 warnings and 0 errors. The canonical fast command had the single unrelated suite-only failure recorded above; its exact rerun passed.
- Final selected artifact identity: source/gitlink `f6211c5e223b8f3a322d7b9ee2858025126145a2`; executable SHA-256 `6cd8e932958f6480be107fe21f8cb1e670fedcb75e7ad4d052e5275471d4430b`, size `150415488`, mode `755`; stamp SHA-256 `d6c2f6c996d5530129ab14664e83665ca6c32238fc1ac72b9a20973fa10501b8`, size `6775`, mode `600`. Both are ignored build evidence, not commit candidates.
- One explicitly approved `build` + `openai/gpt-5.6-luna`/`low` Live Smoke submission completed operationally at ignored local path `artifacts/live-smoke/20260715-010714950-5bf75712`. It created two exact foreground Task rows over one reused child: the fresh row rendered and retained `1 toolcall · 3.4s`; the supplied row was classified `supplied`, rendered `Glob: …` while running, and finalized independently as `1 toolcall · 3.3s`. The first receipt remained unchanged, each final receipt counted one tool, and the resumed row did not inherit the child's earlier Glob. Evidence anchors (all regular mode `600`, local-only, never commit/share without review): `evidence.json` SHA-256 `3018fc7b211ae69c934009b554157ed1335181237ca22662acad7672093da0e5`, size `405242`; `frame-0019-running.png` SHA-256 `8a4b7304c2dbce7d527bf935d9decfd23a3362ccff303c853425cb6acb18e02d`, size `70508`; `frame-0021-running.png` SHA-256 `b9385e0deba910a523e463825897a7d6a8e4354db6fd862af4bb3ad2b9fb579e`, size `68603`; `frame-0025-terminal.png` SHA-256 `9c7a560cc6413f7d7cdaf8515083d23af690079ffd06594c9095c99c3961f779`, size `59740`.
- Closeout integrated `origin/dev` and its row-local compacted-range sidecar lineage. Published upstream merge `fa96147280336cf82c3d5befdb13f8a9571e84b8` contains both prior sidecar tips; the parent gitlink and both operational pins agree. Integrated validation passed: exact-source solution build with 0 warnings/errors, canonical fast suite 2,270 passed with four Windows-only skips, `Risk=RuntimeSidecar` 54/54, and `Risk=TranscriptScroll` 18/18. The only integration repair was to keep a SampleHost test fixture exact/fresh across its completion/restart transitions. Final selected executable SHA-256 is `5d2d0d002b528e5fee2e853e404ebcf4e71880677d86e4d54840cc6bb3fdf230` (size `150415488`, mode `755`); stamp SHA-256 is `678270d2f7f65f6e27ffbc52c3088e48e9ff50c54f2be6bb41745abf15d0c838` (size `6775`, mode `600`).

## Acceptance

One reused child session must produce two separate exact parent Task rows. The resumed row must show running activity and a final count/duration derived only from its new child turn; the first row's receipt must remain unchanged. Nonexistent/mismatched supplied ids, missing/conflicting turn boundaries, malformed/ambiguous/background origins, stale events, and unrelated operator routes must remain fail-closed. Final Live Smoke must show the existing rendered secondary-line UI for the resumed row without fallback behavior.

Acceptance is satisfied by the deterministic exact-turn/fail-closed suites, the selected-sidecar artifact proof, and the one approved real-provider observation recorded above.
