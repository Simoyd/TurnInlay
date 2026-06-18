# Working Collapse Root-Cause Investigation Plan

## Status

- Phase: focused testing complete; ready for implementation handoff.
- Worktree: `/home/operator/source/repos/worktrees/OpenCodeAvalonia-working-collapse-root-cause`.
- Branch: `ai/working-collapse-root-cause`.
- Goal: raise confidence on why transcript work between prompt and final output can fail to collapse into `Working` rows, without implementing a product fix yet.

## Synthesized Result

- Highest-confidence root cause: final/idle boundary reconciliation is too easy to miss. A first completed prompt can complete through successful live transcript updates while submit/watchdog/reconnect refreshes use fast transcript repair paths that skip `/turns`, leaving `WorkBoundaries` empty and therefore no `Working` projection.
- Secondary risk: when `/turns` is fetched, plausible stale or nonterminal payload shapes can still make the runtime reject all boundary facts. `finish="unknown"`, missing/stale ids, and bad parent chains are proven rejection shapes; missing assistant finish alone is not a C# parser rejection when `finalOutputMessageID` is present.
- Refuted cause: todo/tool/child-activity rendering does not bypass accepted `Working` projection. With valid boundaries, todos, active tool activity suppression, and child activity summaries stay nested or suppressed as intended.

## Subagent Evidence

| Lane | Branch / commit | Validation | Finding |
| --- | --- | --- | --- |
| Refresh timing | `ai/wc-refresh-repro` / `a934715` | Targeted Runtime.Tests passed after calibration | First completed prompt submit refresh skips `work-boundary`, makes no `/turns` request, leaves `WorkBoundaries` empty, and remains `Running`/`Responding` without idle reconcile. |
| Parser mismatch | `ai/wc-parser-repro` / `f1d855c` | Targeted Runtime.Tests passed: 6/6 | `finish="unknown"`, missing/stale ids, and bad parent chains reject boundary facts; missing finish with valid final id is accepted. |
| Control projection | `ai/wc-control-repro` / `f226175` | Targeted Controls.Tests passed: 5/5 | Todo/tool/child-activity paths do not create top-level raw rows when accepted work boundaries exist. |

## Recommended Fix Shape

- Implement a narrow final-boundary reconciliation path instead of reintroducing broad active-streaming `/turns` fanout.
- The likely smallest fix is to make terminal/final assistant completion, idle, and recovery paths fetch `RuntimeRefreshRoute.WorkBoundary` when a completed turn lacks authoritative boundaries, especially for first prompts where `CreateSubmittedPromptRepairPlan()` currently returns `FastTranscriptRepair`.
- Preserve the performance-policy intent: do not call `/turns` repeatedly during healthy active streaming; fetch at terminal/idle/stable repair points.
- Add focused regression tests from the refresh lane to the implementation branch.
- Consider parser hardening as follow-up or same-scope only if implementation evidence shows `/turns` is fetched but rejected in the target path. If touched, prefer per-turn fail-closed skipping for nonterminal/stale shapes over invalidating the whole document, while preserving parent-chain safety.

## Scope

- Add or run focused fake-server/control/runtime tests only as needed to prove root cause.
- Investigate these candidate causes:
  - final/idle refresh path fails to fetch `/turns` after a completed first turn;
  - `/turns` payload is fetched but rejected by runtime parser/projection;
  - todo/tool/child-activity rendering bypasses `Working` projection.

## Out Of Scope

- Product fix implementation.
- Interactive DebugHost/Zellij UI launch.
- Remote push, merge, or cleanup.

## Manual Blocker And Bypass Ledger

| Item | Status | Notes |
| --- | --- | --- |
| Live user repro snapshot | Not required yet | Focused fake-server/source tests should discriminate likely causes first. |
| Interactive UI validation | Not run | Agent is not authorized to launch UI. |

## Done Ledger

- [x] Created exclusive task worktree from fetched `origin/dev`.
- [x] Verified task worktree root, branch, and clean status.
- [x] Dispatch focused subagent investigation/test lanes.
- [x] Synthesize root cause and fix recommendation.
- [x] Commit durable investigation artifacts if source/test/plan files changed.
